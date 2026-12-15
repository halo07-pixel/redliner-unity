using UnityEngine;

namespace Redliner.Core
{
    public struct FootRaycastSample
    {
        public bool Hit;
        public Vector3 HitPoint;
        public Vector3 HitNormal;
    }

    public struct FootIKSolution
    {
        public float PelvisOffsetY;
        public Vector3 LeftFootPosition;
        public Quaternion LeftFootRotation;
        public float LeftWeight;
        public Vector3 RightFootPosition;
        public Quaternion RightFootRotation;
        public float RightWeight;
    }

    /// <summary>
    /// Pure C# solver computing pelvis drop and Two-Bone Foot IK target poses for uneven 0.16 m steps.
    /// </summary>
    public static class FootIKMath
    {
        public static FootIKSolution Solve(
            float rootY,
            float planarSpeed,
            float runSpeedReference,
            bool isGrounded,
            bool isRollingOrRagdoll,
            float ankleHeightOffset,
            float maxStepDrop,
            float maxStepUp,
            float maxSlopeDeg,
            in FootRaycastSample leftSample,
            Vector3 leftAnimatedPos,
            Quaternion leftAnimatedRot,
            in FootRaycastSample rightSample,
            Vector3 rightAnimatedPos,
            Quaternion rightAnimatedRot)
        {
            var result = new FootIKSolution
            {
                PelvisOffsetY = 0f,
                LeftFootPosition = leftAnimatedPos,
                LeftFootRotation = leftAnimatedRot,
                LeftWeight = 0f,
                RightFootPosition = rightAnimatedPos,
                RightFootRotation = rightAnimatedRot,
                RightWeight = 0f
            };

            if (!isGrounded || isRollingOrRagdoll)
                return result;

            // Full IK weight at idle; gently attenuated while running so swing phase does not drag
            float speedRatio = Mathf.Clamp01(planarSpeed / Mathf.Max(0.1f, runSpeedReference));
            float baseWeight = Mathf.Lerp(1f, 0.45f, speedRatio);

            float leftDelta = leftSample.Hit ? Mathf.Clamp(leftSample.HitPoint.y - rootY, -maxStepDrop, maxStepUp) : 0f;
            float rightDelta = rightSample.Hit ? Mathf.Clamp(rightSample.HitPoint.y - rootY, -maxStepDrop, maxStepUp) : 0f;

            // Drop pelvis to match the lower foot so the lower leg never hyperextends on a 0.16m step
            float lowestDelta = 0f;
            if (leftSample.Hit && rightSample.Hit)
                lowestDelta = Mathf.Min(leftDelta, rightDelta);
            else if (leftSample.Hit)
                lowestDelta = leftDelta;
            else if (rightSample.Hit)
                lowestDelta = rightDelta;

            result.PelvisOffsetY = Mathf.Clamp(lowestDelta, -maxStepDrop, 0f) * baseWeight;

            if (leftSample.Hit)
            {
                float targetY = rootY + leftDelta + ankleHeightOffset;
                result.LeftFootPosition = new Vector3(leftAnimatedPos.x, targetY, leftAnimatedPos.z);
                result.LeftFootRotation = AlignRotationToNormal(leftAnimatedRot, leftSample.HitNormal, maxSlopeDeg);
                result.LeftWeight = baseWeight;
            }

            if (rightSample.Hit)
            {
                float targetY = rootY + rightDelta + ankleHeightOffset;
                result.RightFootPosition = new Vector3(rightAnimatedPos.x, targetY, rightAnimatedPos.z);
                result.RightFootRotation = AlignRotationToNormal(rightAnimatedRot, rightSample.HitNormal, maxSlopeDeg);
                result.RightWeight = baseWeight;
            }

            return result;
        }

        public static Quaternion AlignRotationToNormal(Quaternion animatedRotation, Vector3 hitNormal, float maxSlopeDeg)
        {
            if (hitNormal.sqrMagnitude < 0.0001f)
                return animatedRotation;

            Vector3 n = hitNormal.normalized;
            float angle = Vector3.Angle(Vector3.up, n);
            if (angle > maxSlopeDeg)
            {
                n = Vector3.RotateTowards(Vector3.up, n, maxSlopeDeg * Mathf.Deg2Rad, 0f).normalized;
            }

            Quaternion tilt = Quaternion.FromToRotation(Vector3.up, n);
            return tilt * animatedRotation;
        }
    }
}
