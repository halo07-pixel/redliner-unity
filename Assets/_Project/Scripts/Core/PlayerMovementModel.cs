using System;
using UnityEngine;

namespace Redliner.Core
{
    /// <summary>
    /// Pure C# locomotion & 3D flight state machine supporting ground movement (accel/decel,
    /// coyote time, jump buffer, jump-cut, roll, low-ceiling crouch) and 3D flight
    /// (double-tap Space hover, Shift 3D boost, Q snap air-dash).
    /// </summary>
    public sealed class PlayerMovementModel
    {
        private LocomotionSettings _settings;
        private Vector3 _planarVelocity;
        private float _verticalVelocity;
        private Vector3 _facingDirection = Vector3.forward;
        private Vector3 _rollDirection = Vector3.forward;
        private Vector3 _airDashDirection = Vector3.forward;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _rollTimer;
        private float _rollCooldownTimer;
        private float _spaceDoubleTapTimer;
        private float _airDashTimer;
        private float _airDashCooldownTimer;
        private bool _isGrounded;
        private bool _wasGrounded;
        private bool _isRolling;
        private bool _isCeilingBlocked;
        private bool _jumpCutApplied;
        private bool _isFlying;
        private bool _isBoosting;
        private bool _isAirDashing;
        private Vector2 _leanAngles;

        public PlayerMovementModel(LocomotionSettings settings)
        {
            UpdateSettings(settings);
        }

        public Vector3 PlanarVelocity => _planarVelocity;
        public float VerticalVelocity => _verticalVelocity;
        public Vector3 TotalVelocity => new Vector3(_planarVelocity.x, _verticalVelocity, _planarVelocity.z);
        public float PlanarSpeed => _planarVelocity.magnitude;
        public Vector3 FacingDirection => _facingDirection;
        public bool IsGrounded => _isGrounded;
        public bool IsRolling => _isRolling;
        public bool IsCeilingBlocked => _isCeilingBlocked;
        public bool IsCrouching => _isRolling || _isCeilingBlocked;
        public float DesiredColliderHeight => IsCrouching ? _settings.CrouchHeight : _settings.StandingHeight;

        public bool IsFlying => _isFlying;
        public bool IsBoosting => _isBoosting;
        public bool IsAirDashing => _isAirDashing;
        public float SpeedNormalized
        {
            get
            {
                float maxRef = Mathf.Max(0.1f, _isFlying ? _settings.Flight.BoostSpeed : _settings.MoveSpeed);
                return Mathf.Clamp(TotalVelocity.magnitude / maxRef, 0f, 1.5f);
            }
        }
        public Vector2 LeanAngles => _leanAngles;

        public event Action Jumped;
        public event Action<float> Landed;
        public event Action<Vector3> RollStarted;
        public event Action RollEnded;
        public event Action<bool> CeilingBlockedChanged;
        public event Action<bool> FlightStateChanged;
        public event Action<Vector3> AirDashTriggered;
        public event Action<bool> BoostStateChanged;

        public void UpdateSettings(LocomotionSettings settings)
        {
            if (settings.Flight.HoverSpeed <= 0f)
            {
                settings.Flight = FlightSettings.CreateDefault();
            }
            _settings = settings;
        }

        public void Reset(Vector3 facingDirection)
        {
            _planarVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
            _rollTimer = 0f;
            _rollCooldownTimer = 0f;
            _spaceDoubleTapTimer = 0f;
            _airDashTimer = 0f;
            _airDashCooldownTimer = 0f;
            _isRolling = false;
            _isCeilingBlocked = false;
            _jumpCutApplied = false;
            SetBoostState(false);
            _isAirDashing = false;
            SetFlightState(false);
            _leanAngles = Vector2.zero;
            facingDirection.y = 0f;
            _facingDirection = facingDirection.sqrMagnitude > 0.0001f ? facingDirection.normalized : Vector3.forward;
        }

