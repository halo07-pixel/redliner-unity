using System.Collections.Generic;
using System.IO;
using System.Linq;
using Redliner.Core;
using Redliner.Runtime;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class BuildStage1Assets
{
    private const string HumanoidFbxPath = "Assets/_Project/Art/Characters/player_humanoid.fbx";
    private const string LegacyClipsFbxPath = "Assets/_Project/Art/Characters/player.fbx";
    private const string AnimatorPath = "Assets/_Project/Animations/Player_Humanoid.controller";
    private const string ConfigPath = "Assets/_Project/Data/Config/PlayerLocomotionConfig.asset";
    private const string InputPath = "Assets/_Project/Data/Input/RedlinerInput.inputactions";
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player_Humanoid.prefab";
    private const string ScenePath = "Assets/_Project/Scenes/Arena_Greybox.unity";
    private const string GridTexPath = "Assets/_Project/Art/Textures/GridPrototype.png";
    private const string GridMatPath = "Assets/_Project/Art/Materials/GridPrototypeMat.mat";
    private const string PillarMatPath = "Assets/_Project/Art/Materials/GreyboxPillarMat.mat";
    private const string AccentMatPath = "Assets/_Project/Art/Materials/GreyboxAccentMat.mat";
    private const string VolumeProfilePath = "Assets/_Project/Data/TwilightRuinsVolumeProfile.asset";

    public static string BuildAll()
    {
        EnsureFolders();
        var controller = BuildAnimatorController();
        var config = EnsureConfig();
        var playerPrefab = BuildPlayerPrefab(controller, config);
        BuildMaterials();
        BuildArenaGreyboxScene(playerPrefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "Stage 1 assets built: Player_Humanoid.controller, Player_Humanoid.prefab, GridPrototypeMat, Arena_Greybox.unity";
    }

    private static void EnsureFolders()
    {
        string[] dirs =
        {
            "Assets/_Project/Animations",
            "Assets/_Project/Art/Textures",
            "Assets/_Project/Art/Materials",
            "Assets/_Project/Data/Config",
            "Assets/_Project/Prefabs",
            "Assets/_Project/Scenes"
        };
        foreach (var d in dirs)
        {
            if (!AssetDatabase.IsValidFolder(d))
            {
                var parent = Path.GetDirectoryName(d)?.Replace('\\', '/');
                var leaf = Path.GetFileName(d);
                if (!string.IsNullOrEmpty(parent))
                    AssetDatabase.CreateFolder(parent, leaf);
            }
        }
    }

    private static PlayerLocomotionConfigSO EnsureConfig()
    {
        var cfg = AssetDatabase.LoadAssetAtPath<PlayerLocomotionConfigSO>(ConfigPath);
        if (cfg == null)
        {
            cfg = ScriptableObject.CreateInstance<PlayerLocomotionConfigSO>();
            AssetDatabase.CreateAsset(cfg, ConfigPath);
        }
        cfg.Locomotion = LocomotionSettings.CreateDefault();
        cfg.WorldMask = 1 << LayerMask.NameToLayer("World");
        EditorUtility.SetDirty(cfg);
        return cfg;
    }

    private static AnimatorController BuildAnimatorController()
    {
        if (File.Exists(AnimatorPath))
            AssetDatabase.DeleteAsset(AnimatorPath);

        var controller = AnimatorController.CreateAnimatorControllerAtPath(AnimatorPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
        controller.AddParameter("VerticalVelocity", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsFlying", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsBoosting", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Land", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Roll", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("AirDash", AnimatorControllerParameterType.Trigger);

        var clips = LoadClipsMap();
        var rootSm = controller.layers[0].stateMachine;

        var idleClip = FindClip(clips, "idle");
        var walkClip = FindClip(clips, "walk") ?? idleClip;
        var runClip = FindClip(clips, "run") ?? walkClip;
        var jumpClip = FindClip(clips, "jump_start", "jump") ?? idleClip;
        var fallClip = FindClip(clips, "fall", "jump_loop") ?? jumpClip;
        var rollClip = FindClip(clips, "roll") ?? runClip;
        var hoverClip = FindClip(clips, "spell_hover", "fall", "idle") ?? fallClip;
        var boostClip = FindClip(clips, "fly_boost", "fall", "run") ?? hoverClip;
        var getUpBack = FindClip(clips, "get_up_back", "get_up") ?? idleClip;
        var getUpFront = FindClip(clips, "get_up_front", "get_up") ?? idleClip;

        // Locomotion blend tree
        var locoState = rootSm.AddState("Locomotion");
        var blendTree = new BlendTree { name = "GroundBlend", blendParameter = "Speed", useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(blendTree, controller);
        blendTree.AddChild(idleClip, 0f);
        blendTree.AddChild(walkClip, 0.45f);
        blendTree.AddChild(runClip, 1.0f);
        locoState.motion = blendTree;
        rootSm.defaultState = locoState;

        var jumpState = rootSm.AddState("Jump");
        jumpState.motion = jumpClip;

        var fallState = rootSm.AddState("Fall");
        fallState.motion = fallClip;

        var flyHoverState = rootSm.AddState("FlightHover");
        flyHoverState.motion = hoverClip;

        var flyBoostState = rootSm.AddState("FlightBoost");
        flyBoostState.motion = boostClip;

        var airDashState = rootSm.AddState("AirDash");
        airDashState.motion = rollClip;

        var rollState = rootSm.AddState("Roll");
        rollState.motion = rollClip;

        var getUpBackState = rootSm.AddState("GetUpBack");
        getUpBackState.motion = getUpBack;

        var getUpFrontState = rootSm.AddState("GetUpFront");
        getUpFrontState.motion = getUpFront;

        // Transitions
        var tJump = locoState.AddTransition(jumpState);
        tJump.AddCondition(AnimatorConditionMode.If, 0, "Jump");
        tJump.hasExitTime = false;
        tJump.duration = 0.08f;

        var tLocoToFall = locoState.AddTransition(fallState);
        tLocoToFall.AddCondition(AnimatorConditionMode.IfNot, 0, "IsGrounded");
        tLocoToFall.AddCondition(AnimatorConditionMode.IfNot, 0, "IsFlying");
        tLocoToFall.hasExitTime = false;
        tLocoToFall.duration = 0.12f;

        var tJumpToFall = jumpState.AddTransition(fallState);
        tJumpToFall.AddCondition(AnimatorConditionMode.Less, 0f, "VerticalVelocity");
        tJumpToFall.hasExitTime = false;
        tJumpToFall.duration = 0.12f;

        var tFallToLoco = fallState.AddTransition(locoState);
        tFallToLoco.AddCondition(AnimatorConditionMode.If, 0, "IsGrounded");
        tFallToLoco.hasExitTime = false;
        tFallToLoco.duration = 0.10f;

        var tRoll = locoState.AddTransition(rollState);
        tRoll.AddCondition(AnimatorConditionMode.If, 0, "Roll");
        tRoll.hasExitTime = false;
        tRoll.duration = 0.06f;

        var tRollExit = rollState.AddTransition(locoState);
        tRollExit.hasExitTime = true;
        tRollExit.exitTime = 0.85f;
        tRollExit.duration = 0.10f;

        // Flight transitions from AnyState
        var tAnyFly = rootSm.AddAnyStateTransition(flyHoverState);
        tAnyFly.AddCondition(AnimatorConditionMode.If, 0, "IsFlying");
        tAnyFly.AddCondition(AnimatorConditionMode.IfNot, 0, "IsBoosting");
        tAnyFly.canTransitionToSelf = false;
        tAnyFly.hasExitTime = false;
        tAnyFly.duration = 0.12f;

        var tAnyBoost = rootSm.AddAnyStateTransition(flyBoostState);
        tAnyBoost.AddCondition(AnimatorConditionMode.If, 0, "IsFlying");
        tAnyBoost.AddCondition(AnimatorConditionMode.If, 0, "IsBoosting");
        tAnyBoost.canTransitionToSelf = false;
        tAnyBoost.hasExitTime = false;
        tAnyBoost.duration = 0.10f;

        var tAnyDash = rootSm.AddAnyStateTransition(airDashState);
        tAnyDash.AddCondition(AnimatorConditionMode.If, 0, "AirDash");
        tAnyDash.hasExitTime = false;
        tAnyDash.duration = 0.05f;

        var tDashToFly = airDashState.AddTransition(flyHoverState);
        tDashToFly.AddCondition(AnimatorConditionMode.If, 0, "IsFlying");
        tDashToFly.hasExitTime = true;
        tDashToFly.exitTime = 0.8f;
        tDashToFly.duration = 0.1f;

        var tDashToFall = airDashState.AddTransition(fallState);
        tDashToFall.AddCondition(AnimatorConditionMode.IfNot, 0, "IsFlying");
        tDashToFall.hasExitTime = true;
        tDashToFall.exitTime = 0.8f;
        tDashToFall.duration = 0.1f;

        var tFlyToLoco = flyHoverState.AddTransition(locoState);
        tFlyToLoco.AddCondition(AnimatorConditionMode.IfNot, 0, "IsFlying");
        tFlyToLoco.AddCondition(AnimatorConditionMode.If, 0, "IsGrounded");
        tFlyToLoco.hasExitTime = false;
        tFlyToLoco.duration = 0.12f;

        var tFlyToFall = flyHoverState.AddTransition(fallState);
        tFlyToFall.AddCondition(AnimatorConditionMode.IfNot, 0, "IsFlying");
        tFlyToFall.AddCondition(AnimatorConditionMode.IfNot, 0, "IsGrounded");
        tFlyToFall.hasExitTime = false;
        tFlyToFall.duration = 0.12f;

        var tGetUpBackExit = getUpBackState.AddTransition(locoState);
        tGetUpBackExit.hasExitTime = true;
        tGetUpBackExit.exitTime = 0.9f;
        tGetUpBackExit.duration = 0.15f;

        var tGetUpFrontExit = getUpFrontState.AddTransition(locoState);
        tGetUpFrontExit.hasExitTime = true;
        tGetUpFrontExit.exitTime = 0.9f;
        tGetUpFrontExit.duration = 0.15f;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static Dictionary<string, AnimationClip> LoadClipsMap()
    {
        var map = new Dictionary<string, AnimationClip>(System.StringComparer.OrdinalIgnoreCase);
        var legacyImp = AssetImporter.GetAtPath(LegacyClipsFbxPath) as ModelImporter;
        if (legacyImp != null && legacyImp.animationType != ModelImporterAnimationType.Human)
        {
            legacyImp.animationType = ModelImporterAnimationType.Human;
            legacyImp.SaveAndReimport();
        }

        foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(LegacyClipsFbxPath))
        {
            if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
            {
                map[clip.name] = clip;
            }
        }
        return map;
    }

    private static AnimationClip FindClip(Dictionary<string, AnimationClip> map, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (map.TryGetValue(k, out var exact)) return exact;
            var partial = map.FirstOrDefault(kv => kv.Key.ToLowerInvariant().Contains(k.ToLowerInvariant())).Value;
            if (partial != null) return partial;
        }
        return null;
    }

    private static GameObject BuildPlayerPrefab(AnimatorController controller, PlayerLocomotionConfigSO config)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(HumanoidFbxPath);
        var avatar = AssetDatabase.LoadAllAssetsAtPath(HumanoidFbxPath).OfType<Avatar>().FirstOrDefault();
        var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);

        int playerLayer = LayerMask.NameToLayer("PlayerBody");
        int ragdollLayer = LayerMask.NameToLayer("RagdollBones");

        var root = new GameObject("Player_Humanoid");
        if (playerLayer >= 0) root.layer = playerLayer;

        var cc = root.AddComponent<CharacterController>();
        cc.radius = config.ColliderRadius;
        cc.height = config.Locomotion.StandingHeight;
        cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
        cc.stepOffset = config.StepOffset;
        cc.slopeLimit = config.SlopeLimit;

        var pc = root.AddComponent<PlayerController>();
        var animBridge = root.AddComponent<PlayerAnimatorBridge>();
        var footIk = root.AddComponent<FootIKSolver>();
        var ragdoll = root.AddComponent<RagdollController>();
        var feel = root.AddComponent<PlayerFeelController>();
        var impulse = root.AddComponent<CinemachineImpulseSource>();

        var visual = Object.Instantiate(fbx, root.transform);
        visual.name = "VisualRoot";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;

        var anim = visual.GetComponent<Animator>() ?? visual.AddComponent<Animator>();
        anim.avatar = avatar;
        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;
        animBridge.SetAnimator(anim);

        // CameraFollowTarget
        var camFollow = new GameObject("CameraFollowTarget").transform;
        camFollow.SetParent(root.transform, false);
        camFollow.localPosition = new Vector3(0f, 1.35f, 0f);

        // Ragdoll 11 ConfigurableJoints + Hips root Rigidbody
        var boneEntries = BuildRagdollHierarchy(visual.transform, ragdollLayer, out Transform hipsTf);
        ragdoll.InjectReferences(config, cc, anim, null, animBridge, hipsTf, boneEntries);

        // Particles & Trails
        var dustPs = CreateBurstParticles("DustPuffParticles", root.transform, new Color(0.85f, 0.85f, 0.9f, 0.65f), 0.28f, 0.45f);
        var rollPs = CreateBurstParticles("RollAccentParticles", root.transform, new Color(0.35f, 0.85f, 1f, 0.85f), 0.20f, 0.35f);
        var skimPs = CreateBurstParticles("GroundSkimWakeParticles", root.transform, new Color(0.55f, 0.92f, 1f, 0.75f), 0.45f, 0.55f);
        var speedPs = CreateSpeedLinesParticles("SpeedLinesParticles", camFollow);

        var handL = FindDeep(visual.transform, "Socket_HandLeft");
        var handR = FindDeep(visual.transform, "Socket_HandRight");
        var trails = new List<TrailRenderer>();
        if (handL != null) trails.Add(CreateWingTrail("LeftWingTrail", handL));
        if (handR != null) trails.Add(CreateWingTrail("RightWingTrail", handR));

        feel.InjectReferences(visual.transform, dustPs, rollPs, speedPs, skimPs, trails.ToArray());

        // Wire PlayerController serialized fields via SerializedObject
        var so = new SerializedObject(pc);
        so.FindProperty("config").objectReferenceValue = config;
        so.FindProperty("inputActions").objectReferenceValue = inputAsset;
        so.FindProperty("visualRoot").objectReferenceValue = visual.transform;
        so.FindProperty("cameraFollowTarget").objectReferenceValue = camFollow;
        so.FindProperty("animatorBridge").objectReferenceValue = animBridge;
        so.FindProperty("footIkSolver").objectReferenceValue = footIk;
        so.FindProperty("ragdollController").objectReferenceValue = ragdoll;
        so.FindProperty("feelController").objectReferenceValue = feel;
        so.FindProperty("impulseSource").objectReferenceValue = impulse;
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static List<RagdollController.BoneEntry> BuildRagdollHierarchy(
        Transform visualRoot,
        int ragdollLayer,
        out Transform hipsTf)
    {
        var specs = new (string name, string parent, float mass, float radius, float height)[]
        {
            ("Hips", null, 18f, 0.14f, 0.24f),
            ("Spine", "Hips", 10f, 0.13f, 0.22f),
            ("Chest", "Spine", 12f, 0.15f, 0.24f),
            ("Head", "Chest", 5f, 0.12f, 0.22f),
            ("LeftUpperArm", "Chest", 3.5f, 0.06f, 0.24f),
            ("LeftLowerArm", "LeftUpperArm", 2.5f, 0.05f, 0.22f),
            ("RightUpperArm", "Chest", 3.5f, 0.06f, 0.24f),
            ("RightLowerArm", "RightUpperArm", 2.5f, 0.05f, 0.22f),
            ("LeftUpperLeg", "Hips", 6f, 0.08f, 0.36f),
            ("LeftLowerLeg", "LeftUpperLeg", 4.5f, 0.07f, 0.36f),
            ("RightUpperLeg", "Hips", 6f, 0.08f, 0.36f),
            ("RightLowerLeg", "RightUpperLeg", 4.5f, 0.07f, 0.36f)
        };

        var bodies = new Dictionary<string, Rigidbody>();
        var entries = new List<RagdollController.BoneEntry>();
        hipsTf = null;

        foreach (var s in specs)
        {
            var tf = FindDeep(visualRoot, s.name);
            if (tf == null) continue;
            if (s.name == "Hips") hipsTf = tf;
            if (ragdollLayer >= 0) tf.gameObject.layer = ragdollLayer;

            var rb = tf.gameObject.AddComponent<Rigidbody>();
            rb.mass = s.mass;
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var col = tf.gameObject.AddComponent<CapsuleCollider>();
            col.radius = s.radius;
            col.height = s.height;
            col.direction = 1;
            col.enabled = false;

            ConfigurableJoint joint = null;
            if (!string.IsNullOrEmpty(s.parent) && bodies.TryGetValue(s.parent, out var parentRb))
            {
                joint = tf.gameObject.AddComponent<ConfigurableJoint>();
                joint.connectedBody = parentRb;
                joint.xMotion = ConfigurableJointMotion.Locked;
                joint.yMotion = ConfigurableJointMotion.Locked;
                joint.zMotion = ConfigurableJointMotion.Locked;
                joint.angularXMotion = ConfigurableJointMotion.Limited;
                joint.angularYMotion = ConfigurableJointMotion.Limited;
                joint.angularZMotion = ConfigurableJointMotion.Limited;
                joint.lowAngularXLimit = new SoftJointLimit { limit = -45f };
                joint.highAngularXLimit = new SoftJointLimit { limit = 45f };
                joint.angularYLimit = new SoftJointLimit { limit = 30f };
                joint.angularZLimit = new SoftJointLimit { limit = 30f };
                joint.enableCollision = false;
            }

            bodies[s.name] = rb;
            entries.Add(new RagdollController.BoneEntry
            {
                Bone = tf,
                Body = rb,
                Collider = col,
                Joint = joint
            });
        }
        return entries;
    }

    private static ParticleSystem CreateBurstParticles(string name, Transform parent, Color color, float size, float life)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.startLifetime = life;
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
        main.startSize = size;
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.enabled = false;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.35f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/RedlinerParticleMat.mat");
        return ps;
    }

    private static ParticleSystem CreateSpeedLinesParticles(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0f, 3.5f);
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = 0.25f;
        main.startSpeed = 28f;
        main.startSize = 0.06f;
        main.startColor = new Color(0.75f, 0.95f, 1f, 0.55f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var em = ps.emission;
        em.enabled = false;
        em.rateOverTime = 45f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 2.4f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 5f;
        r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/RedlinerParticleMat.mat");
        return ps;
    }

    private static TrailRenderer CreateWingTrail(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tr = go.AddComponent<TrailRenderer>();
        tr.time = 0.28f;
        tr.startWidth = 0.14f;
        tr.endWidth = 0.01f;
        tr.emitting = false;
        tr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/RedlinerParticleMat.mat");
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(0.3f, 0.85f, 1f), 0f), new GradientColorKey(new Color(0.2f, 0.45f, 1f), 1f) },
            new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = grad;
        return tr;
    }

    private static void BuildMaterials()
    {
        // Generate crisp 256x256 greybox grid texture
        var tex = new Texture2D(256, 256, TextureFormat.RGBA32, true);
        var bg = new Color32(48, 52, 62, 255);
        var minor = new Color32(68, 74, 88, 255);
        var major = new Color32(110, 125, 148, 255);
        var pixels = new Color32[256 * 256];
        for (int y = 0; y < 256; y++)
        {
            for (int x = 0; x < 256; x++)
            {
                bool isMajor = x < 4 || y < 4;
                bool isMinor = (x % 64) < 2 || (y % 64) < 2;
                pixels[y * 256 + x] = isMajor ? major : (isMinor ? minor : bg);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(GridTexPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(GridTexPath, ImportAssetOptions.ForceUpdate);
        var gridTex = AssetDatabase.LoadAssetAtPath<Texture2D>(GridTexPath);

        var urpLit = Shader.Find("Universal Render Pipeline/Lit");
        CreateOrUpdateMat(GridMatPath, urpLit, Color.white, gridTex, new Vector2(35f, 35f));
        CreateOrUpdateMat(PillarMatPath, urpLit, new Color(0.32f, 0.35f, 0.42f), gridTex, new Vector2(2f, 4f));
        CreateOrUpdateMat(AccentMatPath, urpLit, new Color(0.25f, 0.65f, 0.90f), null, Vector2.one);
    }

    private static void CreateOrUpdateMat(string path, Shader shader, Color color, Texture2D tex, Vector2 tiling)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        if (tex != null)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", tiling);
        }
        EditorUtility.SetDirty(mat);
    }

    private static void BuildArenaGreyboxScene(GameObject playerPrefab)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        int worldLayer = LayerMask.NameToLayer("World");
        int enemyLayer = LayerMask.NameToLayer("EnemyBody");

        var gridMat = AssetDatabase.LoadAssetAtPath<Material>(GridMatPath);
        var pillarMat = AssetDatabase.LoadAssetAtPath<Material>(PillarMatPath);
        var accentMat = AssetDatabase.LoadAssetAtPath<Material>(AccentMatPath);

        // Lighting
        var sunGo = new GameObject("Directional Light");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.4f;
        sun.color = new Color(1f, 0.95f, 0.88f);
        sun.shadows = LightShadows.Soft;
        sunGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

        // Global Volume for Impact Frame & Post-Processing
        var volGo = new GameObject("GlobalVolume");
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile != null)
        {
            if (!profile.TryGet<ColorAdjustments>(out var ca))
            {
                ca = profile.Add<ColorAdjustments>(true);
            }
            ca.active = true;
            ca.contrast.overrideState = true;
            ca.postExposure.overrideState = true;
            ca.saturation.overrideState = true;
            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;
        }

        // Ground (140x140)
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "GreyboxFloor";
        floor.layer = worldLayer;
        floor.transform.position = new Vector3(0f, -0.5f, 0f);
        floor.transform.localScale = new Vector3(140f, 1f, 140f);
        floor.GetComponent<Renderer>().sharedMaterial = gridMat;

        // Multi-height pillars for flight slalom & Deoccluder testing
        var pillarCoords = new (Vector3 pos, Vector3 scale)[]
        {
            (new Vector3(-14, 7, 6), new Vector3(3.2f, 14f, 3.2f)),
            (new Vector3(14, 7, 6), new Vector3(3.2f, 14f, 3.2f)),
            (new Vector3(-22, 10, 22), new Vector3(4f, 20f, 4f)),
            (new Vector3(22, 10, 22), new Vector3(4f, 20f, 4f)),
            (new Vector3(-12, 5, -6), new Vector3(2.8f, 10f, 2.8f)),
            (new Vector3(12, 5, -6), new Vector3(2.8f, 10f, 2.8f)),
            (new Vector3(0, 11, 34), new Vector3(6f, 22f, 3f)),
        };
        for (int i = 0; i < pillarCoords.Length; i++)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = $"GreyboxPillar_{i + 1}";
            p.layer = worldLayer;
            p.transform.position = pillarCoords[i].pos;
            p.transform.localScale = pillarCoords[i].scale;
            p.GetComponent<Renderer>().sharedMaterial = pillarMat;
        }

        // Step-up platforms & low-ceiling tunnel (test stepOffset + roll crouch)
        for (int s = 0; s < 5; s++)
        {
            var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
            step.name = $"StepPlatform_{s + 1}";
            step.layer = worldLayer;
            step.transform.position = new Vector3(-8f + s * 1.4f, 0.11f * (s + 1), -12f);
            step.transform.localScale = new Vector3(1.4f, 0.22f * (s + 1), 3f);
            step.GetComponent<Renderer>().sharedMaterial = pillarMat;
        }

        var tunnelRoof = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tunnelRoof.name = "LowCeilingTunnel";
        tunnelRoof.layer = worldLayer;
        tunnelRoof.transform.position = new Vector3(8f, 1.45f, -12f);
        tunnelRoof.transform.localScale = new Vector3(4f, 0.4f, 5f);
        tunnelRoof.GetComponent<Renderer>().sharedMaterial = pillarMat;

        // Training Dummy for Lock-On
        var dummy = new GameObject("TrainingDummy");
        dummy.layer = enemyLayer;
        dummy.transform.position = new Vector3(0f, 0f, 12f);
        var dummyCol = dummy.AddComponent<CapsuleCollider>();
        dummyCol.center = new Vector3(0f, 1.1f, 0f);
        dummyCol.radius = 0.55f;
        dummyCol.height = 2.2f;

        var dummyVis = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        dummyVis.name = "DummyMesh";
        dummyVis.transform.SetParent(dummy.transform, false);
        dummyVis.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        dummyVis.transform.localScale = new Vector3(0.95f, 1.1f, 0.95f);
        Object.DestroyImmediate(dummyVis.GetComponent<Collider>());
        dummyVis.GetComponent<Renderer>().sharedMaterial = accentMat;

        var lockPt = new GameObject("LockOnPoint").transform;
        lockPt.SetParent(dummy.transform, false);
        lockPt.localPosition = new Vector3(0f, 1.35f, 0f);
        var lockComp = dummy.AddComponent<LockOnTargetDummy>();
        lockComp.SetLockOnPoint(lockPt, "Training Dummy");

        // Player
        var playerGo = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
        playerGo.transform.position = new Vector3(0f, 0.05f, -14f);
        playerGo.transform.rotation = Quaternion.identity;

        var playerCtrl = playerGo.GetComponent<PlayerController>();
        var camFollow = playerGo.transform.Find("CameraFollowTarget");

        // Main Camera + CinemachineBrain
        var mainCamGo = new GameObject("Main Camera");
        mainCamGo.tag = "MainCamera";
        var cam = mainCamGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 400f;
        mainCamGo.AddComponent<AudioListener>();
        mainCamGo.AddComponent<UniversalAdditionalCameraData>();
        mainCamGo.AddComponent<CinemachineBrain>();
        mainCamGo.transform.position = new Vector3(0.55f, 2.2f, -18.5f);

        // Rig & Cinemachine 3 cameras
        var rigGo = new GameObject("CameraRig");
        var rigCtrl = rigGo.AddComponent<CameraRigController>();

        var targetGroupGo = new GameObject("LockOnTargetGroup");
        targetGroupGo.transform.SetParent(rigGo.transform, false);
        var targetGroup = targetGroupGo.AddComponent<CinemachineTargetGroup>();
        targetGroup.AddMember(camFollow, 1f, 1.1f);

        var freeCamGo = new GameObject("FreeOrbitCamera");
        freeCamGo.transform.SetParent(rigGo.transform, false);
        var freeCam = freeCamGo.AddComponent<CinemachineCamera>();
        freeCam.Target.TrackingTarget = camFollow;
        freeCam.Priority = 20;
        var orbital = freeCamGo.AddComponent<CinemachineOrbitalFollow>();
        orbital.Radius = 4.4f;
        orbital.TargetOffset = new Vector3(0.55f, 0.25f, 0f);
        freeCamGo.AddComponent<CinemachineRotationComposer>();
        var deocc = freeCamGo.AddComponent<CinemachineDeoccluder>();
        deocc.CollideAgainst = 1 << worldLayer;
        var freeNoise = freeCamGo.AddComponent<CinemachineBasicMultiChannelPerlin>();
        freeNoise.AmplitudeGain = 0f;
        var axisInput = freeCamGo.AddComponent<CinemachineInputAxisController>();
        axisInput.SynchronizeControllers();

        var lockCamGo = new GameObject("LockOnCamera");
        lockCamGo.transform.SetParent(rigGo.transform, false);
        var lockCam = lockCamGo.AddComponent<CinemachineCamera>();
        lockCam.Target.TrackingTarget = camFollow;
        lockCam.Target.LookAtTarget = targetGroup.Transform;
        lockCam.Priority = 5;
        var posComp = lockCamGo.AddComponent<CinemachinePositionComposer>();
        posComp.CameraDistance = 5.2f;
        posComp.TargetOffset = new Vector3(0.6f, 0.45f, 0f);
        lockCamGo.AddComponent<CinemachineRotationComposer>();
        var lockDeocc = lockCamGo.AddComponent<CinemachineDeoccluder>();
        lockDeocc.CollideAgainst = 1 << worldLayer;
        var lockNoise = lockCamGo.AddComponent<CinemachineBasicMultiChannelPerlin>();
        lockNoise.AmplitudeGain = 0f;

        var noiseGuids = AssetDatabase.FindAssets("t:NoiseSettings");
        NoiseSettings shakeProfile = null;
        foreach (var g in noiseGuids)
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            var ns = AssetDatabase.LoadAssetAtPath<NoiseSettings>(p);
            if (ns != null && (ns.name.Contains("6D") || shakeProfile == null))
            {
                shakeProfile = ns;
                if (ns.name.Contains("6D")) break;
            }
        }
        if (shakeProfile != null)
        {
            freeNoise.NoiseProfile = shakeProfile;
            lockNoise.NoiseProfile = shakeProfile;
        }

        var lookRef = AssetDatabase.LoadAllAssetsAtPath(InputPath).OfType<InputActionReference>()
            .FirstOrDefault(r => r.action != null && r.action.name == "Look");
        if (lookRef != null && axisInput.Controllers != null)
        {
            foreach (var c in axisInput.Controllers)
            {
                if (c.Input != null)
                    c.Input.InputAction = lookRef;
            }
        }

        var indicator = GameObject.CreatePrimitive(PrimitiveType.Quad);
        indicator.name = "LockOnIndicator";
        indicator.transform.SetParent(rigGo.transform, false);
        indicator.transform.localScale = Vector3.one * 0.65f;
        Object.DestroyImmediate(indicator.GetComponent<Collider>());
        var reticleMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/LockOnReticleMat.mat");
        if (reticleMat != null) indicator.GetComponent<Renderer>().sharedMaterial = reticleMat;
        indicator.SetActive(false);

        rigCtrl.InjectReferences(camFollow, freeCam, lockCam, targetGroup, playerCtrl, indicator.transform, vol, lockCursor: true);

        // Wire camera & lockOnProvider back to PlayerController
        var pso = new SerializedObject(playerCtrl);
        pso.FindProperty("cameraTransform").objectReferenceValue = mainCamGo.transform;
        pso.FindProperty("lockOnProviderBehaviour").objectReferenceValue = rigCtrl;
        pso.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ScenePath);

        var buildScenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
        EditorBuildSettings.scenes = buildScenes.ToArray();
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindDeep(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }
}
