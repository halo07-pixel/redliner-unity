using UnityEngine;

namespace Redliner.Runtime
{
    public sealed class PlayerAnimatorBridge : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int VerticalVelHash = Animator.StringToHash("VerticalVelocity");
        private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
        private static readonly int IsFlyingHash = Animator.StringToHash("IsFlying");
        private static readonly int IsBoostingHash = Animator.StringToHash("IsBoosting");
        private static readonly int RollHash = Animator.StringToHash("Roll");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int LandHash = Animator.StringToHash("Land");
        private static readonly int AirDashHash = Animator.StringToHash("AirDash");

        [SerializeField] private Animator animator;
        [SerializeField] private float speedDampTime = 0.08f;

        public Animator Animator => animator;

        public void SetAnimator(Animator target)
        {
            animator = target;
        }

        public void UpdateLocomotion(
            float normalizedSpeed,
            bool isGrounded,
            float verticalVelocity,
            bool isCrouching,
            bool isFlying = false,
            bool isBoosting = false)
        {
            if (animator == null || !animator.enabled)
                return;

            animator.SetFloat(SpeedHash, Mathf.Clamp01(normalizedSpeed), speedDampTime, Time.deltaTime);
            animator.SetBool(IsGroundedHash, isGrounded);
            animator.SetFloat(VerticalVelHash, verticalVelocity);
            animator.SetBool(IsCrouchingHash, isCrouching);
            animator.SetBool(IsFlyingHash, isFlying);
            animator.SetBool(IsBoostingHash, isBoosting);
        }

        public void TriggerRoll()
        {
            if (animator != null && animator.enabled)
                animator.SetTrigger(RollHash);
        }

        public void TriggerJump()
        {
            if (animator != null && animator.enabled)
                animator.SetTrigger(JumpHash);
        }

        public void TriggerLand()
        {
            if (animator != null && animator.enabled)
                animator.SetTrigger(LandHash);
        }

        public void TriggerAirDash()
        {
            if (animator != null && animator.enabled)
                animator.SetTrigger(AirDashHash);
        }

        public void PlayGetUpClip(bool faceDown)
        {
            if (animator == null)
                return;

            string stateName = faceDown ? "GetUpFront" : "GetUpBack";
            animator.Play(stateName, 0, 0f);
            animator.Update(0f);
        }
    }
}
