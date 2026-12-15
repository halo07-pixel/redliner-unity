using System.Collections;
using NUnit.Framework;
using Redliner.Core;
using Redliner.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Redliner.Tests.PlayMode
{
    public sealed class PlayerLocomotionPlayModeTests
    {
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.Destroy(_root);
        }

        private (GameObject stage, PlayerController player) SpawnTestPlayer(Vector3 startPos)
        {
            _root = new GameObject("PlayModeTestStage");
            int worldLayer = LayerMask.NameToLayer("World");
            int playerLayer = LayerMask.NameToLayer("PlayerBody");
            if (worldLayer < 0) worldLayer = 0;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.layer = worldLayer;
            floor.transform.SetParent(_root.transform);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(40f, 1f, 40f);

            var playerGo = new GameObject("TestPlayer");
            playerGo.layer = playerLayer >= 0 ? playerLayer : 0;
            playerGo.transform.SetParent(_root.transform);
            playerGo.transform.position = startPos;

            var cc = playerGo.AddComponent<CharacterController>();
            cc.radius = 0.34f;
            cc.stepOffset = 0.25f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.04f;

            var player = playerGo.AddComponent<PlayerController>();
            return (_root, player);
        }

        private static IEnumerator WaitUntilGrounded(PlayerController player, int maxSteps = 30)
        {
            for (int i = 0; i < maxSteps; i++)
            {
                player.SetSimulatedInput(new PlayerMoveInput
                {
                    CameraPlanarForward = Vector3.forward,
                    CameraPlanarRight = Vector3.right
                });
                yield return new WaitForFixedUpdate();
                if (player.Controller.isGrounded)
                    yield break;
            }
        }

        [UnityTest]
        public IEnumerator Player_StepsUp016mStairs_SmoothlyWithoutGettingStuck()
        {
            var (stage, player) = SpawnTestPlayer(new Vector3(0f, 0.05f, 0f));
            int worldLayer = LayerMask.NameToLayer("World");

            var step1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            step1.layer = worldLayer;
            step1.transform.SetParent(stage.transform);
            step1.transform.position = new Vector3(0f, 0.08f, 3.0f);
            step1.transform.localScale = new Vector3(4f, 0.16f, 2f);

            var step2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            step2.layer = worldLayer;
            step2.transform.SetParent(stage.transform);
            step2.transform.position = new Vector3(0f, 0.16f, 7.0f);
            step2.transform.localScale = new Vector3(4f, 0.32f, 6f);

            yield return WaitUntilGrounded(player);

            int steps = Mathf.RoundToInt(1.35f / Time.fixedDeltaTime);
            for (int i = 0; i < steps; i++)
            {
                player.SetSimulatedInput(new PlayerMoveInput
                {
                    MoveAxes = Vector2.up,
                    CameraPlanarForward = Vector3.forward,
                    CameraPlanarRight = Vector3.right
                });
                yield return new WaitForFixedUpdate();
            }

            Assert.GreaterOrEqual(player.transform.position.z, 4.5f, "Player failed to move over 0.16m steps.");
            Assert.GreaterOrEqual(player.transform.position.y, 0.30f, "Player did not climb onto second 0.16m step.");
        }

        [UnityTest]
        public IEnumerator Player_RollShrinksColliderUnderLowCeiling_AndStandsUpAfterClearing()
        {
            var (stage, player) = SpawnTestPlayer(new Vector3(0f, 0.05f, 0f));
            int worldLayer = LayerMask.NameToLayer("World");

            var arch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arch.name = "LowCeiling";
            arch.layer = worldLayer;
            arch.transform.SetParent(stage.transform);
            arch.transform.position = new Vector3(0f, 1.50f, 4.0f);
            arch.transform.localScale = new Vector3(4f, 0.50f, 5.0f);

            yield return WaitUntilGrounded(player);
            Assert.IsTrue(player.Controller.isGrounded, "Player failed to ground before rolling.");

            player.SetSimulatedInput(new PlayerMoveInput
            {
                MoveAxes = Vector2.up,
                CameraPlanarForward = Vector3.forward,
                CameraPlanarRight = Vector3.right,
                RollPressed = true
            });
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(player.Model.IsRolling, "Roll should start when grounded.");
            Assert.Less(player.Controller.height, 1.1f);

            bool observedCeilingHold = false;
            int maxSteps = Mathf.RoundToInt(3.2f / Time.fixedDeltaTime);
            for (int i = 0; i < maxSteps; i++)
            {
                player.SetSimulatedInput(new PlayerMoveInput
                {
                    MoveAxes = Vector2.up,
                    CameraPlanarForward = Vector3.forward,
                    CameraPlanarRight = Vector3.right
                });
                yield return new WaitForFixedUpdate();

                float z = player.transform.position.z;
                if (z > 2.0f && z < 6.0f && !player.Model.IsRolling && player.Model.IsCeilingBlocked)
                {
                    observedCeilingHold = true;
                    Assert.Less(player.Controller.height, 1.1f, "Should remain crouched while under ceiling.");
                }

                if (z > 7.0f && !player.Model.IsCrouching)
                    break;
            }

            Assert.IsTrue(observedCeilingHold, "Player should remain crouched after roll ends while under low ceiling.");
            Assert.Greater(player.transform.position.z, 6.8f, "Player should exit the low ceiling.");
            Assert.GreaterOrEqual(player.Controller.height, 1.8f, "Player should restore standing height after clearing ceiling.");
        }

        [UnityTest]
        public IEnumerator PlayerBodyAndEnemyBodyLayers_AreSeparatedAndDoNotBlockOrRideUp()
        {
            var (stage, player) = SpawnTestPlayer(new Vector3(0f, 0.05f, 0f));
            int playerLayer = LayerMask.NameToLayer("PlayerBody");
            int enemyLayer = LayerMask.NameToLayer("EnemyBody");

            Assert.IsTrue(Physics.GetIgnoreLayerCollision(playerLayer, enemyLayer), "PlayerBody and EnemyBody must ignore collisions.");

            var enemy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            enemy.name = "EnemyBodyDummy";
            enemy.layer = enemyLayer;
            enemy.transform.SetParent(stage.transform);
            enemy.transform.position = new Vector3(0f, 1.0f, 1.5f);

            yield return WaitUntilGrounded(player);

            int steps = Mathf.RoundToInt(0.8f / Time.fixedDeltaTime);
            for (int i = 0; i < steps; i++)
            {
                player.SetSimulatedInput(new PlayerMoveInput
                {
                    MoveAxes = Vector2.up,
                    CameraPlanarForward = Vector3.forward,
                    CameraPlanarRight = Vector3.right
                });
                yield return new WaitForFixedUpdate();
            }

            Assert.Greater(player.transform.position.z, 2.2f, "Player should pass cleanly past EnemyBody without capsule snag.");
            Assert.Less(player.transform.position.y, 0.25f, "Player should not ride up onto EnemyBody's head.");
        }

        [UnityTest]
        public IEnumerator FixedUpdateLocomotion_IsFrameRateIndependent_Between30And144Fps()
        {
            // Probe trajectory over 1.0s simulated time at 30 FPS vs 144 FPS capture rates
            Vector3 posAt30 = Vector3.zero;
            Vector3 posAt144 = Vector3.zero;
            float prevCapture = Time.captureDeltaTime;

            try
            {
                Time.captureDeltaTime = 1f / 30f;
                var (_, player30) = SpawnTestPlayer(new Vector3(0f, 0.05f, 0f));
                yield return WaitUntilGrounded(player30);
                for (int i = 0; i < 50; i++)
                {
                    player30.SetSimulatedInput(new PlayerMoveInput
                    {
                        MoveAxes = Vector2.up,
                        CameraPlanarForward = Vector3.forward,
                        CameraPlanarRight = Vector3.right,
                        JumpPressed = i == 5,
                        JumpHeld = i >= 5 && i < 20
                    });
                    yield return new WaitForFixedUpdate();
                }
                posAt30 = player30.transform.position;
                Object.Destroy(_root);
                _root = null;
                yield return null;

                Time.captureDeltaTime = 1f / 144f;
                var (_, player144) = SpawnTestPlayer(new Vector3(0f, 0.05f, 0f));
                yield return WaitUntilGrounded(player144);
                for (int i = 0; i < 50; i++)
                {
                    player144.SetSimulatedInput(new PlayerMoveInput
                    {
                        MoveAxes = Vector2.up,
                        CameraPlanarForward = Vector3.forward,
                        CameraPlanarRight = Vector3.right,
                        JumpPressed = i == 5,
                        JumpHeld = i >= 5 && i < 20
                    });
                    yield return new WaitForFixedUpdate();
                }
                posAt144 = player144.transform.position;
            }
            finally
            {
                Time.captureDeltaTime = prevCapture;
            }

            Assert.That(Vector3.Distance(posAt30, posAt144), Is.LessThan(0.05f),
                $"30 FPS ({posAt30}) vs 144 FPS ({posAt144}) trajectories diverged.");
        }

        [UnityTest]
        public IEnumerator PlayerFeel_ReusesPooledParticleSystems_WithZeroLeakedInstances()
        {
            _root = new GameObject("FeelPoolTestStage");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player_Humanoid.prefab");
            Assert.IsNotNull(prefab);

            var playerGo = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, _root.transform);
            var feel = playerGo.GetComponent<PlayerFeelController>();
            Assert.IsNotNull(feel);
            Assert.IsNotNull(feel.DustPuffParticles);
            Assert.IsNotNull(feel.RollAccentParticles);

            int initialPsCount = Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length;

            for (int i = 0; i < 10; i++)
            {
                feel.OnJumped();
                feel.OnRolled();
                feel.OnLanded(8f);
                yield return null;
            }

            int afterPsCount = Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length;
            Assert.AreEqual(initialPsCount, afterPsCount, "Feel events must reuse pooled ParticleSystems without instantiating new ones.");
            Assert.Greater(feel.DustPuffParticles.particleCount + feel.RollAccentParticles.particleCount, 0, "Pooled ParticleSystem should emit particles.");
        }

        [UnityTest]
        public IEnumerator Player_DoubleTapSpace_FliesBoostsAndAirDashesInPlayMode()
        {
            var (_, player) = SpawnTestPlayer(new Vector3(0f, 0.05f, 0f));
            yield return WaitUntilGrounded(player);

            // Jump (tap 1)
            player.SetSimulatedInput(new PlayerMoveInput
            {
                CameraPlanarForward = Vector3.forward,
                CameraPlanarRight = Vector3.right,
                JumpPressed = true,
                JumpHeld = true
            });
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            // Double-tap Space in air (tap 2) -> enter flight
            player.SetSimulatedInput(new PlayerMoveInput
            {
                CameraPlanarForward = Vector3.forward,
                CameraPlanarRight = Vector3.right,
                JumpPressed = true,
                JumpHeld = true
            });
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(player.Model.IsFlying, "Player should enter 3D flight on double-tap Space.");

            // Hold Boost along pitched camera look
            for (int i = 0; i < 20; i++)
            {
                player.SetSimulatedInput(new PlayerMoveInput
                {
                    MoveAxes = Vector2.up,
                    CameraPlanarForward = Vector3.forward,
                    CameraPlanarRight = Vector3.right,
                    CameraLookDirection = new Vector3(0f, 0.3f, 1f).normalized,
                    BoostHeld = true
                });
                yield return new WaitForFixedUpdate();
            }

            Assert.IsTrue(player.Model.IsBoosting);
            Assert.Greater(player.transform.position.y, 1.5f);
            Assert.Greater(player.transform.position.z, 3.0f);

            // Snap Air-Dash left (-X)
            player.SetSimulatedInput(new PlayerMoveInput
            {
                MoveAxes = Vector2.left,
                CameraPlanarForward = Vector3.forward,
                CameraPlanarRight = Vector3.right,
                AirDashPressed = true
            });
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(player.Model.IsAirDashing);
            Assert.Less(player.Model.PlanarVelocity.x, -15f);
        }

        [UnityTest]
        public IEnumerator CameraRig_OverlappingHitStops_RestoreTimeScaleAndDecayTrauma()
        {
            _root = new GameObject("CameraFeelTestStage");
            var rigGo = new GameObject("CameraRig");
            rigGo.transform.SetParent(_root.transform);
            var rig = rigGo.AddComponent<CameraRigController>();
            rig.InjectReferences(null, null, null, null, null, lockCursor: false);

            rig.AddDirectionalRecoil(Vector3.back * 0.2f, 0.8f);
            Assert.Greater(rig.CurrentTrauma, 0.5f);

            // Fire two overlapping hit-stops 30ms apart
            rig.TriggerHitStop(0.08f, 0.05f);
            yield return new WaitForSecondsRealtime(0.03f);
            rig.TriggerHitStop(0.08f, 0.05f);

            // After first timer would have finished (0.06s more), second hit-stop must still hold timeScale
            yield return new WaitForSecondsRealtime(0.055f);
            Assert.Less(Time.timeScale, 0.2f, "First hit-stop must not restore timeScale while second hit-stop is active.");

            // After second hit-stop finishes, timeScale must return to 1.0
            yield return new WaitForSecondsRealtime(0.08f);
            Assert.That(Time.timeScale, Is.EqualTo(1.0f).Within(0.01f));

            // Wait for trauma to decay to 0
            yield return new WaitForSecondsRealtime(0.85f);
            Assert.That(rig.CurrentTrauma, Is.EqualTo(0f).Within(0.01f));
        }
    }
}
