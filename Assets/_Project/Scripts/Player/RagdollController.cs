using System;
using System.Collections.Generic;
using Redliner.Core;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace Redliner.Runtime
{
    public sealed class RagdollController : MonoBehaviour, IRagdollController
    {
        [Serializable]
        public sealed class BoneEntry
        {
            public Transform Bone;
            public Rigidbody Body;
            public Collider Collider;
            public ConfigurableJoint Joint;
        }

        private struct BoneSnapshot
        {
            public Transform Bone;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
        }

        [SerializeField] private PlayerLocomotionConfigSO config;
        [SerializeField] private CharacterController characterController;
        [SerializeField] private Animator animator;
        [SerializeField] private RigBuilder rigBuilder;
        [SerializeField] private PlayerAnimatorBridge animatorBridge;
        [SerializeField] private Transform hipsBone;
        [SerializeField] private List<BoneEntry> ragdollBones = new List<BoneEntry>();

        private readonly List<BoneSnapshot> _blendSnapshots = new List<BoneSnapshot>();
        private readonly Collider[] _overlapBuffer = new Collider[16];
        private RagdollState _state = RagdollState.Animated;
        private float _ragdollElapsed;
        private float _settledTimer;
        private float _blendTimer;

        public RagdollState State => _state;
        public Transform HipsBone => hipsBone;
        public IReadOnlyList<BoneEntry> RagdollBones => ragdollBones;

        public event Action<RagdollState> StateChanged;

        public void InjectReferences(
            PlayerLocomotionConfigSO cfg,
            CharacterController cc,
            Animator anim,
            RigBuilder rig,
            PlayerAnimatorBridge animBridge,
            Transform hips,
            List<BoneEntry> entries)
        {
            config = cfg;
            characterController = cc;
            animator = anim;
            rigBuilder = rig;
            animatorBridge = animBridge;
            hipsBone = hips;
            ragdollBones = entries ?? new List<BoneEntry>();
            SetRagdollPhysicsActive(false);
        }

        private void Awake()
        {
            SetRagdollPhysicsActive(false);
        }

        public void EnterRagdoll(Vector3 worldImpulse = default)
        {
            if (_state == RagdollState.Ragdoll || _state == RagdollState.Settled)
                return;

            Vector3 inheritedVel = characterController != null && characterController.enabled
                ? characterController.velocity
                : Vector3.zero;

            if (characterController != null) characterController.enabled = false;
            if (rigBuilder != null) rigBuilder.enabled = false;
            if (animator != null) animator.enabled = false;

            SetRagdollPhysicsActive(true);

            foreach (var entry in ragdollBones)
            {
                if (entry.Body == null) continue;
                entry.Body.linearVelocity = inheritedVel;
                entry.Body.angularVelocity = Vector3.zero;
                if (worldImpulse.sqrMagnitude > 0.0001f && (entry.Bone == hipsBone || entry.Joint == null))
                {
                    entry.Body.AddForce(worldImpulse, ForceMode.VelocityChange);
                }
            }

            _ragdollElapsed = 0f;
            _settledTimer = 0f;
            SetState(RagdollState.Ragdoll);
        }

        public bool TryStartGetUp()
        {
            if (_state != RagdollState.Ragdoll && _state != RagdollState.Settled)
                return false;

            if (hipsBone == null)
                return false;

            // Snapshot exact ragdoll pose in world space before repositioning root
            Vector3 hipsWorldPos = hipsBone.position;
            Quaternion hipsWorldRot = hipsBone.rotation;
            // In player.fbx, hipsBone.forward points toward the character's back
            bool isFaceDown = Vector3.Dot(hipsBone.forward, Vector3.up) > 0f;

            var worldSnapshots = new Dictionary<Transform, Quaternion>(ragdollBones.Count);
            foreach (var entry in ragdollBones)
            {
                if (entry.Bone != null)
                {
                    worldSnapshots[entry.Bone] = entry.Bone.rotation;
                }
            }

            // Compute safe ground point & push capsule clear of World walls/pillars
            Vector3 safeRootPos = ResolveSafeStandingPosition(hipsWorldPos);
            Vector3 flatYawDir = isFaceDown ? -hipsBone.up : hipsBone.up;
            flatYawDir.y = 0f;
            if (flatYawDir.sqrMagnitude < 0.001f)
            {
                flatYawDir = transform.forward;
            }
            flatYawDir.Normalize();

            SetRagdollPhysicsActive(false);

            transform.SetPositionAndRotation(safeRootPos, Quaternion.LookRotation(flatYawDir, Vector3.up));

            // Restore snapshot rotations in new root space so blend starts seamlessly with zero pop
            hipsBone.position = hipsWorldPos;
            hipsBone.rotation = hipsWorldRot;
            foreach (var kv in worldSnapshots)
            {
                kv.Key.rotation = kv.Value;
            }

            _blendSnapshots.Clear();
            foreach (var entry in ragdollBones)
            {
                if (entry.Bone == null) continue;
                _blendSnapshots.Add(new BoneSnapshot
                {
                    Bone = entry.Bone,
                    LocalPosition = entry.Bone.localPosition,
                    LocalRotation = entry.Bone.localRotation
                });
            }

            if (animator != null)
            {
                animator.enabled = true;
                if (animatorBridge != null)
                {
                    animatorBridge.PlayGetUpClip(isFaceDown);
                }
            }

            _blendTimer = 0f;
            SetState(RagdollState.BlendingToGetUp);
            return true;
        }

        private void Update()
        {
            if (_state == RagdollState.Ragdoll)
            {
                _ragdollElapsed += Time.deltaTime;
                float settleSpeed = config != null ? config.RagdollSettleSpeedThreshold : 0.35f;
                float autoDelay = config != null ? config.RagdollAutoGetUpDelay : 1.2f;

                Rigidbody hipsRb = FindHipsBody();
                bool isStill = hipsRb == null ||
                               (hipsRb.linearVelocity.sqrMagnitude < settleSpeed * settleSpeed &&
                                hipsRb.angularVelocity.sqrMagnitude < settleSpeed * settleSpeed);

                if (isStill)
                    _settledTimer += Time.deltaTime;
                else
                    _settledTimer = 0f;

                if (_settledTimer >= 0.35f && _ragdollElapsed >= autoDelay)
                {
                    SetState(RagdollState.Settled);
                    TryStartGetUp();
                }
                else if (_ragdollElapsed >= autoDelay + 2.5f)
                {
                    // Failsafe so player never stays stuck ragdolled on slopes
                    SetState(RagdollState.Settled);
                    TryStartGetUp();
                }
            }
        }

        private void LateUpdate()
        {
            if (_state != RagdollState.BlendingToGetUp)
                return;

            float blendDuration = config != null ? Mathf.Max(0.05f, config.RagdollBlendDuration) : 0.30f;
            _blendTimer += Time.deltaTime;
            float t = Mathf.Clamp01(_blendTimer / blendDuration);

            // Animator has already written target pose for this frame; blend from snapshot -> Animator pose
            for (int i = 0; i < _blendSnapshots.Count; i++)
            {
                var snap = _blendSnapshots[i];
                if (snap.Bone == null) continue;
                if (snap.Bone == hipsBone)
                {
                    snap.Bone.localPosition = Vector3.Lerp(snap.LocalPosition, snap.Bone.localPosition, t);
                }
                snap.Bone.localRotation = Quaternion.Slerp(snap.LocalRotation, snap.Bone.localRotation, t);
            }

            if (t >= 1f)
            {
                // Finish get-up animation clip before returning full locomotion control
                bool clipDone = true;
                if (animator != null && animator.enabled)
                {
                    var st = animator.GetCurrentAnimatorStateInfo(0);
                    clipDone = st.normalizedTime >= 0.92f || (!st.IsName("GetUpFront") && !st.IsName("GetUpBack"));
                }

                if (clipDone || _blendTimer >= blendDuration + 0.9f)
                {
                    if (rigBuilder != null) rigBuilder.enabled = true;
                    if (characterController != null) characterController.enabled = true;
                    SetState(RagdollState.Animated);
                }
            }
        }

        private Vector3 ResolveSafeStandingPosition(Vector3 hipsPos)
        {
            LayerMask mask = config != null ? config.WorldMask : (1 << 6);
            float radius = config != null ? config.ColliderRadius : 0.34f;
            float height = config != null ? config.Locomotion.StandingHeight : 1.85f;

            Vector3 pos = hipsPos;
            if (Physics.Raycast(hipsPos + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 4.0f, mask, QueryTriggerInteraction.Ignore))
            {
                pos.y = hit.point.y;
            }
            else
            {
                pos.y = transform.position.y;
            }

            // Push standing capsule out of any nearby pillar/wall colliders (zero GC alloc)
            for (int iter = 0; iter < 4; iter++)
            {
                Vector3 p0 = pos + Vector3.up * (radius + 0.06f);
                Vector3 p1 = pos + Vector3.up * Mathf.Max(radius + 0.1f, height - radius);
                int hitCount = Physics.OverlapCapsuleNonAlloc(p0, p1, radius, _overlapBuffer, mask, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int c = 0; c < hitCount; c++)
                {
                    Collider col = _overlapBuffer[c];
                    if (col == null) continue;
                    Vector3 sample = pos + Vector3.up * (height * 0.5f);
                    Vector3 closest = col.ClosestPoint(sample);
                    Vector3 push = sample - closest;
                    push.y = 0f;
                    float dist = push.magnitude;
                    if (dist < radius + 0.02f)
                    {
                        Vector3 dir = dist > 0.0001f ? push / dist : -transform.forward;
                        pos += dir * (radius + 0.04f - dist);
                        moved = true;
                    }
                }
                if (!moved) break;
            }

            // Snap Y to ground again after horizontal depenetration
            if (Physics.Raycast(pos + Vector3.up * 1.2f, Vector3.down, out RaycastHit finalHit, 3.0f, mask, QueryTriggerInteraction.Ignore))
            {
                pos.y = finalHit.point.y;
            }

            return pos;
        }

        private void SetRagdollPhysicsActive(bool active)
        {
            foreach (var entry in ragdollBones)
            {
                if (entry.Collider != null)
                {
                    entry.Collider.enabled = active;
                }
                if (entry.Body != null)
                {
                    entry.Body.isKinematic = !active;
                    entry.Body.detectCollisions = active;
                    entry.Body.interpolation = active ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
                    entry.Body.collisionDetectionMode = active
                        ? CollisionDetectionMode.ContinuousSpeculative
                        : CollisionDetectionMode.Discrete;
                }
            }
        }

        private Rigidbody FindHipsBody()
        {
            foreach (var entry in ragdollBones)
            {
                if (entry.Bone == hipsBone && entry.Body != null)
                    return entry.Body;
            }
            return ragdollBones.Count > 0 ? ragdollBones[0].Body : null;
        }

        private void SetState(RagdollState next)
        {
            if (_state == next) return;
            _state = next;
            StateChanged?.Invoke(_state);
        }
    }
}
