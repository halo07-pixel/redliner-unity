using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

const string fbxPath = "Assets/_Project/Art/Characters/player_humanoid.fbx";
const string ctrlPath = "Assets/_Project/Animations/Player.controller";

AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);

var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
if (importer == null)
    return "ERROR: ModelImporter not found at " + fbxPath;

var looping = new HashSet<string> { "Idle", "Walk", "Run", "Fall", "CrouchIdle", "CrouchWalk", "FlyHover", "FlyBoost" };
var defaultClips = importer.defaultClipAnimations;
if (defaultClips != null && defaultClips.Length > 0)
{
    var edited = new ModelImporterClipAnimation[defaultClips.Length];
    for (int i = 0; i < defaultClips.Length; i++)
    {
        var c = defaultClips[i];
        c.loopTime = looping.Contains(c.name);
        c.lockRootRotation = true;
        c.lockRootHeightY = true;
        c.lockRootPositionXZ = true;
        c.keepOriginalOrientation = true;
        c.keepOriginalPositionY = true;
        c.keepOriginalPositionXZ = true;
        edited[i] = c;
    }
    importer.clipAnimations = edited;
    importer.SaveAndReimport();
}

var clips = new Dictionary<string, AnimationClip>();
foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
{
    if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
    {
        clips[clip.name] = clip;
    }
}

AnimationClip GetClip(string name, string fallback = "Idle")
{
    if (clips.TryGetValue(name, out var c)) return c;
    if (clips.TryGetValue(fallback, out var fb)) return fb;
    return clips.Values.FirstOrDefault();
}

var controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
controller.AddParameter("VerticalVelocity", AnimatorControllerParameterType.Float);
controller.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
controller.AddParameter("IsFlying", AnimatorControllerParameterType.Bool);
controller.AddParameter("IsBoosting", AnimatorControllerParameterType.Bool);
controller.AddParameter("Roll", AnimatorControllerParameterType.Trigger);
controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
controller.AddParameter("Land", AnimatorControllerParameterType.Trigger);
controller.AddParameter("AirDash", AnimatorControllerParameterType.Trigger);

var sm = controller.layers[0].stateMachine;

// Locomotion BlendTree
var locoState = controller.CreateBlendTreeInController("Locomotion", out var locoTree, 0);
locoTree.blendType = BlendTreeType.Simple1D;
locoTree.blendParameter = "Speed";
locoTree.AddChild(GetClip("Idle"), 0f);
locoTree.AddChild(GetClip("Walk"), 0.5f);
locoTree.AddChild(GetClip("Run"), 1f);
sm.defaultState = locoState;

// CrouchLocomotion BlendTree
var crouchState = controller.CreateBlendTreeInController("CrouchLocomotion", out var crouchTree, 0);
crouchTree.blendType = BlendTreeType.Simple1D;
crouchTree.blendParameter = "Speed";
crouchTree.AddChild(GetClip("CrouchIdle"), 0f);
crouchTree.AddChild(GetClip("CrouchWalk", "CrouchIdle"), 1f);

AnimatorState AddState(string stateName, string clipName)
{
    var s = sm.AddState(stateName);
    s.motion = GetClip(clipName);
    return s;
}

var jumpStart = AddState("JumpStart", "JumpStart");
var jumpAir = AddState("JumpAir", "JumpAir");
var fall = AddState("Fall", "Fall");
var jumpLand = AddState("JumpLand", "JumpLand");
var roll = AddState("Roll", "Roll");
var getUpFront = AddState("GetUpFront", "GetUpFront");
var getUpBack = AddState("GetUpBack", "GetUpBack");
var flyHover = AddState("FlyHover", "FlyHover");
var flyBoost = AddState("FlyBoost", "FlyBoost");
var airDash = AddState("AirDash", "AirDash");

void AddCond(AnimatorStateTransition t, AnimatorConditionMode mode, string param, float threshold = 0f)
{
    t.hasExitTime = false;
    t.duration = 0.08f;
    t.AddCondition(mode, threshold, param);
}

// Ground <-> Crouch
var t1 = locoState.AddTransition(crouchState);
AddCond(t1, AnimatorConditionMode.If, "IsCrouching");
var t2 = crouchState.AddTransition(locoState);
AddCond(t2, AnimatorConditionMode.IfNot, "IsCrouching");

// Ground -> Fall
var tFall1 = locoState.AddTransition(fall);
AddCond(tFall1, AnimatorConditionMode.IfNot, "IsGrounded");
AddCond(tFall1, AnimatorConditionMode.IfNot, "IsFlying");

// AnyState -> Jump, Roll, AirDash
var tJump = sm.AddAnyStateTransition(jumpStart);
AddCond(tJump, AnimatorConditionMode.If, "Jump");
tJump.canTransitionToSelf = false;

var tRoll = sm.AddAnyStateTransition(roll);
AddCond(tRoll, AnimatorConditionMode.If, "Roll");
tRoll.canTransitionToSelf = false;