        public void AddImpulse(Vector3 impulse)
        {
            _planarVelocity += new Vector3(impulse.x, 0f, impulse.z);
            _verticalVelocity += impulse.y;
            if (impulse.y > 0.1f)
            {
                _coyoteTimer = 0f;
            }
        }

        public void SetFlying(bool flying)
        {
            SetFlightState(flying);
        }

        /// <summary>
        /// Advances one simulation step and returns the displacement velocity to pass to CharacterController.Move.
        /// </summary>
        public Vector3 Tick(float deltaTime, in PlayerMoveInput input, bool isGrounded, bool isCeilingBlocked)
        {
            if (deltaTime <= 0f)
                return TotalVelocity;

            _wasGrounded = _isGrounded;
            _isGrounded = isGrounded;

            if (!_wasGrounded && _isGrounded && _verticalVelocity < -1f)
            {
                Landed?.Invoke(-_verticalVelocity);
            }

            if (_isCeilingBlocked != isCeilingBlocked)
            {
                _isCeilingBlocked = isCeilingBlocked;
                CeilingBlockedChanged?.Invoke(_isCeilingBlocked);
            }

            UpdateTimers(deltaTime, input);
            Vector3 desiredDir = ResolveMoveDirection(input);

            if (_isFlying)
            {
                TickFlight(deltaTime, input, desiredDir, isGrounded);
                return TotalVelocity;
            }

            if (_isRolling)
            {
                TickRoll(deltaTime);
            }
            else
            {
                if (!TryStartAirDashInFreefall(input, desiredDir) && !TryStartRoll(input, desiredDir))
                {
                    if (_isAirDashing)
                    {
                        TickAirDash(deltaTime);
                    }
                    else
                    {
                        UpdatePlanarVelocity(deltaTime, desiredDir);
                        UpdateFacing(deltaTime, desiredDir);
                    }
                }
            }

            if (!_isAirDashing)
            {
                UpdateVerticalVelocity(deltaTime, input);
            }

            // Double-tap Space while already airborne enters 3D Flight mode
            if (!_wasGrounded && !_isGrounded && !_isRolling && input.JumpPressed)
            {
                if (_spaceDoubleTapTimer > 0f)
                {
                    _spaceDoubleTapTimer = 0f;
                    _jumpBufferTimer = 0f;
                    _verticalVelocity = Mathf.Max(_verticalVelocity, 2.5f);
                    SetFlightState(true);
                }
                else
                {
                    _spaceDoubleTapTimer = _settings.Flight.DoubleTapSpaceWindow;
                }
            }

            UpdateLeanAngles(deltaTime, desiredDir, isFlight: false);
            return TotalVelocity;
        }

        private void UpdateTimers(float deltaTime, in PlayerMoveInput input)
        {
            if (_isGrounded)
            {
                _coyoteTimer = _settings.CoyoteTime;
                _jumpCutApplied = false;
                if (!_isFlying)
                {
                    _spaceDoubleTapTimer = 0f;
                }
            }
            else
            {
                _coyoteTimer = Mathf.Max(0f, _coyoteTimer - deltaTime);
            }

            if (input.JumpPressed)
            {
                _jumpBufferTimer = _settings.JumpBufferTime;
            }
            else
            {
                _jumpBufferTimer = Mathf.Max(0f, _jumpBufferTimer - deltaTime);
            }

            if (_rollCooldownTimer > 0f)
                _rollCooldownTimer = Mathf.Max(0f, _rollCooldownTimer - deltaTime);

            if (_airDashCooldownTimer > 0f)
                _airDashCooldownTimer = Mathf.Max(0f, _airDashCooldownTimer - deltaTime);

            if (_spaceDoubleTapTimer > 0f)
                _spaceDoubleTapTimer = Mathf.Max(0f, _spaceDoubleTapTimer - deltaTime);
        }

