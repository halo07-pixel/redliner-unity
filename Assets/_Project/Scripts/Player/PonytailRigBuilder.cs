using UnityEngine;

namespace Redliner.Player
{
    /// <summary>
    /// Builds a procedural Ponytail bone chain on the character's Head bone
    /// and drives it with DynamicHairBone's HairChain Verlet/PBD physics.
    /// </summary>
    public class PonytailRigBuilder : MonoBehaviour
    {
        [Header("Ponytail Geometry")]
        [SerializeField] private int segmentCount = 6;
        [SerializeField] private float segmentLength = 0.11f;
        [SerializeField] private float baseRadius = 0.045f;
        [SerializeField] private Vector3 headAnchorLocalOffset = new Vector3(0f, 0.08f, -0.11f);
        [SerializeField] private Color hairColor = new Color(0.15f, 0.72f, 1f, 1f);

        private HairChain hairChain;

        private void Start()
        {
            BuildPonytail();
        }

        private void LateUpdate()
        {
            if (hairChain != null && Time.deltaTime > 0f)
            {
                hairChain.SimulateStep(Time.deltaTime);
            }
        }

        private void BuildPonytail()
        {
            Animator anim = GetComponentInChildren<Animator>();
            Transform headBone = anim != null && anim.isHuman
                ? anim.GetBoneTransform(HumanBodyBones.Head)
                : transform;

            if (headBone == null) headBone = transform;

            GameObject rootObj = new GameObject("Ponytail_Root");
            rootObj.transform.SetParent(headBone, false);
            rootObj.transform.localPosition = headAnchorLocalOffset;
            rootObj.transform.localRotation = Quaternion.Euler(25f, 0f, 0f);

            Material hairMat = CreateHairMaterial();
            Transform currentParent = rootObj.transform;

            for (int i = 0; i < segmentCount; i++)
            {
                GameObject bone = new GameObject($"Ponytail_Bone_{i:00}");
                bone.transform.SetParent(currentParent, false);
                bone.transform.localPosition = i == 0 ? Vector3.zero : new Vector3(0f, -segmentLength, 0f);

                float t = (float)i / Mathf.Max(1, segmentCount - 1);
                float radius = Mathf.Lerp(baseRadius, baseRadius * 0.3f, t);

                GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                visual.name = $"HairSegment_{i:00}";
                Destroy(visual.GetComponent<Collider>());
                visual.transform.SetParent(bone.transform, false);
                visual.transform.localPosition = new Vector3(0f, -segmentLength * 0.5f, 0f);
                visual.transform.localScale = new Vector3(radius * 2f, segmentLength * 0.65f, radius * 2f);

                var renderer = visual.GetComponent<MeshRenderer>();
                if (renderer != null && hairMat != null)
                {
                    renderer.sharedMaterial = hairMat;
                }

                currentParent = bone.transform;
            }

            hairChain = rootObj.AddComponent<HairChain>();
            hairChain.gravity = new Vector3(0f, -6.5f, 0f);
            hairChain.Initialize(rootObj.transform);
        }

        private Material CreateHairMaterial()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");
            if (urpLit == null) return null;

            Material mat = new Material(urpLit);
            mat.color = hairColor;
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", hairColor * 0.6f);
            }
            return mat;
        }
    }
}