var tDash = sm.AddAnyStateTransition(airDash);
AddCond(tDash, AnimatorConditionMode.If, "AirDash");
tDash.duration = 0.04f;
tDash.canTransitionToSelf = false;

// JumpStart -> JumpAir -> Fall -> JumpLand -> Locomotion
var tJumpAir = jumpStart.AddTransition(jumpAir);
tJumpAir.hasExitTime = true;
tJumpAir.exitTime = 0.7f;
tJumpAir.duration = 0.08f;

var tAirToFall = jumpAir.AddTransition(fall);
AddCond(tAirToFall, AnimatorConditionMode.Less, "VerticalVelocity", -0.5f);

var tLand1 = fall.AddTransition(jumpLand);
AddCond(tLand1, AnimatorConditionMode.If, "IsGrounded");
var tLand2 = jumpAir.AddTransition(jumpLand);
AddCond(tLand2, AnimatorConditionMode.If, "IsGrounded");

var tLandToLoco = jumpLand.AddTransition(locoState);
tLandToLoco.hasExitTime = true;
tLandToLoco.exitTime = 0.6f;
tLandToLoco.duration = 0.1f;

// Roll -> Locomotion
var tRollEnd = roll.AddTransition(locoState);
tRollEnd.hasExitTime = true;
tRollEnd.exitTime = 0.85f;
tRollEnd.duration = 0.1f;

// Flight transitions: Any non-flight air/ground -> FlyHover / FlyBoost
var tToHoverFromFall = fall.AddTransition(flyHover);
AddCond(tToHoverFromFall, AnimatorConditionMode.If, "IsFlying");
AddCond(tToHoverFromFall, AnimatorConditionMode.IfNot, "IsBoosting");

var tToHoverFromJump = jumpAir.AddTransition(flyHover);
AddCond(tToHoverFromJump, AnimatorConditionMode.If, "IsFlying");
AddCond(tToHoverFromJump, AnimatorConditionMode.IfNot, "IsBoosting");

var tToHoverFromLoco = locoState.AddTransition(flyHover);
AddCond(tToHoverFromLoco, AnimatorConditionMode.If, "IsFlying");
AddCond(tToHoverFromLoco, AnimatorConditionMode.IfNot, "IsBoosting");

var tHoverToBoost = flyHover.AddTransition(flyBoost);
AddCond(tHoverToBoost, AnimatorConditionMode.If, "IsBoosting");
tHoverToBoost.duration = 0.09f;

var tBoostToHover = flyBoost.AddTransition(flyHover);
AddCond(tBoostToHover, AnimatorConditionMode.IfNot, "IsBoosting");
tBoostToHover.duration = 0.12f;

// Exit Flight -> Fall or Locomotion
var tHoverToLoco = flyHover.AddTransition(locoState);
AddCond(tHoverToLoco, AnimatorConditionMode.IfNot, "IsFlying");
AddCond(tHoverToLoco, AnimatorConditionMode.If, "IsGrounded");

var tHoverToFall = flyHover.AddTransition(fall);
AddCond(tHoverToFall, AnimatorConditionMode.IfNot, "IsFlying");
AddCond(tHoverToFall, AnimatorConditionMode.IfNot, "IsGrounded");

var tBoostToLoco = flyBoost.AddTransition(locoState);
AddCond(tBoostToLoco, AnimatorConditionMode.IfNot, "IsFlying");
AddCond(tBoostToLoco, AnimatorConditionMode.If, "IsGrounded");

var tBoostToFall = flyBoost.AddTransition(fall);
AddCond(tBoostToFall, AnimatorConditionMode.IfNot, "IsFlying");
AddCond(tBoostToFall, AnimatorConditionMode.IfNot, "IsGrounded");

// AirDash -> FlyBoost / FlyHover / Fall
var tDashToBoost = airDash.AddTransition(flyBoost);
tDashToBoost.hasExitTime = true;
tDashToBoost.exitTime = 0.85f;
tDashToBoost.duration = 0.08f;
tDashToBoost.AddCondition(AnimatorConditionMode.If, 0f, "IsBoosting");

var tDashToHover = airDash.AddTransition(flyHover);
tDashToHover.hasExitTime = true;
tDashToHover.exitTime = 0.85f;
tDashToHover.duration = 0.08f;
tDashToHover.AddCondition(AnimatorConditionMode.If, 0f, "IsFlying");
tDashToHover.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsBoosting");

var tDashToFall = airDash.AddTransition(fall);
tDashToFall.hasExitTime = true;
tDashToFall.exitTime = 0.85f;
tDashToFall.duration = 0.1f;
tDashToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsFlying");

// GetUp -> Locomotion
var tGetUpF = getUpFront.AddTransition(locoState);
tGetUpF.hasExitTime = true;
tGetUpF.exitTime = 0.9f;
var tGetUpB = getUpBack.AddTransition(locoState);
tGetUpB.hasExitTime = true;
tGetUpB.exitTime = 0.9f;

EditorUtility.SetDirty(controller);
AssetDatabase.SaveAssets();

return "Rebuilt Player.controller with " + clips.Count + " native clips: " + string.Join(", ", clips.Keys);