        private void TickFlight(float deltaTime, in PlayerMoveInput input, Vector3 desiredDir, bool isGrounded)
        {
            // Touching ground while descending or not actively ascending exits flight cleanly
            if (isGrounded && _verticalVelocity <= 0.1f && !input.JumpHeld)
            {
                SetFlightState(false);
                _verticalVelocity = -2f;
                return;
            }

            bool dashPressed = input.AirDashPressed || input.RollPressed;
            if (dashPressed && _airDashCooldownTimer <= 0f)
            {
                StartAirDash(input, desiredDir);
            }

            if (_isAirDashing)
            {
                SetBoostState(false);
                TickAirDash(deltaTime);
                UpdateLeanAngles(deltaTime, _airDashDirection, isFlight: true);
                return;
            }

            bool wantsBoost = input.BoostHeld;
            SetBoostState(wantsBoost);

            if (wantsBoost)
            {
                Vector3 look3D = ResolveLookDirection3D(input);
                Vector3 right = input.CameraPlanarRight;
                right.y = 0f;
                right = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;

                Vector3 targetVel = look3D * _settings.Flight.BoostSpeed
                                  + right * (input.MoveAxes.x * _settings.Flight.HoverSpeed * 0.55f);

                Vector3 currentVel = TotalVelocity;
                currentVel = Vector3.MoveTowards(currentVel, targetVel, _settings.Flight.BoostAcceleration * deltaTime);
                _planarVelocity = new Vector3(currentVel.x, 0f, currentVel.z);
                _verticalVelocity = currentVel.y;

                Vector3 flatLook = new Vector3(look3D.x, 0f, look3D.z);
                if (flatLook.sqrMagnitude > 0.0001f)
                {
                    RotateFacingToward(deltaTime, flatLook.normalized, _settings.Flight.FlightTurnSpeedDeg);
                }
            }
            else
            {
                bool hasInput = desiredDir.sqrMagnitude > 0.0001f;
                Vector3 targetPlanar = desiredDir * _settings.Flight.HoverSpeed;
                float planarRate = hasInput ? _settings.Flight.HoverAcceleration : _settings.Flight.HoverDeceleration;
                _planarVelocity = Vector3.MoveTowards(_planarVelocity, targetPlanar, planarRate * deltaTime);

                float vertAxis = (input.JumpHeld ? 1f : 0f) - (input.DescendHeld ? 1f : 0f);
                float targetVert = vertAxis * _settings.Flight.HoverVerticalSpeed;
                _verticalVelocity = Mathf.MoveTowards(_verticalVelocity, targetVert, _settings.Flight.HoverAcceleration * deltaTime);

                if (hasInput)
                {
                    RotateFacingToward(deltaTime, desiredDir.normalized, _settings.Flight.FlightTurnSpeedDeg);
                }
            }

            UpdateLeanAngles(deltaTime, desiredDir, isFlight: true);
        }

        private bool TryStartAirDashInFreefall(in PlayerMoveInput input, Vector3 desiredDir)
        {
            if (_isGrounded)
                return false;

            bool dashPressed = input.AirDashPressed || input.RollPressed;
            if (!dashPressed || _airDashCooldownTimer > 0f)
                return false;

            StartAirDash(input, desiredDir);
            return true;
        }

        private void StartAirDash(in PlayerMoveInput input, Vector3 desiredDir)
        {
            Vector3 dashDir;
            if (desiredDir.sqrMagnitude > 0.01f)
            {
                float vert = (input.JumpHeld ? 0.35f : 0f) - (input.DescendHeld ? 0.35f : 0f);
                dashDir = new Vector3(desiredDir.x, vert, desiredDir.z).normalized;
            }
            else if (input.CameraLookDirection.sqrMagnitude > 0.01f)
            {
                dashDir = input.CameraLookDirection.normalized;
            }
            else
            {
                dashDir = _facingDirection;
            }

            _airDashDirection = dashDir;
            _isAirDashing = true;
            _airDashTimer = _settings.Flight.AirDashDuration;
            _airDashCooldownTimer = _settings.Flight.AirDashCooldown;

            // Snap velocity immediately to cancel old momentum and allow sharp directional snaps
            Vector3 snapVel = _airDashDirection * _settings.Flight.AirDashSpeed;
            _planarVelocity = new Vector3(snapVel.x, 0f, snapVel.z);
            _verticalVelocity = snapVel.y;

            Vector3 flat = new Vector3(_airDashDirection.x, 0f, _airDashDirection.z);
            if (flat.sqrMagnitude > 0.0001f)
                _facingDirection = flat.normalized;

            AirDashTriggered?.Invoke(_airDashDirection);
        }

