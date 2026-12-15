using Redliner.Core;
using UnityEngine;

namespace Redliner.Runtime
{
    [CreateAssetMenu(menuName = "Redliner/Player Locomotion Config", fileName = "PlayerLocomotionConfig")]
    public sealed class PlayerLocomotionConfigSO : ScriptableObject
    {
        [Header("Core Locomotion")]
        public LocomotionSettings Locomotion = LocomotionSettings.CreateDefault();

        [Header("Collision & Ceiling")]
        public float ColliderRadius = 0.34f;
        public float StepOffset = 0.25f;
        public float SlopeLimit = 45f;
        public float CeilingCheckSkin = 0.04f;
        public LayerMask WorldMask = 1 << 6;

        [Header("Foot IK")]
        public float FootAnkleOffset = 0.09f;
        public float MaxStepCheckHeight = 0.32f;
        public float MaxStepDrop = 0.30f;
        public float MaxFootSlopeDeg = 35f;
        public float FootIkBlendSpeed = 16f;
        public float PelvisIkBlendSpeed = 14f;

        [Header("Camera Shake")]
        public float HardLandingSpeedThreshold = 9.5f;
        public float HardLandingImpulseGain = 0.35f;
        public float RagdollImpulseGain = 0.55f;

        [Header("Ragdoll & Get-Up")]
        public float RagdollAutoGetUpDelay = 1.2f;
        public float RagdollSettleSpeedThreshold = 0.35f;
        public float RagdollBlendDuration = 0.30f;
        public float CrashRagdollSpeedThreshold = 20f;
    }
}
