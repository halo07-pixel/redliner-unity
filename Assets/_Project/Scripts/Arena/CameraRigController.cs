using System.Collections;
using System.Collections.Generic;
using Redliner.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Redliner.Runtime
{
    /// <summary>
    /// Cinemachine 3 camera rig + Game Feel controller:
    /// shoulder orbit, Lock-On, dynamic FOV & orbital pull-back during flight/boost,
    /// Dutch bank on sharp turns, directional recoil, trauma shake (unscaledDeltaTime),
    /// overlapping-safe Hit-Stop, and WCAG-safe Impact Frame via URP Volume.
    /// </summary>
    public sealed class CameraRigController : MonoBehaviour, ILockOnProvider
    {
        [Header("Cinemachine Rig")]
        [SerializeField] private Transform playerFollowTarget;
        [SerializeField] private CinemachineCamera freeOrbitCamera;
        [SerializeField] private CinemachineCamera lockOnCamera;
        [SerializeField] private CinemachineTargetGroup targetGroup;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private Transform lockOnIndicator;
        [SerializeField] private float lockOnRange = 35f;
        [SerializeField] private bool lockCursorOnStart = true;

        [Header("Dynamic Flight Camera")]
        [SerializeField] private float baseFov = 60f;
        [SerializeField] private float boostFov = 84f;
        [SerializeField] private float airDashFovKick = 9f;
        [SerializeField] private float baseOrbitRadius = 4.4f;
        [SerializeField] private float boostOrbitPullback = 2.0f;
        [SerializeField] private float maxDutchDeg = 8.5f;
        [SerializeField] private float cameraFeelDampRate = 11f;

        [Header("Trauma & Recoil")]
        [SerializeField] private float traumaDecayRate = 1.6f;
        [SerializeField] private float maxShakeAmplitude = 1.35f;
        [SerializeField] private float maxShakeFrequency = 18f;
        [SerializeField] private float recoilReturnRate = 14f;
        [Range(0f, 1f)]
        [SerializeField] private float shakeStrength = 0.85f;

        [Header("Impact Frame (URP Volume)")]
        [SerializeField] private Volume postProcessVolume;
        [SerializeField] private bool reduceFlashes;
        [SerializeField] private float impactContrastBoost = 65f;
        [SerializeField] private float impactExposureBoost = 0.85f;

        private ILockOnTarget _currentTarget;
        private bool _cursorLocked;
        private float _trauma;
        private float _airDashFovTimer;
        private float _currentFov;
        private float _currentDutch;
        private float _currentRadius;
        private Vector3 _recoilOffset;
        private Vector3 _baseFollowLocalOffset;
        private bool _hasBaseFollowOffset;

        private int _hitStopId;
        private int _impactFrameId;
        private readonly Queue<float> _recentFlashTimes = new Queue<float>(4);
        private ColorAdjustments _colorAdjustments;
        private float _baseContrast;
        private float _basePostExposure;
        private float _baseSaturation;

        private CinemachineOrbitalFollow _freeOrbital;
        private CinemachineBasicMultiChannelPerlin _freeNoise;
        private CinemachineBasicMultiChannelPerlin _lockNoise;

        public ILockOnTarget CurrentLockOnTarget => _currentTarget;
        public bool IsLockOnActive => _currentTarget != null;
        public float CurrentTrauma => _trauma;
        public bool ReduceFlashes { get => reduceFlashes; set => reduceFlashes = value; }
        public float ShakeStrength { get => shakeStrength; set => shakeStrength = Mathf.Clamp01(value); }

        public void InjectReferences(
            Transform playerTarget,
            CinemachineCamera freeCam,
            CinemachineCamera lockCam,
            CinemachineTargetGroup group,
            PlayerController controller,
            Transform indicator = null,
            Volume volume = null,
            bool lockCursor = true)
        {
            playerFollowTarget = playerTarget;
            freeOrbitCamera = freeCam;
            lockOnCamera = lockCam;
            targetGroup = group;
            playerController = controller;
            if (indicator != null) lockOnIndicator = indicator;
            if (volume != null) postProcessVolume = volume;
            lockCursorOnStart = lockCursor;
            CacheCameraComponents();
        }

        private void Awake()
        {
            _currentFov = baseFov;
            _currentRadius = baseOrbitRadius;
            CacheCameraComponents();
        }

        private void CacheCameraComponents()
        {
            if (playerFollowTarget != null && !_hasBaseFollowOffset)
            {
                _baseFollowLocalOffset = playerFollowTarget.localPosition;
                _hasBaseFollowOffset = true;
            }

            if (freeOrbitCamera != null)
            {
                _freeOrbital = freeOrbitCamera.GetComponent<CinemachineOrbitalFollow>();
                _freeNoise = freeOrbitCamera.GetComponent<CinemachineBasicMultiChannelPerlin>();
                if (_freeOrbital != null && baseOrbitRadius <= 0.1f)
                    baseOrbitRadius = _freeOrbital.Radius;
            }

            if (lockOnCamera != null)
            {
                _lockNoise = lockOnCamera.GetComponent<CinemachineBasicMultiChannelPerlin>();
            }

            if (postProcessVolume != null && postProcessVolume.profile != null &&
                postProcessVolume.profile.TryGet(out _colorAdjustments))
            {
                _baseContrast = _colorAdjustments.contrast.value;
                _basePostExposure = _colorAdjustments.postExposure.value;
                _baseSaturation = _colorAdjustments.saturation.value;
            }
        }

        private void OnEnable()
        {
            if (playerController != null)
                playerController.LockOnToggleRequested += OnLockOnToggleRequested;
        }

        private void OnDisable()
        {
            if (playerController != null)
                playerController.LockOnToggleRequested -= OnLockOnToggleRequested;
            SetCursorLocked(false);
            Time.timeScale = 1f;
        }

        private void Start()
        {
            if (lockCursorOnStart && !Application.isBatchMode)
                SetCursorLocked(true);

            UpdateIndicator();
            ApplyCameraPriorities();
        }

        private void Update()
        {
            if (!Application.isBatchMode && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SetCursorLocked(!_cursorLocked);
            }

            if (_currentTarget != null && (!_currentTarget.IsLockOnAvailable || _currentTarget.LockOnPoint == null))
            {
                ClearLockOn();
            }
            else if (_currentTarget != null && playerFollowTarget != null)
            {
                float sqrDist = (_currentTarget.LockOnPoint.position - playerFollowTarget.position).sqrMagnitude;
                if (sqrDist > lockOnRange * lockOnRange * 1.25f)
                    ClearLockOn();
            }

            float unscaledDt = Time.unscaledDeltaTime;
            TickTraumaAndRecoil(unscaledDt);
            TickDynamicFlightCamera(Time.deltaTime);
        }

        private void LateUpdate()
        {
            UpdateIndicator();
            if (playerFollowTarget != null && _recoilOffset.sqrMagnitude > 0.000001f)
            {
                playerFollowTarget.position += _recoilOffset;
            }
        }

        public void AddDirectionalRecoil(Vector3 worldImpulse, float trauma)
        {
            float scale = shakeStrength;
            if (scale <= 0.001f) return;

            _recoilOffset += worldImpulse * scale;
            _trauma = Mathf.Clamp01(_trauma + trauma * scale);
        }

        public void TriggerHitStop(float duration, float timeScale = 0.05f)
        {
            if (duration <= 0f || !gameObject.activeInHierarchy)
                return;

            StartCoroutine(HitStopRoutine(duration, Mathf.Clamp(timeScale, 0.01f, 1f)));
        }

        private IEnumerator HitStopRoutine(float duration, float slowScale)
        {
            int myId = ++_hitStopId;
            Time.timeScale = slowScale;
            yield return new WaitForSecondsRealtime(duration);
            if (myId == _hitStopId)
            {
                Time.timeScale = 1f;
            }
        }

        public void TriggerImpactFrame(float duration)
        {
            if (duration <= 0f || _colorAdjustments == null || !gameObject.activeInHierarchy)
                return;

            // WCAG 2.3.1: keep large flashes at or below 3 per second
            float now = Time.unscaledTime;
            while (_recentFlashTimes.Count > 0 && now - _recentFlashTimes.Peek() > 1.0f)
                _recentFlashTimes.Dequeue();

            if (_recentFlashTimes.Count >= 3)
                return;

            _recentFlashTimes.Enqueue(now);
            StartCoroutine(ImpactFrameRoutine(Mathf.Min(duration, 0.12f)));
        }

        private IEnumerator ImpactFrameRoutine(float duration)
        {
            int myId = ++_impactFrameId;
            if (reduceFlashes)
            {
                _colorAdjustments.saturation.Override(_baseSaturation - 35f);
            }
            else
            {
                _colorAdjustments.contrast.Override(_baseContrast + impactContrastBoost);
                _colorAdjustments.postExposure.Override(_basePostExposure + impactExposureBoost);
                _colorAdjustments.saturation.Override(-85f);
            }

            yield return new WaitForSecondsRealtime(duration);

            if (myId == _impactFrameId && _colorAdjustments != null)
            {
                _colorAdjustments.contrast.Override(_baseContrast);
                _colorAdjustments.postExposure.Override(_basePostExposure);
                _colorAdjustments.saturation.Override(_baseSaturation);
            }
        }

        private void TickTraumaAndRecoil(float unscaledDt)
        {
            if (unscaledDt <= 0f) return;

            if (_trauma > 0f)
            {
                _trauma = Mathf.Max(0f, _trauma - traumaDecayRate * unscaledDt);
            }

            float boostRumble = 0f;
            if (playerController != null && playerController.Model != null && playerController.Model.IsFlying)
            {
                var m = playerController.Model;
                if (m.IsBoosting || m.IsAirDashing)
                {
                    boostRumble = 0.08f * Mathf.Clamp01(m.SpeedNormalized) * shakeStrength;
                }
            }

            float shake = Mathf.Max(_trauma * _trauma * shakeStrength, boostRumble);
            ApplyNoise(_freeNoise, shake);
            ApplyNoise(_lockNoise, shake);

            if (_recoilOffset.sqrMagnitude > 0.00001f)
            {
                float k = 1f - Mathf.Exp(-recoilReturnRate * unscaledDt);
                _recoilOffset = Vector3.Lerp(_recoilOffset, Vector3.zero, k);
            }
            else
            {
                _recoilOffset = Vector3.zero;
            }
        }

        private void ApplyNoise(CinemachineBasicMultiChannelPerlin noise, float shake)
        {
            if (noise == null) return;
            noise.AmplitudeGain = shake * maxShakeAmplitude;
            noise.FrequencyGain = shake > 0.001f ? maxShakeFrequency : 0f;
        }

        private void TickDynamicFlightCamera(float dt)
        {
            if (dt <= 0f || playerController == null || playerController.Model == null)
                return;

            var model = playerController.Model;
            float speedNorm = Mathf.Clamp01(model.SpeedNormalized);
            if (model.IsAirDashing) _airDashFovTimer = 0.22f;
            else if (_airDashFovTimer > 0f) _airDashFovTimer = Mathf.Max(0f, _airDashFovTimer - dt);

            float targetFov = Mathf.Lerp(baseFov, boostFov, model.IsFlying ? speedNorm : speedNorm * 0.25f);
            if (_airDashFovTimer > 0f)
                targetFov += airDashFovKick;

            float targetRadius = baseOrbitRadius + (model.IsFlying ? boostOrbitPullback * speedNorm : 0f);
            float targetDutch = model.IsFlying ? Mathf.Clamp(-model.LeanAngles.y / 35f, -1f, 1f) * maxDutchDeg : 0f;

            float k = 1f - Mathf.Exp(-cameraFeelDampRate * dt);
            _currentFov = Mathf.Lerp(_currentFov, targetFov, k);
            _currentRadius = Mathf.Lerp(_currentRadius, targetRadius, k);
            _currentDutch = Mathf.Lerp(_currentDutch, targetDutch, k);

            if (freeOrbitCamera != null)
            {
                var lens = freeOrbitCamera.Lens;
                lens.FieldOfView = _currentFov;
                lens.Dutch = _currentDutch;
                freeOrbitCamera.Lens = lens;
            }

            if (_freeOrbital != null)
            {
                _freeOrbital.Radius = _currentRadius;
            }
        }

        public void ToggleLockOn()
        {
            if (_currentTarget != null)
            {
                ClearLockOn();
                return;
            }

            ILockOnTarget best = FindBestTarget();
            if (best != null)
                SetLockOnTarget(best);
        }

        public void SetLockOnTarget(ILockOnTarget target)
        {
            _currentTarget = target;
            if (targetGroup != null)
            {
                targetGroup.Targets.Clear();
                if (playerFollowTarget != null)
                    targetGroup.AddMember(playerFollowTarget, 1f, 1.1f);
                if (target != null && target.LockOnPoint != null)
                    targetGroup.AddMember(target.LockOnPoint, 0.7f, 1.4f);
            }

            if (lockOnCamera != null && target != null && target.LockOnPoint != null)
            {
                lockOnCamera.LookAt = targetGroup != null ? targetGroup.Transform : target.LockOnPoint;
            }

            UpdateIndicator();
            ApplyCameraPriorities();
        }

        public void ClearLockOn()
        {
            _currentTarget = null;
            if (targetGroup != null)
            {
                targetGroup.Targets.Clear();
                if (playerFollowTarget != null)
                    targetGroup.AddMember(playerFollowTarget, 1f, 1.1f);
            }
            UpdateIndicator();
            ApplyCameraPriorities();
        }

        private void UpdateIndicator()
        {
            if (lockOnIndicator == null) return;

            bool active = _currentTarget != null && _currentTarget.LockOnPoint != null;
            if (lockOnIndicator.gameObject.activeSelf != active)
                lockOnIndicator.gameObject.SetActive(active);

            if (!active) return;

            lockOnIndicator.position = _currentTarget.LockOnPoint.position;
            if (Camera.main != null)
            {
                Vector3 toCam = Camera.main.transform.position - lockOnIndicator.position;
                if (toCam.sqrMagnitude > 0.0001f)
                    lockOnIndicator.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
            }
        }

        private void OnLockOnToggleRequested(bool _)
        {
            ToggleLockOn();
        }

        private ILockOnTarget FindBestTarget()
        {
            if (playerFollowTarget == null) return null;

            IReadOnlyList<ILockOnTarget> candidates = LockOnRegistry.Targets;
            ILockOnTarget best = null;
            float bestScore = float.MaxValue;
            Vector3 camFwd = Camera.main != null ? Camera.main.transform.forward : playerFollowTarget.forward;
            camFwd.y = 0f;
            if (camFwd.sqrMagnitude > 0.0001f) camFwd.Normalize();

            for (int i = 0; i < candidates.Count; i++)
            {
                ILockOnTarget c = candidates[i];
                if (c == null || !c.IsLockOnAvailable || c.LockOnPoint == null) continue;

                Vector3 toTarget = c.LockOnPoint.position - playerFollowTarget.position;
                float dist = toTarget.magnitude;
                if (dist > lockOnRange || dist < 0.1f) continue;

                Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z).normalized;
                float anglePenalty = (1f - Vector3.Dot(camFwd, flatDir)) * 8f;
                float score = dist + anglePenalty;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }

            return best;
        }

        private void ApplyCameraPriorities()
        {
            bool locked = _currentTarget != null;
            if (freeOrbitCamera != null) freeOrbitCamera.Priority = locked ? 10 : 20;
            if (lockOnCamera != null) lockOnCamera.Priority = locked ? 25 : 5;
        }

        private void SetCursorLocked(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