        private void TickAirDash(float deltaTime)
        {
            _airDashTimer -= deltaTime;
            float t = 1f - Mathf.Clamp01(_airDashTimer / Mathf.Max(0.01f, _settings.Flight.AirDashDuration));
            float speedScale = Mathf.Lerp(1f, 0.65f, t);
            Vector3 vel = _airDashDirection * (_settings.Flight.AirDashSpeed * speedScale);
            _planarVelocity = new Vector3(vel.x, 0f, vel.z);
            _verticalVelocity = vel.y;

            if (_airDashTimer <= 0f)
            {
                _isAirDashing = false;
            }
        }

        private void SetFlightState(bool flying)
        {
            if (_isFlying == flying)
                return;

            _isFlying = flying;
            if (!flying)
            {
                SetBoostState(false);
                _isAirDashing = false;
            }
            FlightStateChanged?.Invoke(_isFlying);
        }

        private void SetBoostState(bool boosting)
        {
            if (_isBoosting == boosting)
                return;

            _isBoosting = boosting;
            BoostStateChanged?.Invoke(_isBoosting);
        }

        private void UpdateLeanAngles(float deltaTime, Vector3 desiredDir, bool isFlight)
        {
            float targetPitch = 0f;
            float targetBank = 0f;

            if (isFlight)
            {
                float speedRatio = Mathf.Clamp01(TotalVelocity.magnitude / Mathf.Max(0.1f, _settings.Flight.BoostSpeed));
                float maxPitch = _settings.Flight.MaxPitchDeg;
                float pitchFromSpeed = (_isBoosting || _isAirDashing) ? maxPitch : maxPitch * 0.45f * speedRatio;
                float vertPitch = -Mathf.Clamp(_verticalVelocity / Mathf.Max(0.1f, _settings.Flight.BoostSpeed), -1f, 1f) * maxPitch * 0.6f;
                targetPitch = Mathf.Clamp(pitchFromSpeed + vertPitch, -maxPitch, maxPitch);

                if (desiredDir.sqrMagnitude > 0.01f)
                {
                    Vector3 right = Vector3.Cross(Vector3.up, _facingDirection);
                    float turnDot = Vector3.Dot(right, desiredDir.normalized);
                    targetBank = Mathf.Clamp(-turnDot, -1f, 1f) * _settings.Flight.MaxBankDeg * Mathf.Max(0.4f, speedRatio);
                }
            }

            float k = 1f - Mathf.Exp(-12f * deltaTime);
            _leanAngles.x = Mathf.Lerp(_leanAngles.x, targetPitch, k);
            _leanAngles.y = Mathf.Lerp(_leanAngles.y, targetBank, k);
        }

        private static Vector3 ResolveLookDirection3D(in PlayerMoveInput input)
        {
            if (input.CameraLookDirection.sqrMagnitude > 0.0001f)
                return input.CameraLookDirection.normalized;

            Vector3 fwd = input.CameraPlanarForward;
            fwd.y = 0f;
            return fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.forward;
        }

        private static Vector3 ResolveMoveDirection(in PlayerMoveInput input)
        {
            Vector3 fwd = input.CameraPlanarForward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 right = input.CameraPlanarRight;
            right.y = 0f;
            if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
            right.Normalize();

            Vector3 dir = fwd * input.MoveAxes.y + right * input.MoveAxes.x;
            float mag = dir.magnitude;
            if (mag > 1f) dir /= mag;
            return mag > 0.01f ? dir : Vector3.zero;
        }

