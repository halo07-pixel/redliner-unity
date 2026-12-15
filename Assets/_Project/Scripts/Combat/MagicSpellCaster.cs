using UnityEngine;

namespace Redliner.Combat
{
    /// <summary>
    /// Spawns glowing URP spell projectiles, kick shockwaves, and Arcane Nova bursts.
    /// </summary>
    public class MagicSpellCaster : MonoBehaviour
    {
        [Header("Spawn & Force")]
        [SerializeField] private float castHeight = 1.15f;
        [SerializeField] private float castForwardOffset = 0.85f;
        [SerializeField] private float orbSpeed = 24f;
        [SerializeField] private float novaRadius = 8f;
        [SerializeField] private float novaForce = 18f;

        [Header("Colors")]
        [SerializeField] private Color orbColor = new Color(0.2f, 0.75f, 1f, 1f);
        [SerializeField] private Color kickWaveColor = new Color(1f, 0.45f, 0.12f, 1f);
        [SerializeField] private Color novaColor = new Color(0.65f, 0.25f, 1f, 1f);

        private Material particleMat;

        private void Awake()
        {
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader == null) particleShader = Shader.Find("Particles/Standard Unlit");
            if (particleShader != null)
            {
                particleMat = new Material(particleShader);
                particleMat.SetColor("_BaseColor", Color.white);
            }
        }

        public void CastMagicOrb(Vector3 direction)
        {
            Vector3 spawnPos = transform.position + Vector3.up * castHeight + transform.forward * castForwardOffset;
            SpawnProjectile("MagicOrb", spawnPos, direction, orbSpeed, 0.28f, orbColor, 16f);
        }

        public void CastKickWave(Vector3 direction)
        {
            Vector3 spawnPos = transform.position + Vector3.up * 0.9f + transform.forward * 0.95f;
            SpawnProjectile("CapoeiraKickWave", spawnPos, direction, 18f, 0.42f, kickWaveColor, 12f);
        }

        public void CastArcaneNova()
        {
            Vector3 center = transform.position + Vector3.up * 0.6f;
            SpawnBurstParticles(center, novaColor, 90, 12f, 0.65f);

            Collider[] hits = Physics.OverlapSphere(center, novaRadius);
            foreach (Collider hit in hits)
            {
                Rigidbody rb = hit.attachedRigidbody;
                if (rb != null)
                {
                    rb.AddExplosionForce(novaForce, center, novaRadius, 1.2f, ForceMode.Impulse);
                }
            }
        }

        private void SpawnProjectile(string label, Vector3 pos, Vector3 dir, float speed, float radius, Color color, float impactForce)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = label;
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * (radius * 2f);

            SphereCollider col = go.GetComponent<SphereCollider>();
            col.isTrigger = true;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = CreateEmissiveMaterial(color, 3.5f);
            }

            AttachTrailParticles(go, color);

            MagicProjectile proj = go.AddComponent<MagicProjectile>();
            proj.Initialize(dir.normalized, speed, impactForce, color, particleMat);
        }

        private void AttachTrailParticles(GameObject host, Color color)
        {
            ParticleSystem ps = host.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.35f;
            main.startSpeed = 0.5f;
            main.startSize = 0.22f;
            main.startColor = color * 2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 45f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;

            var psr = host.GetComponent<ParticleSystemRenderer>();
            if (psr != null && particleMat != null)
            {
                psr.sharedMaterial = particleMat;
            }
        }

        public static void SpawnBurstParticles(Vector3 pos, Color color, int count, float speed, float lifetime)
        {
            GameObject vfx = new GameObject("MagicBurstVFX");
            vfx.transform.position = pos;

            ParticleSystem ps = vfx.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.5f;
            main.loop = false;
            main.startLifetime = lifetime;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.startColor = color * 2.5f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.3f;

            var psr = vfx.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (psr != null && shader != null)
            {
                Material m = new Material(shader);
                m.SetColor("_BaseColor", Color.white);
                psr.sharedMaterial = m;
            }

            ps.Play();
            Object.Destroy(vfx, lifetime + 0.5f);
        }

        private static Material CreateEmissiveMaterial(Color color, float intensity)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(urpLit);
            mat.color = color;
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * intensity);
            }
            return mat;
        }
    }
}
