using UnityEngine;
using UnityEngine.InputSystem;

namespace Redliner.Player
{
    /// <summary>
    /// Third-person Capoeira character controller driving Ginga locomotion,
    /// Esquiva/Au dodges, combo attacks, and spell casting triggers.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class CapoeiraPlayerController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 5.5f;
        [SerializeField] private float sprintSpeed = 8.5f;
        [SerializeField] private float rotationSpeed = 12f;
        [SerializeField] private float gravity = -20f;
        [SerializeField] private float jumpHeight = 1.6f;

        [Header("Combat & Dodge")]
        [SerializeField] private int totalAttackVariations = 12;
        [SerializeField] private int totalDodgeVariations = 9;
        [SerializeField] private float comboResetTime = 1.4f;
        [SerializeField] private float actionLockDuration = 0.45f;

        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Combat.MagicSpellCaster spellCaster;

        private CharacterController controller;
        private Vector3 verticalVelocity;
        private float actionLockTimer;
        private float comboResetTimer;
        private int currentAttackIndex;
        private int currentDodgeIndex;
        private int currentStanceIndex;

        public string CurrentActionLabel { get; private set; } = "Ginga Stance 1";
        public int CurrentStanceNumber => currentStanceIndex + 1;

        private static readonly int HashMoveSpeed = Animator.StringToHash("MoveSpeed");
        private static readonly int HashMoveX = Animator.StringToHash("MoveX");
        private static readonly int HashMoveZ = Animator.StringToHash("MoveZ");
        private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int HashAttackTrigger = Animator.StringToHash("AttackTrigger");
        private static readonly int HashAttackIndex = Animator.StringToHash("AttackIndex");
        private static readonly int HashDodgeTrigger = Animator.StringToHash("DodgeTrigger");
        private static readonly int HashDodgeIndex = Animator.StringToHash("DodgeIndex");
        private static readonly int HashSpellTrigger = Animator.StringToHash("SpellTrigger");
        private static readonly int HashStanceIndex = Animator.StringToHash("StanceIndex");

        private static readonly string[] AttackNames =
        {
            "Bencao", "Pontera", "Martelo 2", "Martelo 3",
            "Armada", "Chapa 2", "Chapa Giratoria", "Meia Lua de Compasso",
            "Meia Lua de Frente", "Queshada", "Rasteira", "Martelo do Chau"
        };

        private static readonly string[] DodgeNames =
        {
            "Esquiva 1", "Esquiva 2", "Esquiva 3", "Esquiva 4",
            "Esquiva 5", "Au", "Au to Role", "Macaco Side", "Troca"
        };

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (spellCaster == null) spellCaster = GetComponent<Combat.MagicSpellCaster>();
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            UpdateTimers(dt);

            Vector2 moveInput = ReadMoveInput();
            bool isSprinting = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;