        private bool TryStartRoll(in PlayerMoveInput input, Vector3 desiredDir)
        {
            if (!input.RollPressed || _rollCooldownTimer > 0f || !_isGrounded)
                return false;

            if (desiredDir.sqrMagnitude > 0.01f)
            {
                _rollDirection = desiredDir.normalized;
            }
            else if (input.HasLockOnDirection && input.LockOnDirection.sqrMagnitude > 0.01f)
            {
                Vector3 lockDir = new Vector3(input.LockOnDirection.x, 0f, input.LockOnDirection.z).normalized;
                _rollDirection = lockDir;
            }
            else
            {
                _rollDirection = _facingDirection;
            }

            _facingDirection = _rollDirection;
            _isRolling = true;
            _rollTimer = _settings.RollDuration;
            _rollCooldownTimer = _settings.RollCooldown;
            _planarVelocity = _rollDirection * _settings.RollSpeed;
            RollStarted?.Invoke(_rollDirection);
            return true;
        }

        private void TickRoll(float deltaTime)
        {
            _rollTimer -= deltaTime;
            float t = 1f - Mathf.Clamp01(_rollTimer / Mathf.Max(0.01f, _settings.RollDuration));
            float speedScale = t < 0.7f ? 1f : Mathf.Lerp(1f, 0.55f, (t - 0.7f) / 0.3f);
            _planarVelocity = _rollDirection * (_settings.RollSpeed * speedScale);

            if (_rollTimer <= 0f)
            {
                _isRolling = false;
                RollEnded?.Invoke();
            }
        }

        private void UpdatePlanarVelocity(float deltaTime, Vector3 desiredDir)
        {
            float maxSpeed = _isCeilingBlocked ? _settings.CrouchSpeed : _settings.MoveSpeed;
            Vector3 targetVelocity = desiredDir * maxSpeed;

            bool hasInput = desiredDir.sqrMagnitude > 0.0001f;
            float rate = _isGrounded
                ? (hasInput ? _settings.Acceleration : _settings.Deceleration)
                : (hasInput ? _settings.AirAcceleration : _settings.AirDeceleration);

            _planarVelocity = Vector3.MoveTowards(_planarVelocity, targetVelocity, rate * deltaTime);
        }

        private void UpdateFacing(float deltaTime, Vector3 desiredDir)
        {
            if (desiredDir.sqrMagnitude < 0.0001f)
                return;

            RotateFacingToward(deltaTime, desiredDir.normalized, _settings.TurnSpeedDeg);
        }

        private void RotateFacingToward(float deltaTime, Vector3 targetDir, float turnSpeedDeg)
        {
            float maxRadians = turnSpeedDeg * Mathf.Deg2Rad * deltaTime;
            _facingDirection = Vector3.RotateTowards(_facingDirection, targetDir, maxRadians, 0f);
            _facingDirection.y = 0f;
            if (_facingDirection.sqrMagnitude > 0.0001f)
            {
                _facingDirection.Normalize();
            }
        }

        private void UpdateVerticalVelocity(float deltaTime, in PlayerMoveInput input)
        {
            if (_isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && !_isRolling && !_isCeilingBlocked)
            {
                _verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(_settings.Gravity) * Mathf.Max(0.05f, _settings.JumpHeight));
                _coyoteTimer = 0f;
                _jumpBufferTimer = 0f;
                _jumpCutApplied = false;
                _isGrounded = false;
                _spaceDoubleTapTimer = _settings.Flight.DoubleTapSpaceWindow;
                Jumped?.Invoke();
            }

            if (!input.JumpHeld && _verticalVelocity > 0f && !_jumpCutApplied)
            {
                _verticalVelocity *= _settings.JumpCutMultiplier;
                _jumpCutApplied = true;
            }

            float gravityMultiplier = _verticalVelocity < 0f ? _settings.FallGravityMultiplier : 1f;
            _verticalVelocity += _settings.Gravity * gravityMultiplier * deltaTime;
        }
    }
}
