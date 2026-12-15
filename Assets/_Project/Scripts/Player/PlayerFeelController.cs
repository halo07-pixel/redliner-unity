using System.Collections;
using Redliner.Core;
using UnityEngine;

namespace Redliner.Runtime
{
    /// <summary>
    /// Visual game-feel layer driven by PlayerController/Movement events:
    /// ground acceleration lean, 3D flight pitch/bank, squash-and-stretch via Ease.OutBack,
    /// wing trails, speed lines, ground skim wake, and accessibility shake-strength scaling.
    /// </summary>
    public sealed class PlayerFeelController : MonoBehaviour
    {
        [Header("Targets")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private ParticleSystem dustPuffParticles;
        [SerializeField] private ParticleSystem rollAccentParticles;
        [SerializeField] private ParticleSystem speedLinesParticles;
        [SerializeField] private ParticleSystem groundSkimWakeParticles;
        [SerializeField] private TrailRenderer[] flightTrails;
        [SerializeField] private LayerMask worldMask = 1 << 6;

        [Header("Ground Lean")]
        [SerializeField] private float maxGroundPitchDeg = 5.5f;
        [SerializeField] private float maxGroundBankDeg = 4.5f;
        [SerializeField] private float leanDampRate = 12f;

        [Header("Ground Skim Wake")]
        [SerializeField] private float skimMaxHeight = 2.6f;
        [SerializeField] private float skimMinSpeed = 10f;
        [SerializeField] private float skimEmitInterval = 0.04f;

        [Header("Squash & Stretch")]
        [SerializeField] private float popDuration = 0.16f;
        [SerializeField] private Vector3 jumpStretchScale = new Vector3(0.92f, 1.12f, 0.92f);
        [SerializeField] private Vector3 landSquashScale = new Vector3(1.12f, 0.84f, 1.12f);
        [SerializeField] private Vector3 dashStretchScale = new Vector3(0.86f, 0.90f, 1.24f);

        [Header("Accessibility")]
        [Range(0f, 1f)]
        [SerializeField] private float shakeStrength = 0.85f;

        private Vector3 _baseScale = Vector3.one;
        private Vector3 _prevPlanarVel;
        private Vector3 _currentPlanarVel;
        private Vector3 _currentFacing = Vector3.forward;
        private bool _isGrounded = true;
        private bool _isFlying;
        private bool _isBoosting;
        private bool _isAirDashing;
        private Vector2 _flightLeanAngles;
        private float _playerPosY;
        private float _pitch;
        private float _bank;
        private float _skimTimer;
        private Coroutine _scaleRoutine;

        public float ShakeStrength
        {
            get => shakeStrength;
            set => shakeStrength = Mathf.Clamp01(value);
        }

        public Quaternion CurrentLeanRotation => Quaternion.Euler(_pitch, 0f, _bank);
        public ParticleSystem DustPuffParticles => dustPuffParticles;
        public ParticleSystem RollAccentParticles => rollAccentParticles;

        public void InjectReferences(
            Transform visual,
            ParticleSystem dust,
            ParticleSystem rollAccent,
            ParticleSystem speedLines = null,
            ParticleSystem groundSkim = null,
            TrailRenderer[] trails = null)
        {
            visualRoot = visual;
            dustPuffParticles = dust;
            rollAccentParticles = rollAccent;
            if (speedLines != null) speedLinesParticles = speedLines;
            if (groundSkim != null) groundSkimWakeParticles = groundSkim;
            if (trails != null) flightTrails = trails;
            if (visualRoot != null) _baseScale = visualRoot.localScale;
            SetTrailsEmitting(false);
        }

        private void Awake()
        {
            if (visualRoot != null)
                _baseScale = visualRoot.localScale;
            SetTrailsEmitting(false);
            SetSpeedLinesActive(false);
        }

        public void SetMotionSample(
            Vector3 planarVel,
            Vector3 facingDir,
            bool isGrounded,
            bool isFlying = false,
            bool isBoosting = false,
            bool isAirDashing = false,
            Vector2 flightLeanAngles = default,
            float playerPosY = 0f)
        {
            _prevPlanarVel = _currentPlanarVel;
            _currentPlanarVel = planarVel;
            _currentFacing = facingDir.sqrMagnitude > 0.001f ? facingDir.normalized : Vector3.forward;
            _isGrounded = isGrounded;
            _isFlying = isFlying;
            _isBoosting = isBoosting;
            _isAirDashing = isAirDashing;
            _flightLeanAngles = flightLeanAngles;
            _playerPosY = playerPosY;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            float targetPitch = 0f;
            float targetBank = 0f;

            if (_isFlying || _isAirDashing)
            {
                targetPitch = _flightLeanAngles.x;
                targetBank = _flightLeanAngles.y;
            }
            else if (_isGrounded && _currentPlanarVel.sqrMagnitude > 0.25f)
            {
                float fixedDt = Mathf.Max(0.0001f, Time.fixedDeltaTime);
                Vector3 accel = (_currentPlanarVel - _prevPlanarVel) / fixedDt;
                float fwdAccel = Vector3.Dot(accel, _currentFacing);
                Vector3 right = Vector3.Cross(Vector3.up, _currentFacing);
                float latAccel = Vector3.Dot(accel, right);

                targetPitch = Mathf.Clamp(fwdAccel / 32f, -1f, 1f) * maxGroundPitchDeg;
                targetBank = Mathf.Clamp(-latAccel / 28f, -1f, 1f) * maxGroundBankDeg;
            }

            float t = 1f - Mathf.Exp(-leanDampRate * dt);
            _pitch = Mathf.Lerp(_pitch, targetPitch, t);
            _bank = Mathf.Lerp(_bank, targetBank, t);

            TickGroundSkimWake(dt);
        }

        private void TickGroundSkimWake(float dt)
        {
            if (groundSkimWakeParticles == null || !_isFlying)
                return;

            if (_currentPlanarVel.sqrMagnitude < skimMinSpeed * skimMinSpeed)
                return;

            _skimTimer -= dt;
            if (_skimTimer > 0f)
                return;

            Vector3 origin = transform.position + Vector3.up * 0.5f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, skimMaxHeight + 0.5f, worldMask, QueryTriggerInteraction.Ignore))
            {
                groundSkimWakeParticles.transform.position = hit.point + Vector3.up * 0.08f;
                groundSkimWakeParticles.Emit(_isBoosting ? 4 : 2);
                _skimTimer = skimEmitInterval;
            }
        }