            HandleMovement(moveInput, isSprinting, dt);
            HandleActions();
        }

        private void UpdateTimers(float dt)
        {
            if (actionLockTimer > 0f)
            {
                actionLockTimer -= dt;
                if (actionLockTimer <= 0f)
                {
                    CurrentActionLabel = "Ginga";
                }
            }

            if (comboResetTimer > 0f)
            {
                comboResetTimer -= dt;
                if (comboResetTimer <= 0f)
                {
                    currentAttackIndex = 0;
                }
            }
        }

        private Vector2 ReadMoveInput()
        {
            if (Keyboard.current == null) return Vector2.zero;

            float x = 0f;
            float y = 0f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) y += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) y -= 1f;

            Vector2 raw = new Vector2(x, y);
            return raw.sqrMagnitude > 1f ? raw.normalized : raw;
        }

        private void HandleMovement(Vector2 input, bool isSprinting, float dt)
        {
            bool grounded = controller.isGrounded;
            if (grounded && verticalVelocity.y < 0f)
            {
                verticalVelocity.y = -2f;
            }

            Vector3 camForward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
            Vector3 camRight = cameraTransform != null ? cameraTransform.right : Vector3.right;
            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();

            Vector3 moveDir = (camForward * input.y + camRight * input.x);
            float targetSpeed = isSprinting ? sprintSpeed : moveSpeed;
            float speedFactor = input.magnitude;

            if (actionLockTimer > 0f)
            {
                speedFactor *= 0.25f;
            }

            if (moveDir.sqrMagnitude > 0.001f && actionLockTimer <= 0.1f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * dt);
            }

            if (grounded && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && actionLockTimer <= 0f)
            {
                verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            verticalVelocity.y += gravity * dt;

            Vector3 finalVelocity = moveDir.normalized * (targetSpeed * speedFactor) + verticalVelocity;
            controller.Move(finalVelocity * dt);

            if (animator != null)
            {
                float animSpeed = speedFactor * (isSprinting ? 1.5f : 1f);
                Vector3 localMove = moveDir.sqrMagnitude > 0.001f
                    ? transform.InverseTransformDirection(moveDir.normalized) * animSpeed
                    : Vector3.zero;

                animator.SetFloat(HashMoveSpeed, animSpeed, 0.1f, dt);
                animator.SetFloat(HashMoveX, localMove.x, 0.1f, dt);
                animator.SetFloat(HashMoveZ, localMove.z, 0.1f, dt);
                animator.SetBool(HashIsGrounded, grounded);
                animator.SetInteger(HashStanceIndex, currentStanceIndex);
            }
        }

        private void HandleActions()
        {
            if (actionLockTimer > 0f) return;

            bool attackPressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            bool spellOrbPressed = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
            bool novaPressed = Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
            bool dodgePressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            bool stancePressed = Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame;

            if (stancePressed)
            {
                currentStanceIndex = (currentStanceIndex + 1) % 3;
                CurrentActionLabel = $"Ginga Stance {currentStanceIndex + 1}";
            }

            if (attackPressed)
            {
                TriggerAttack(true);
            }
            else if (spellOrbPressed)
            {
                TriggerSpellOrb();
            }
            else if (novaPressed)
            {
                TriggerArcaneNova();
            }
            else if (dodgePressed)
            {
                TriggerDodge();
            }
        }

        private void TriggerAttack(bool withKickWave)
        {
            if (animator == null) return;

            animator.SetInteger(HashAttackIndex, currentAttackIndex);
            animator.SetTrigger(HashAttackTrigger);

            CurrentActionLabel = AttackNames[currentAttackIndex % AttackNames.Length];
            currentAttackIndex = (currentAttackIndex + 1) % totalAttackVariations;
            comboResetTimer = comboResetTime;
            actionLockTimer = actionLockDuration;

            if (withKickWave && spellCaster != null)
            {
                spellCaster.CastKickWave(transform.forward);
            }
        }

        private void TriggerDodge()
        {
            if (animator == null) return;

            animator.SetInteger(HashDodgeIndex, currentDodgeIndex);
            animator.SetTrigger(HashDodgeTrigger);

            CurrentActionLabel = DodgeNames[currentDodgeIndex % DodgeNames.Length];
            currentDodgeIndex = (currentDodgeIndex + 1) % totalDodgeVariations;
            actionLockTimer = actionLockDuration;
        }

        private void TriggerSpellOrb()
        {
            if (animator != null)
            {
                animator.SetTrigger(HashSpellTrigger);
            }

            CurrentActionLabel = "Magic Orb";
            actionLockTimer = 0.35f;

            if (spellCaster != null)
            {
                Vector3 aimDir = cameraTransform != null ? cameraTransform.forward : transform.forward;
                aimDir.y = Mathf.Clamp(aimDir.y, -0.25f, 0.35f);
                spellCaster.CastMagicOrb(aimDir.normalized);
            }
        }

        private void TriggerArcaneNova()
        {
            if (animator != null)
            {
                animator.SetInteger(HashAttackIndex, 7); // Meia Lua de Compasso spin
                animator.SetTrigger(HashAttackTrigger);
            }

            CurrentActionLabel = "Arcane Nova";
            actionLockTimer = 0.55f;

            if (spellCaster != null)
            {
                spellCaster.CastArcaneNova();
            }
        }
    }
}
