using UnityEngine;

namespace Redliner.Combat
{
    /// <summary>
    /// Moves a spell projectile forward, applies radial impulse to Rigidbodies on hit,
    /// and spawns a particle burst VFX.
    /// </summary>
    public class MagicProjectile : MonoBehaviour
    {
        private Vector3 direction;
        private float speed;
        private float impactForce;
        private Color burstColor;
        private float lifeTimer = 3.5f;
        private bool hasImpacted;

        public void Initialize(Vector3 dir, float moveSpeed, float force, Color color, Material _)
        {
            direction = dir;
            speed = moveSpeed;
            impactForce = force;
            burstColor = color;
        }

        private void Update()
        {
            if (hasImpacted) return;

            transform.position += direction * (speed * Time.deltaTime);
            lifeTimer -= Time.deltaTime;
            if (lifeTimer <= 0f)
            {
                Destroy(gameObject);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (hasImpacted) return;
            if (other.GetComponent<Player.CapoeiraPlayerController>() != null) return;

            hasImpacted = true;

            Vector3 hitPos = transform.position;
            MagicSpellCaster.SpawnBurstParticles(hitPos, burstColor, 40, 8f, 0.45f);

            Collider[] nearby = Physics.OverlapSphere(hitPos, 3.2f);
            foreach (Collider col in nearby)
            {
                Rigidbody rb = col.attachedRigidbody;
                if (rb != null)
                {
                    rb.AddExplosionForce(impactForce, hitPos, 3.2f, 0.8f, ForceMode.Impulse);
                }
            }

            Destroy(gameObject);
        }
    }
}