        public void OnJumped()
        {
            PlayScalePop(jumpStretchScale);
            EmitDust(4);
        }

        public void OnLanded(float impactSpeed)
        {
            float factor = Mathf.Clamp01(impactSpeed / 12f);
            Vector3 squash = Vector3.Lerp(Vector3.one, landSquashScale, Mathf.Max(0.45f, factor));
            PlayScalePop(squash);
            EmitDust(impactSpeed > 7f ? 8 : 4);
        }

        public void OnRolled()
        {
            EmitDust(5);
            if (rollAccentParticles != null)
                rollAccentParticles.Emit(8);
        }

        public void OnFlightStateChanged(bool isFlying)
        {
            SetTrailsEmitting(isFlying);
            if (!isFlying)
            {
                SetSpeedLinesActive(false);
            }
            else if (rollAccentParticles != null)
            {
                rollAccentParticles.Emit(10);
            }
        }

        public void OnBoostStateChanged(bool isBoosting)
        {
            SetSpeedLinesActive(isBoosting);
            if (isBoosting && rollAccentParticles != null)
            {
                rollAccentParticles.Emit(6);
            }
        }

        public void OnAirDashed(Vector3 _)
        {
            PlayScalePop(dashStretchScale);
            SetTrailsEmitting(true);
            if (rollAccentParticles != null)
                rollAccentParticles.Emit(14);
        }

        private void SetTrailsEmitting(bool emitting)
        {
            if (flightTrails == null) return;
            for (int i = 0; i < flightTrails.Length; i++)
            {
                if (flightTrails[i] != null)
                    flightTrails[i].emitting = emitting;
            }
        }

        private void SetSpeedLinesActive(bool active)
        {
            if (speedLinesParticles == null) return;
            var emission = speedLinesParticles.emission;
            emission.enabled = active;
            if (active && !speedLinesParticles.isPlaying)
                speedLinesParticles.Play();
        }

        private void EmitDust(int count)
        {
            if (dustPuffParticles != null)
                dustPuffParticles.Emit(count);
        }

        private void PlayScalePop(Vector3 startRelativeScale)
        {
            if (visualRoot == null || !gameObject.activeInHierarchy)
                return;

            if (_scaleRoutine != null)
                StopCoroutine(_scaleRoutine);

            _scaleRoutine = StartCoroutine(PopRoutine(startRelativeScale));
        }

        private IEnumerator PopRoutine(Vector3 startRelativeScale)
        {
            Vector3 startScale = Vector3.Scale(_baseScale, startRelativeScale);
            yield return Ease.Tween(
                popDuration,
                k =>
                {
                    if (visualRoot != null)
                        visualRoot.localScale = Vector3.LerpUnclamped(startScale, _baseScale, k);
                },
                Ease.OutBack,
                unscaled: false);

            if (visualRoot != null)
                visualRoot.localScale = _baseScale;
            _scaleRoutine = null;
        }
    }
}
