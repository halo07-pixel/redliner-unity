using Redliner.Core;
using UnityEngine;

namespace Redliner.Runtime
{
    public sealed class LockOnTargetDummy : MonoBehaviour, ILockOnTarget
    {
        [SerializeField] private string displayName = "Thiết Khôi (Mẫu)";
        [SerializeField] private Transform lockOnPoint;
        [SerializeField] private bool isAvailable = true;

        public Transform LockOnPoint => lockOnPoint != null ? lockOnPoint : transform;
        public bool IsLockOnAvailable => isAvailable && gameObject.activeInHierarchy;
        public string DisplayName => displayName;

        private void OnEnable()
        {
            LockOnRegistry.Register(this);
        }

        private void OnDisable()
        {
            LockOnRegistry.Unregister(this);
        }

        public void SetLockOnPoint(Transform point, string nameLabel = null)
        {
            lockOnPoint = point;
            if (!string.IsNullOrEmpty(nameLabel))
                displayName = nameLabel;
        }
    }
}
