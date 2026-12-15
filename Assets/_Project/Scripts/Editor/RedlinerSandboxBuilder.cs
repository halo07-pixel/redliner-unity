using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Redliner.Editor
{
    /// <summary>
    /// Automates Humanoid rig setup for X Bot & 39 Capoeira animations,
    /// builds CapoeiraController.controller, and generates Sandbox_Arena.unity.
    /// </summary>
    public static class RedlinerSandboxBuilder
    {
        private const string CapoeiraDir = "Assets/_Project/Animations/Capoeira";
        private const string ControllerPath = "Assets/_Project/Animations/CapoeiraController.controller";
        private const string ScenePath = "Assets/_Project/Scenes/Sandbox_Arena.unity";
        private const string MaterialsDir = "Assets/_Project/Materials";

        [MenuItem("Redliner/Build Sandbox Scene")]
        public static void BuildAll()
        {
            EnsureDirectories();
            Avatar xBotAvatar = ConfigureXBotModel();
            Dictionary<string, AnimationClip> clips = ConfigureCapoeiraAnimations(xBotAvatar);
            AnimatorController controller = BuildAnimatorController(clips);
            ConfigureURPVisualQuality();
            Material floorMat = CreateGridFloorMaterial();
            Material targetMat = CreateTargetMaterial();
            BuildSandboxScene(controller, floorMat, targetMat);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RedlinerSandboxBuilder] BuildAll completed successfully.");
        }

        private static void EnsureDirectories()
        {
            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory("Assets/_Project/Scenes");
        }

        private static Avatar ConfigureXBotModel()
        {
            string xBotPath = $"{CapoeiraDir}/X Bot.fbx";
            ModelImporter importer = AssetImporter.GetAtPath(xBotPath) as ModelImporter;
            if (importer != null)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.SaveAndReimport();
            }

            foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(xBotPath))
            {
                if (obj is Avatar av) return av;
            }
            return null;
        }

        private static Dictionary<string, AnimationClip> ConfigureCapoeiraAnimations(Avatar xBotAvatar)
        {
            var clips = new Dictionary<string, AnimationClip>();
            string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { CapoeiraDir });

            foreach (string guid in fbxGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string fileName = Path.GetFileNameWithoutExtension(path);
                if (fileName == "X Bot") continue;

                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    importer.sourceAvatar = xBotAvatar;

                    bool shouldLoop = fileName.StartsWith("capoeira") || fileName.StartsWith("ginga");
                    ModelImporterClipAnimation[] clipAnims = importer.defaultClipAnimations;
                    for (int i = 0; i < clipAnims.Length; i++)
                    {
                        clipAnims[i].loopTime = shouldLoop;
                        if (shouldLoop)
                        {
                            clipAnims[i].lockRootPositionXZ = true;
                            clipAnims[i].lockRootRotation = true;
                            clipAnims[i].keepOriginalPositionY = true;
                            clipAnims[i].keepOriginalPositionXZ = false;
                            clipAnims[i].keepOriginalOrientation = true;
                        }
                    }
                    importer.clipAnimations = clipAnims;
                    importer.SaveAndReimport();
                }

                foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    {
                        clips[fileName] = clip;
                        break;
                    }
                }
            }

            return clips;
        }

        private static AnimatorController BuildAnimatorController(Dictionary<string, AnimationClip> clips)
        {
            if (File.Exists(ControllerPath)) AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("AttackTrigger", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("AttackIndex", AnimatorControllerParameterType.Int);
            controller.AddParameter("DodgeTrigger", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("DodgeIndex", AnimatorControllerParameterType.Int);
            controller.AddParameter("SpellTrigger", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("StanceIndex", AnimatorControllerParameterType.Int);

            AnimatorStateMachine rootSm = controller.layers[0].stateMachine;

            // 3 Basic Idle Stances
            string[] stanceClips = { "capoeira", "capoeira (2)", "capoeira (3)" };
            AnimatorState[] idleStates = new AnimatorState[3];
            for (int i = 0; i < 3; i++)
            {
                idleStates[i] = rootSm.AddState($"Idle_Stance_{i}");
                if (clips.TryGetValue(stanceClips[i], out AnimationClip sClip))
                {
                    idleStates[i].motion = sClip;
                }
            }
            rootSm.defaultState = idleStates[0];

            // 2D Freeform Directional Locomotion Blend Tree
            AnimatorState locomotionState = controller.CreateBlendTreeInController("Locomotion", out BlendTree blendTree, 0);
            blendTree.blendType = BlendTreeType.FreeformDirectional2D;
            blendTree.blendParameter = "MoveX";
            blendTree.blendParameterY = "MoveZ";
            AddClipToTree2D(blendTree, clips, "capoeira", 0f, 0f);
            AddClipToTree2D(blendTree, clips, "ginga forward", 0f, 1f);
            AddClipToTree2D(blendTree, clips, "ginga variation 1", 0f, 1.5f);
            AddClipToTree2D(blendTree, clips, "ginga backward", 0f, -1f);
            AddClipToTree2D(blendTree, clips, "ginga sideways 1", -1f, 0f);
            AddClipToTree2D(blendTree, clips, "ginga sideways 2", 1f, 0f);

            for (int i = 0; i < 3; i++)
            {
                // Idle -> Locomotion when moving
                var toMove = idleStates[i].AddTransition(locomotionState);
                toMove.AddCondition(AnimatorConditionMode.Greater, 0.05f, "MoveSpeed");
                toMove.duration = 0.12f;

                // Locomotion -> Idle Stance i when stopped
                var toIdle = locomotionState.AddTransition(idleStates[i]);
                toIdle.AddCondition(AnimatorConditionMode.Less, 0.05f, "MoveSpeed");
                toIdle.AddCondition(AnimatorConditionMode.Equals, i, "StanceIndex");
                toIdle.duration = 0.15f;

                // Switch between Idle stances via C key
                for (int j = 0; j < 3; j++)
                {
                    if (i == j) continue;
                    var switchStance = idleStates[i].AddTransition(idleStates[j]);
                    switchStance.AddCondition(AnimatorConditionMode.Equals, j, "StanceIndex");
                    switchStance.duration = 0.2f;
                }
            }

            AnimatorState returnAnchor = idleStates[0];

            string[] attackClips =
            {
                "bencao", "pontera", "martelo 2", "martelo 3",
                "armada", "chapa 2", "chapa-giratoria", "meia lua de compasso",
                "meia lua de frente", "queshada 1", "rasteira 1", "martelo do chau"
            };

            for (int i = 0; i < attackClips.Length; i++)
            {
                AddActionState(rootSm, returnAnchor, clips, attackClips[i], $"Attack_{i}", "AttackTrigger", "AttackIndex", i);
            }

            string[] dodgeClips =
            {
                "esquiva 1", "esquiva 2", "esquiva 3", "esquiva 4",
                "esquiva 5", "au", "au to role", "macaco side", "troca 1"
            };

            for (int i = 0; i < dodgeClips.Length; i++)
            {
                AddActionState(rootSm, returnAnchor, clips, dodgeClips[i], $"Dodge_{i}", "DodgeTrigger", "DodgeIndex", i);
            }

            // Spell state
            AnimatorState spellState = rootSm.AddState("SpellCast");
            if (clips.TryGetValue("chapaeu de couro", out AnimationClip spellClip))
            {
                spellState.motion = spellClip;
            }
            var spellIn = rootSm.AddAnyStateTransition(spellState);
            spellIn.AddCondition(AnimatorConditionMode.If, 0, "SpellTrigger");
            spellIn.duration = 0.08f;
            var spellOut = spellState.AddTransition(returnAnchor);
            spellOut.hasExitTime = true;
            spellOut.exitTime = 0.85f;
            spellOut.duration = 0.12f;

            return controller;
        }

        private static void AddClipToTree2D(BlendTree tree, Dictionary<string, AnimationClip> clips, string name, float posX, float posY)
        {
            if (clips.TryGetValue(name, out AnimationClip clip))
            {
                tree.AddChild(clip, new Vector2(posX, posY));
            }
        }

        private static void ConfigureURPVisualQuality()
        {
            QualitySettings.SetQualityLevel(1, true);
            UniversalRenderPipelineAsset rpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (rpAsset != null)
            {
                rpAsset.msaaSampleCount = 4;
                rpAsset.renderScale = 1.15f;
                rpAsset.supportsHDR = true;
                rpAsset.shadowDistance = 80f;
                EditorUtility.SetDirty(rpAsset);
            }
        }

        private static void AddActionState(
            AnimatorStateMachine sm,
            AnimatorState returnState,
            Dictionary<string, AnimationClip> clips,
            string clipName,
            string stateName,
            string triggerParam,
            string indexParam,
            int indexValue)
        {
            AnimatorState state = sm.AddState(stateName);
            if (clips.TryGetValue(clipName, out AnimationClip clip))
            {
                state.motion = clip;
            }

            AnimatorStateTransition enter = sm.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0, triggerParam);
            enter.AddCondition(AnimatorConditionMode.Equals, indexValue, indexParam);
            enter.duration = 0.08f;
            enter.canTransitionToSelf = true;

            AnimatorStateTransition exit = state.AddTransition(returnState);
            exit.hasExitTime = true;
            exit.exitTime = 0.85f;
            exit.duration = 0.12f;
        }

        private static Material CreateGridFloorMaterial()
        {
            string texPath = $"{MaterialsDir}/GridFloor.png";
            const int size = 1024;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color baseCol = new Color(0.16f, 0.18f, 0.22f, 1f);
            Color lineCol = new Color(0.28f, 0.34f, 0.42f, 1f);
            Color majorCol = new Color(0.22f, 0.65f, 0.95f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isMajor = x < 8 || y < 8;
                    bool isMinor = (x % 256) < 4 || (y % 256) < 4;
                    tex.SetPixel(x, y, isMajor ? majorCol : (isMinor ? lineCol : baseCol));
                }
            }
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(texPath);
            TextureImporter texImporter = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (texImporter != null)
            {
                texImporter.anisoLevel = 16;
                texImporter.filterMode = FilterMode.Trilinear;
                texImporter.SaveAndReimport();
            }
            Texture2D importedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(urpLit);
            mat.mainTexture = importedTex;
            mat.mainTextureScale = new Vector2(100f, 100f);
            mat.SetFloat("_Smoothness", 0.25f);
            AssetDatabase.CreateAsset(mat, $"{MaterialsDir}/GridFloor.mat");
            return mat;
        }

        private static Material CreateTargetMaterial()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(urpLit);
            mat.color = new Color(0.9f, 0.42f, 0.18f, 1f);
            mat.SetFloat("_Smoothness", 0.4f);
            AssetDatabase.CreateAsset(mat, $"{MaterialsDir}/TargetBlock.mat");
            return mat;
        }

        private static void BuildSandboxScene(AnimatorController controller, Material floorMat, Material targetMat)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting
            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            // URP Global Volume (Bloom + ACES Tonemapping)
            GameObject volGo = new GameObject("Global Volume");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.intensity.value = 1.4f;
            bloom.threshold.value = 0.9f;
            Tonemapping tone = profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.ACES;
            AssetDatabase.CreateAsset(profile, $"{MaterialsDir}/SandboxVolumeProfile.asset");
            vol.sharedProfile = profile;

            // Giant Ground Plane (200m x 200m)
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "GiantArenaPlane";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            // Physics Targets
            GameObject targetsRoot = new GameObject("PhysicsTargets");
            SpawnTargetCluster(targetsRoot.transform, new Vector3(0f, 0f, 9f), targetMat);
            SpawnTargetCluster(targetsRoot.transform, new Vector3(-9f, 0f, 7f), targetMat);
            SpawnTargetCluster(targetsRoot.transform, new Vector3(9f, 0f, 7f), targetMat);

            // Player X Bot
            GameObject xBotAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"{CapoeiraDir}/X Bot.fbx");
            GameObject player = xBotAsset != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(xBotAsset)
                : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player_XBot";
            player.transform.position = Vector3.zero;

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.height = 1.8f;
            cc.radius = 0.35f;

            Animator anim = player.GetComponentInChildren<Animator>();
            if (anim == null) anim = player.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;

            player.AddComponent<Combat.MagicSpellCaster>();
            player.AddComponent<Player.PonytailRigBuilder>();
            player.AddComponent<Player.CapoeiraPlayerController>();

            // Camera
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            var orbitCam = camGo.AddComponent<Player.ThirdPersonOrbitCamera>();
            orbitCam.SetTarget(player.transform);

            // HUD
            GameObject hudGo = new GameObject("SandboxHUD");
            hudGo.AddComponent<UI.SandboxHUD>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static void SpawnTargetCluster(Transform parent, Vector3 origin, Material mat)
        {
            for (int y = 0; y < 3; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    block.name = $"TargetBlock_{y}_{x}";
                    block.transform.SetParent(parent, false);
                    block.transform.position = origin + new Vector3(x * 1.15f, 0.5f + y * 1.05f, 0f);
                    block.GetComponent<MeshRenderer>().sharedMaterial = mat;
                    Rigidbody rb = block.AddComponent<Rigidbody>();
                    rb.mass = 1.5f;
                }
            }
        }
    }
}
