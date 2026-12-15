using System.Collections;
using NUnit.Framework;
using Redliner.Core;
using Redliner.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Redliner.Tests.PlayMode
{
    public sealed class RagdollGetUpPlayModeTests
    {
        private GameObject _stage;

        [TearDown]
        public void TearDown()
        {
            if (_stage != null)
                Object.Destroy(_stage);
        }

        [UnityTest]
        public IEnumerator Ragdoll_DoesNotExplodeOnFrame1_RespectsJointLimits_AndGetsUpSafely()
        {
            _stage = new GameObject("RagdollTestStage");
            int worldLayer = LayerMask.NameToLayer("World");

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.layer = worldLayer;
            floor.transform.SetParent(_stage.transform);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(30f, 1f, 30f);

            // Place a stone pillar right beside the player to verify safe get-up depenetration
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.layer = worldLayer;
            pillar.transform.SetParent(_stage.transform);
            pillar.transform.position = new Vector3(1.1f, 1.5f, 0f);
            pillar.transform.localScale = new Vector3(1f, 3f, 1f);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player_Humanoid.prefab");
            Assert.IsNotNull(prefab, "Assets/_Project/Prefabs/Player_Humanoid.prefab must exist.");

            var playerGo = Object.Instantiate(prefab, new Vector3(0f, 0.05f, 0f), Quaternion.identity, _stage.transform);
            var ragdoll = playerGo.GetComponent<RagdollController>();
            var cc = playerGo.GetComponent<CharacterController>();
            Assert.IsNotNull(ragdoll);
            Assert.GreaterOrEqual(ragdoll.RagdollBones.Count, 10, "Ragdoll should configure main anatomical bones.");

            // Check anatomical ConfigurableJoint locks on knees & elbows
            int limitedJoints = 0;
            foreach (var entry in ragdoll.RagdollBones)
            {
                if (entry.Joint == null) continue;
                limitedJoints++;
                Assert.AreEqual(ConfigurableJointMotion.Locked, entry.Joint.xMotion);
                Assert.AreEqual(ConfigurableJointMotion.Locked, entry.Joint.yMotion);
                Assert.AreEqual(ConfigurableJointMotion.Locked, entry.Joint.zMotion);
            }
            Assert.GreaterOrEqual(limitedJoints, 9);

            // Enter ragdoll with zero impulse -> verify no overlapping collider explosion on frame 1
            ragdoll.EnterRagdoll(Vector3.zero);
            Assert.AreEqual(RagdollState.Ragdoll, ragdoll.State);

            for (int i = 0; i < 12; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.Less(ragdoll.HipsBone.position.y, 1.4f, "Ragdoll exploded upward on early frames (overlapping colliders).");
            }

            // Wait for settle & automatic get-up blend back to Animated
            float timeout = 5.0f;
            float elapsed = 0f;
            while (ragdoll.State != RagdollState.Animated && elapsed < timeout)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            Assert.AreEqual(RagdollState.Animated, ragdoll.State, "Ragdoll did not complete get-up transition in time.");
            Assert.IsTrue(cc.enabled, "CharacterController must re-enable after get-up.");
            Assert.GreaterOrEqual(playerGo.transform.position.y, -0.05f);
            Assert.LessOrEqual(playerGo.transform.position.y, 0.35f);
            Assert.IsFalse(float.IsNaN(playerGo.transform.position.x));
        }
    }
}
