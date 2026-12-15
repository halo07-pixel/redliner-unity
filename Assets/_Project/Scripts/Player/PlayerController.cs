using System;
using Redliner.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Redliner.Runtime
{
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerLocomotionConfigSO config;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform cameraFollowTarget;
        [SerializeField] private PlayerAnimatorBridge animatorBridge;
        [SerializeField] private FootIKSolver footIkSolver;
        [SerializeField] private RagdollController ragdollController;
        [SerializeField] private PlayerFeelController feelController;
        [SerializeField] private CinemachineImpulseSource impulseSource;
        [SerializeField] private MonoBehaviour lockOnProviderBehaviour;

        private CharacterController _cc;
        private PlayerMovementModel _model;

        private InputAction _moveAction;
        private InputAction _jumpAction;
        private InputAction _rollAction;
        private InputAction _lockOnAction;
        private InputAction _ragdollAction;
        private InputAction _boostAction;
        private InputAction _descendAction;
        private bool _ownsRuntimeActions;

        private bool _hasSimulatedInput;
        private PlayerMoveInput _simulatedInput;
        private bool _latchedJumpPressed;
        private bool _latchedRollPressed;
        private bool _latchedRagdollPressed;
        private float _lastCrashTime = -10f;

        private Vector3 _prevSimPos;
        private Vector3 _currSimPos;
        private Quaternion _prevSimRot;
        private Quaternion _currSimRot;
        private Quaternion _visualBaseLocalRot = Quaternion.identity;
        private Vector3 _cameraFollowLocalOffset = new Vector3(0f, 1.15f, 0f);

        public PlayerMovementModel Model => _model;
        public CharacterController Controller => _cc;
        public PlayerLocomotionConfigSO Config => config;

        public event Action<bool> LockOnToggleRequested;

        public void InjectReferences(
            PlayerLocomotionConfigSO cfg,
            Transform camTransform,
            PlayerAnimatorBridge animBridge,
            FootIKSolver ikSolver,
            RagdollController ragdoll,
            CinemachineImpulseSource impulse,
            MonoBehaviour lockOnProvider,
            Transform visual = null,
            Transform camFollow = null,
            PlayerFeelController feel = null)
        {
            config = cfg;
            cameraTransform = camTransform;
            animatorBridge = animBridge;
            footIkSolver = ikSolver;
            ragdollController = ragdoll;
            impulseSource = impulse;
            lockOnProviderBehaviour = lockOnProvider;
            if (visual != null) visualRoot = visual;
            if (camFollow != null) cameraFollowTarget = camFollow;
            if (feel != null) feelController = feel;

            if (_model != null && config != null)
            {
                _model.UpdateSettings(config.Locomotion);
            }
        }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            var settings = config != null ? config.Locomotion : LocomotionSettings.CreateDefault();
            _model = new PlayerMovementModel(settings);
            _model.Reset(transform.forward);

            if (config != null)
            {
                _cc.radius = config.ColliderRadius;
                _cc.stepOffset = config.StepOffset;
                _cc.slopeLimit = config.SlopeLimit;
            }

            if (visualRoot != null)
                _visualBaseLocalRot = visualRoot.localRotation;
            if (cameraFollowTarget != null)
                _cameraFollowLocalOffset = cameraFollowTarget.localPosition;

            SyncInterpolation();
            ApplyColliderHeight(_model.DesiredColliderHeight);
            BindInputActions();

            _model.Jumped += OnModelJumped;
            _model.Landed += OnModelLanded;
            _model.RollStarted += OnModelRollStarted;
            _model.FlightStateChanged += OnModelFlightStateChanged;
            _model.BoostStateChanged += OnModelBoostStateChanged;
            _model.AirDashTriggered += OnModelAirDashTriggered;

            if (ragdollController != null)
            {
                ragdollController.StateChanged += OnRagdollStateChanged;
            }
        }

        private void OnEnable()
        {
            EnableInputActions(true);
        }

        private void OnDisable()
        {
            EnableInputActions(false);
        }

        private void OnDestroy()
        {
            if (_model != null)
            {
                _model.Jumped -= OnModelJumped;
                _model.Landed -= OnModelLanded;
                _model.RollStarted -= OnModelRollStarted;
                _model.FlightStateChanged -= OnModelFlightStateChanged;
                _model.BoostStateChanged -= OnModelBoostStateChanged;
                _model.AirDashTriggered -= OnModelAirDashTriggered;
            }

            if (ragdollController != null)
            {
                ragdollController.StateChanged -= OnRagdollStateChanged;
            }

            if (_ownsRuntimeActions && inputActions != null)
            {
                Destroy(inputActions);
            }
        }

        public void SyncInterpolation()
        {
            _prevSimPos = _currSimPos = transform.position;
            _prevSimRot = _currSimRot = transform.rotation;
        }

        public void SetSimulatedInput(in PlayerMoveInput input)
        {
            _hasSimulatedInput = true;
            _simulatedInput = input;
            if (input.JumpPressed) _latchedJumpPressed = true;
            if (input.RollPressed) _latchedRollPressed = true;
        }

        public void ClearSimulatedInput()
        {
            _hasSimulatedInput = false;
            _latchedJumpPressed = false;
            _latchedRollPressed = false;
        }

        private void Update()
        {
            if (ragdollController != null && ragdollController.State != RagdollState.Animated)
            {
                if (_ragdollAction != null && _ragdollAction.WasPressedThisFrame())
                {
                    ragdollController.TryStartGetUp();
                }

                if (footIkSolver != null)
                {
                    footIkSolver.TickIK(Time.deltaTime, 0f, false, true);
                }
                return;
            }

            // Read & latch discrete edge inputs in Update so FixedUpdate never drops a press at high FPS
            if (_lockOnAction != null && _lockOnAction.WasPressedThisFrame())
            {
                LockOnToggleRequested?.Invoke(true);
            }

            if (_ragdollAction != null && _ragdollAction.WasPressedThisFrame())
            {
                _latchedRagdollPressed = true;
            }

            if (!_hasSimulatedInput)
            {
                if (_jumpAction != null && _jumpAction.WasPressedThisFrame())
                    _latchedJumpPressed = true;
                if (_rollAction != null && _rollAction.WasPressedThisFrame())
                    _latchedRollPressed = true;
            }

            ApplyVisualInterpolation();

            if (animatorBridge != null)
            {
                float runRef = config != null ? config.Locomotion.MoveSpeed : 6.2f;
                animatorBridge.UpdateLocomotion(
                    _model.PlanarSpeed / Mathf.Max(0.1f, runRef),
                    _cc.isGrounded,
                    _model.VerticalVelocity,
                    _model.IsCrouching,
                    _model.IsFlying,
                    _model.IsBoosting);
            }

            if (footIkSolver != null)
            {
                footIkSolver.TickIK(Time.deltaTime, _model.PlanarSpeed, _cc.isGrounded && !_model.IsFlying, _model.IsCrouching);
            }
        }

        private void FixedUpdate()
        {
            if (ragdollController != null && ragdollController.State != RagdollState.Animated)
                return;

            if (_latchedRagdollPressed && ragdollController != null)
            {
                _latchedRagdollPressed = false;
                Vector3 impulse = transform.forward * 2.5f + Vector3.up * 1.5f;
                TriggerImpulse(config != null ? config.RagdollImpulseGain : 0.55f);
                ragdollController.EnterRagdoll(impulse);
                return;
            }

            _prevSimPos = _currSimPos;
            _prevSimRot = _currSimRot;

            PlayerMoveInput input = _hasSimulatedInput ? _simulatedInput : ReadLiveInput();
            input.JumpPressed = _latchedJumpPressed;
            input.RollPressed = _latchedRollPressed;
            _latchedJumpPressed = false;
            _latchedRollPressed = false;

            if (_hasSimulatedInput)
            {
                _simulatedInput.JumpPressed = false;
                _simulatedInput.RollPressed = false;
            }

            bool ceilingBlocked = _model.IsCrouching && IsCeilingBlockingStandUp();
            float dt = Time.fixedDeltaTime;
            Vector3 velocity = _model.Tick(dt, input, _cc.isGrounded, ceilingBlocked);

            ApplyColliderHeight(_model.DesiredColliderHeight);

            if (_cc.enabled)
            {
                _cc.Move(velocity * dt);
            }

            if (_model.FacingDirection.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(_model.FacingDirection, Vector3.up);
            }

            _currSimPos = transform.position;
            _currSimRot = transform.rotation;

            if (feelController != null)
            {
                feelController.SetMotionSample(
                    _model.PlanarVelocity,
                    _model.FacingDirection,
                    _cc.isGrounded,
                    _model.IsFlying,
                    _model.IsBoosting,
                    _model.IsAirDashing,
                    _model.LeanAngles,
                    transform.position.y);
            }
        }

        private void ApplyVisualInterpolation()
        {
            float fixedDt = Mathf.Max(0.0001f, Time.fixedDeltaTime);
            float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / fixedDt);

            Vector3 interpPos = Vector3.Lerp(_prevSimPos, _currSimPos, alpha);
            Quaternion interpRot = Quaternion.Slerp(_prevSimRot, _currSimRot, alpha);

            if (visualRoot != null)
            {
                Quaternion leanRot = feelController != null ? feelController.CurrentLeanRotation : Quaternion.identity;
                visualRoot.SetPositionAndRotation(interpPos, interpRot * _visualBaseLocalRot * leanRot);
            }

            if (cameraFollowTarget != null)
            {
                cameraFollowTarget.position = interpPos + _cameraFollowLocalOffset;
            }
        }

        private PlayerMoveInput ReadLiveInput()
        {
            Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : transform);
            Vector3 camFwd = cam.forward;
            camFwd.y = 0f;
            if (camFwd.sqrMagnitude < 0.0001f) camFwd = Vector3.forward;
            camFwd.Normalize();

            Vector3 camRight = cam.right;
            camRight.y = 0f;
            if (camRight.sqrMagnitude < 0.0001f) camRight = Vector3.right;
            camRight.Normalize();

            bool hasLockOn = false;
            Vector3 lockDir = Vector3.zero;
            if (lockOnProviderBehaviour is ILockOnProvider lockProvider && lockProvider.CurrentLockOnTarget != null)
            {
                hasLockOn = true;
                lockDir = lockProvider.CurrentLockOnTarget.LockOnPoint.position - transform.position;
            }

            return new PlayerMoveInput
            {
                MoveAxes = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero,
                CameraPlanarForward = camFwd,
                CameraPlanarRight = camRight,
                CameraLookDirection = cam.forward,
                JumpPressed = false,
                JumpHeld = _jumpAction != null && _jumpAction.IsPressed(),
                DescendHeld = _descendAction != null && _descendAction.IsPressed(),
                BoostHeld = _boostAction != null && _boostAction.IsPressed(),
                RollPressed = false,
                AirDashPressed = false,
                HasLockOnDirection = hasLockOn,
                LockOnDirection = lockDir
            };
        }

        private bool IsCeilingBlockingStandUp()
        {
            float radius = Mathf.Max(0.1f, _cc.radius - (config != null ? config.CeilingCheckSkin : 0.04f));
            float crouchHeight = config != null ? config.Locomotion.CrouchHeight : 0.95f;
            float standHeight = config != null ? config.Locomotion.StandingHeight : 1.85f;
            LayerMask mask = config != null ? config.WorldMask : (1 << 6);

            Vector3 bottom = transform.position + Vector3.up * Mathf.Max(radius + 0.05f, crouchHeight * 0.75f);
            Vector3 top = transform.position + Vector3.up * Mathf.Max(crouchHeight, standHeight - radius);

            return Physics.CheckCapsule(bottom, top, radius, mask, QueryTriggerInteraction.Ignore);
        }

        private void ApplyColliderHeight(float targetHeight)
        {
            if (Mathf.Abs(_cc.height - targetHeight) < 0.001f)
                return;

            _cc.height = targetHeight;
            _cc.center = new Vector3(0f, targetHeight * 0.5f, 0f);
        }

        private void BindInputActions()
        {
            if (inputActions != null)
            {
                var map = inputActions.FindActionMap("Player", false);
                if (map != null)
                {
                    _moveAction = map.FindAction("Move", false);
                    _jumpAction = map.FindAction("Jump", false);
                    _rollAction = map.FindAction("Roll", false);
                    _lockOnAction = map.FindAction("LockOn", false);
                    _ragdollAction = map.FindAction("DebugRagdoll", false);
                    _boostAction = map.FindAction("Boost", false);
                    _descendAction = map.FindAction("Descend", false);
                    return;
                }
            }

            _ownsRuntimeActions = true;
            inputActions = ScriptableObject.CreateInstance<InputActionAsset>();
            var fallbackMap = inputActions.AddActionMap("Player");

            _moveAction = fallbackMap.AddAction("Move", InputActionType.Value);
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            _jumpAction = fallbackMap.AddAction("Jump", InputActionType.Button, "<Keyboard>/space");
            _rollAction = fallbackMap.AddAction("Roll", InputActionType.Button, "<Keyboard>/q");
            _lockOnAction = fallbackMap.AddAction("LockOn", InputActionType.Button, "<Keyboard>/tab");
            _ragdollAction = fallbackMap.AddAction("DebugRagdoll", InputActionType.Button, "<Keyboard>/k");
            _boostAction = fallbackMap.AddAction("Boost", InputActionType.Button, "<Keyboard>/leftShift");
            _descendAction = fallbackMap.AddAction("Descend", InputActionType.Button, "<Keyboard>/leftCtrl");
        }

        private void EnableInputActions(bool enable)
        {
            if (inputActions == null) return;
            var map = inputActions.FindActionMap("Player", false);
            if (map == null) return;
            if (enable) map.Enable();
            else map.Disable();
        }

        private void OnModelJumped()
        {
            if (animatorBridge != null) animatorBridge.TriggerJump();
            if (feelController != null) feelController.OnJumped();
        }

        private void OnModelLanded(float impactSpeed)
        {
            if (animatorBridge != null) animatorBridge.TriggerLand();
            if (feelController != null) feelController.OnLanded(impactSpeed);

            float threshold = config != null ? config.HardLandingSpeedThreshold : 9.5f;
            if (impactSpeed >= threshold)
            {
                TriggerImpulse(config != null ? config.HardLandingImpulseGain : 0.35f);
            }
        }

        private void OnModelRollStarted(Vector3 _)
        {
            if (animatorBridge != null) animatorBridge.TriggerRoll();
            if (feelController != null) feelController.OnRolled();
        }

        private void OnModelFlightStateChanged(bool isFlying)
        {
            if (feelController != null) feelController.OnFlightStateChanged(isFlying);
        }

        private void OnModelBoostStateChanged(bool isBoosting)
        {
            if (feelController != null) feelController.OnBoostStateChanged(isBoosting);
        }

        private void OnModelAirDashTriggered(Vector3 dir)
        {
            if (animatorBridge != null) animatorBridge.TriggerAirDash();
            if (feelController != null) feelController.OnAirDashed(dir);
            TriggerImpulse(0.28f);
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (ragdollController == null || ragdollController.State != RagdollState.Animated)
                return;

            if (Time.time - _lastCrashTime < 1.5f)
                return;

            float crashThreshold = config != null ? config.CrashRagdollSpeedThreshold : 20f;
            if ((_model.IsBoosting || _model.IsAirDashing) && hit.normal.y < 0.45f)
            {
                float impactAlongNormal = -Vector3.Dot(_model.TotalVelocity, hit.normal);
                if (impactAlongNormal >= crashThreshold * 0.7f && _model.TotalVelocity.magnitude >= crashThreshold * 0.85f)
                {
                    _lastCrashTime = Time.time;
                    Vector3 bounceImpulse = hit.normal * 4.5f + Vector3.up * 2.5f;
                    TriggerImpulse(config != null ? config.RagdollImpulseGain : 0.55f);
                    ragdollController.EnterRagdoll(bounceImpulse);
                }
            }
        }

        private void OnRagdollStateChanged(RagdollState state)
        {
            if (state == RagdollState.Animated)
            {
                _model.Reset(transform.forward);
                ApplyColliderHeight(_model.DesiredColliderHeight);
                SyncInterpolation();
            }
            else if (state == RagdollState.Ragdoll && visualRoot != null)
            {
                // Keep visual root aligned while ragdoll owns world-space bones
                visualRoot.localScale = Vector3.one;
            }
        }

        private void TriggerImpulse(float gain)
        {
            if (impulseSource == null) return;
            float scale = feelController != null ? feelController.ShakeStrength : 1f;
            if (scale > 0.001f)
            {
                impulseSource.GenerateImpulse(gain * scale);
            }
        }
    }
}
