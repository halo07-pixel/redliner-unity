using Redliner.Core;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace Redliner.Runtime
{
    public sealed class FootIKSolver : MonoBehaviour
    {
        [SerializeField] private PlayerLocomotionConfigSO config;
        [SerializeField] private Rig rig;
        [SerializeField] private OverrideTransform pelvisOverride;
        [SerializeField] private TwoBoneIKConstraint leftFootIK;
        [SerializeField] private TwoBoneIKConstraint rightFootIK;
        [SerializeField] private Transform leftFootTarget;
        [SerializeField] private Transform rightFootTarget;
        [SerializeField] private Transform leftFootBone;
        [SerializeField] private Transform rightFootBone;

        private float _smoothedPelvisY;
        private float _smoothedLeftWeight;
        private float _smoothedRightWeight;

        public float CurrentPelvisOffsetY => _smoothedPelvisY;
        public float CurrentLeftWeight => _smoothedLeftWeight;
        public float CurrentRightWeight => _smoothedRightWeight;

        public void InjectReferences(
            PlayerLocomotionConfigSO cfg,
            Rig targetRig,
            OverrideTransform pelvis,
            TwoBoneIKConstraint leftIk,
            TwoBoneIKConstraint rightIk,
            Transform leftTarget,
            Transform rightTarget,
            Transform leftBone,
            Transform rightBone)
        {
            config = cfg;
            rig = targetRig;
            pelvisOverride = pelvis;
            leftFootIK = leftIk;
            rightFootIK = rightIk;
            leftFootTarget = leftTarget;
            rightFootTarget = rightTarget;
            leftFootBone = leftBone;
            rightFootBone = rightBone;
        }

        public void TickIK(float deltaTime, float planarSpeed, bool isGrounded, bool isRollingOrRagdoll)
        {
            if (rig == null || leftFootBone == null || rightFootBone == null)
                return;

            float ankleOffset = config != null ? config.FootAnkleOffset : 0.09f;
            float maxCheck = config != null ? config.MaxStepCheckHeight : 0.32f;
            float maxDrop = config != null ? config.MaxStepDrop : 0.30f;
            float maxSlope = config != null ? config.MaxFootSlopeDeg : 35f;
            float runRef = config != null ? config.Locomotion.MoveSpeed : 6.2f;
            float ikBlend = config != null ? config.FootIkBlendSpeed : 16f;
            float pelvisBlend = config != null ? config.PelvisIkBlendSpeed : 14f;
            LayerMask mask = config != null ? config.WorldMask : (1 << 6);

            float rootY = transform.position.y;
            FootRaycastSample leftSample = SampleFootGround(leftFootBone.position, rootY, maxCheck, maxDrop, mask);
            FootRaycastSample rightSample = SampleFootGround(rightFootBone.position, rootY, maxCheck, maxDrop, mask);

            FootIKSolution sol = FootIKMath.Solve(
                rootY,
                planarSpeed,
                runRef,
                isGrounded,
                isRollingOrRagdoll,
                ankleOffset,
                maxDrop,
                maxCheck,
                maxSlope,
                leftSample,
                leftFootBone.position,
                leftFootBone.rotation,
                rightSample,
                rightFootBone.position,
                rightFootBone.rotation);

            float tWeight = 1f - Mathf.Exp(-ikBlend * Mathf.Max(0.0001f, deltaTime));
            float tPelvis = 1f - Mathf.Exp(-pelvisBlend * Mathf.Max(0.0001f, deltaTime));

            _smoothedPelvisY = Mathf.Lerp(_smoothedPelvisY, sol.PelvisOffsetY, tPelvis);
            _smoothedLeftWeight = Mathf.Lerp(_smoothedLeftWeight, sol.LeftWeight, tWeight);
            _smoothedRightWeight = Mathf.Lerp(_smoothedRightWeight, sol.RightWeight, tWeight);

            if (pelvisOverride != null)
            {
                var data = pelvisOverride.data;
                data.position = new Vector3(0f, _smoothedPelvisY, 0f);
                pelvisOverride.data = data;
                pelvisOverride.weight = Mathf.Max(_smoothedLeftWeight, _smoothedRightWeight);
            }

            if (leftFootIK != null && leftFootTarget != null)
            {
                leftFootTarget.SetPositionAndRotation(sol.LeftFootPosition, sol.LeftFootRotation);
                leftFootIK.weight = _smoothedLeftWeight;
            }

            if (rightFootIK != null && rightFootTarget != null)
            {
                rightFootTarget.SetPositionAndRotation(sol.RightFootPosition, sol.RightFootRotation);
                rightFootIK.weight = _smoothedRightWeight;
            }
        }

        private static FootRaycastSample SampleFootGround(Vector3 footPos, float rootY, float maxCheck, float maxDrop, LayerMask mask)
        {
            Vector3 origin = new Vector3(footPos.x, rootY + maxCheck, footPos.z);
            float distance = maxCheck + maxDrop + 0.05f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, distance, mask, QueryTriggerInteraction.Ignore))
            {
                return new FootRaycastSample
                {
                    Hit = true,
                    HitPoint = hit.point,
                    HitNormal = hit.normal
                };
            }

            return default;
        }
    }
}
