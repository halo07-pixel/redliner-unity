using UnityEngine;
using UnityEngine.InputSystem;

namespace Redliner.Player
{
    /// <summary>
    /// Smooth third-person orbital camera with mouse look and scroll zoom.
    /// Press Tab or Escape to toggle cursor lock.
    /// </summary>
    public class ThirdPersonOrbitCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.35f, 0f);
        [SerializeField] private float distance = 4.8f;
        [SerializeField] private float minDistance = 2.2f;
        [SerializeField] private float maxDistance = 12f;
        [SerializeField] private float sensitivity = 0.18f;
        [SerializeField] private float minPitch = -25f;
        [SerializeField] private float maxPitch = 65f;
        [SerializeField] private float followSmooth = 15f;

        private float yaw;
        private float pitch = 18f;
        private bool cursorLocked = true;

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }

        private void Start()
        {
            if (target == null)
            {
                var player = FindFirstObjectByType<CapoeiraPlayerController>();
                if (player != null) target = player.transform;
            }

            SetCursorLock(true);
        }

        private void LateUpdate()
        {
            if (Keyboard.current != null && (Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                SetCursorLock(!cursorLocked);
            }

            if (Mouse.current != null)
            {
                if (cursorLocked)
                {
                    Vector2 delta = Mouse.current.delta.ReadValue();
                    yaw += delta.x * sensitivity;
                    pitch = Mathf.Clamp(pitch - delta.y * sensitivity, minPitch, maxPitch);
                }

                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    distance = Mathf.Clamp(distance - scroll * 0.004f, minDistance, maxDistance);
                }
            }

            if (target == null) return;

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 desiredPos = target.position + targetOffset - (rot * Vector3.forward) * distance;
            transform.position = Vector3.Lerp(transform.position, desiredPos, followSmooth * Time.deltaTime);
            transform.LookAt(target.position + targetOffset);
        }

        private void SetCursorLock(bool locked)
        {
            cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
