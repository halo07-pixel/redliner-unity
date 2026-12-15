using NUnit.Framework;
using Redliner.Core;
using UnityEngine;

namespace Redliner.Tests.EditMode
{
    public sealed class PlayerMovementModelTests
    {
        private static PlayerMoveInput MakeInput(
            Vector2 moveAxes,
            bool jumpPressed = false,
            bool jumpHeld = false,
            bool rollPressed = false)
        {
            return new PlayerMoveInput
            {
                MoveAxes = moveAxes,
                CameraPlanarForward = Vector3.forward,
                CameraPlanarRight = Vector3.right,
                JumpPressed = jumpPressed,
                JumpHeld = jumpHeld,
                RollPressed = rollPressed
            };
        }

        [Test]
        public void AccelerationAndDeceleration_UseSeparateRates()
        {
            var settings = LocomotionSettings.CreateDefault();
            settings.MoveSpeed = 10f;
            settings.Acceleration = 20f; // +2 m/s per 0.1s
            settings.Deceleration = 50f; // -5 m/s per 0.1s

            var model = new PlayerMovementModel(settings);
            model.Tick(0.1f, MakeInput(Vector2.up), isGrounded: true, isCeilingBlocked: false);
            Assert.That(model.PlanarSpeed, Is.EqualTo(2f).Within(0.01f));

            // Accelerate to 6 m/s
            model.Tick(0.2f, MakeInput(Vector2.up), isGrounded: true, isCeilingBlocked: false);
            Assert.That(model.PlanarSpeed, Is.EqualTo(6f).Within(0.01f));

            // Release input -> decelerate faster (-5 m/s in 0.1s -> 1 m/s)
            model.Tick(0.1f, MakeInput(Vector2.zero), isGrounded: true, isCeilingBlocked: false);
            Assert.That(model.PlanarSpeed, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void CoyoteTime_AllowsJumpWithinWindow_AndRejectsAfterWindow()
        {
            var settings = LocomotionSettings.CreateDefault();
            settings.CoyoteTime = 0.12f;
            var model = new PlayerMovementModel(settings);

            // Grounded frame sets coyote timer
            model.Tick(0.02f, MakeInput(Vector2.zero), isGrounded: true, isCeilingBlocked: false);
            // Leave ground for 0.08s (< 0.12s) and jump
            model.Tick(0.08f, MakeInput(Vector2.zero), isGrounded: false, isCeilingBlocked: false);

            bool jumped = false;
            model.Jumped += () => jumped = true;
            model.Tick(0.016f, MakeInput(Vector2.zero, jumpPressed: true, jumpHeld: true), isGrounded: false, isCeilingBlocked: false);

            Assert.IsTrue(jumped);
            Assert.Greater(model.VerticalVelocity, 0f);

            // Now exhaust coyote time without grounded state
            var modelLate = new PlayerMovementModel(settings);
            modelLate.Tick(0.02f, MakeInput(Vector2.zero), isGrounded: true, isCeilingBlocked: false);
            modelLate.Tick(0.15f, MakeInput(Vector2.zero), isGrounded: false, isCeilingBlocked: false);

            bool lateJumped = false;
            modelLate.Jumped += () => lateJumped = true;
            modelLate.Tick(0.016f, MakeInput(Vector2.zero, jumpPressed: true, jumpHeld: true), isGrounded: false, isCeilingBlocked: false);

            Assert.IsFalse(lateJumped);
        }

        [Test]
        public void JumpBuffer_TriggersJumpImmediatelyUponLanding()
        {
            var settings = LocomotionSettings.CreateDefault();
            settings.JumpBufferTime = 0.12f;
            var model = new PlayerMovementModel(settings);

            bool jumped = false;
            model.Jumped += () => jumped = true;

            // Airborne past coyote time
            model.Tick(0.20f, MakeInput(Vector2.zero), isGrounded: false, isCeilingBlocked: false);
            // Press jump 0.06s before landing
            model.Tick(0.06f, MakeInput(Vector2.zero, jumpPressed: true, jumpHeld: true), isGrounded: false, isCeilingBlocked: false);
            Assert.IsFalse(jumped);

            // Land on ground -> buffered jump fires immediately
            model.Tick(0.016f, MakeInput(Vector2.zero, jumpHeld: true), isGrounded: true, isCeilingBlocked: false);
            Assert.IsTrue(jumped);
            Assert.Greater(model.VerticalVelocity, 0f);
        }

        [Test]
        public void JumpCut_AndFallGravityMultiplier_WorkCorrectly()
        {
            var settings = LocomotionSettings.CreateDefault();
            settings.JumpCutMultiplier = 0.4f;
            settings.Gravity = -20f;
            settings.FallGravityMultiplier = 2.0f;
            var model = new PlayerMovementModel(settings);

            model.Tick(0.016f, MakeInput(Vector2.zero), isGrounded: true, isCeilingBlocked: false);
            model.Tick(0.016f, MakeInput(Vector2.zero, jumpPressed: true, jumpHeld: true), isGrounded: true, isCeilingBlocked: false);
            float initialVy = model.VerticalVelocity;

            // Release jump early while still moving upward
            model.Tick(0.016f, MakeInput(Vector2.zero, jumpHeld: false), isGrounded: false, isCeilingBlocked: false);
            Assert.Less(model.VerticalVelocity, initialVy * 0.55f);

            // Step until falling and verify stronger fall gravity (-40 m/s^2)
            for (int i = 0; i < 30; i++)
                model.Tick(0.02f, MakeInput(Vector2.zero), isGrounded: false, isCeilingBlocked: false);

            float vyBefore = model.VerticalVelocity;
            Assert.Less(vyBefore, 0f);
            model.Tick(0.1f, MakeInput(Vector2.zero), isGrounded: false, isCeilingBlocked: false);
            Assert.That(model.VerticalVelocity - vyBefore, Is.EqualTo(-4.0f).Within(0.05f));
        }

        [Test]
        public void Roll_ShrinksCollider_AndStaysCrouchedWhileCeilingBlocked()
        {
            var settings = LocomotionSettings.CreateDefault();
            settings.RollDuration = 0.40f;
            settings.CrouchSpeed = 3.0f;
            var model = new PlayerMovementModel(settings);

            model.Tick(0.016f, MakeInput(Vector2.zero), isGrounded: true, isCeilingBlocked: false);
            model.Tick(0.016f, MakeInput(Vector2.up, rollPressed: true), isGrounded: true, isCeilingBlocked: false);

            Assert.IsTrue(model.IsRolling);
            Assert.IsTrue(model.IsCrouching);
            Assert.That(model.DesiredColliderHeight, Is.EqualTo(settings.CrouchHeight).Within(0.001f));

            // Advance past roll duration while still under low ceiling
            for (int i = 0; i < 6; i++)
            {
                model.Tick(0.1f, MakeInput(Vector2.up), isGrounded: true, isCeilingBlocked: true);
            }

            Assert.IsFalse(model.IsRolling);
            Assert.IsTrue(model.IsCrouching);
            Assert.That(model.DesiredColliderHeight, Is.EqualTo(settings.CrouchHeight).Within(0.001f));
            Assert.LessOrEqual(model.PlanarSpeed, settings.CrouchSpeed + 0.05f);

            // Exit ceiling -> stands back up
            model.Tick(0.016f, MakeInput(Vector2.up), isGrounded: true, isCeilingBlocked: false);
            Assert.IsFalse(model.IsCrouching);
            Assert.That(model.DesiredColliderHeight, Is.EqualTo(settings.StandingHeight).Within(0.001f));
        }

        [Test]
        public void DoubleTapSpaceInAir_EntersFlight_AndHoverMovesUpAndDown()
        {
            var settings = LocomotionSettings.CreateDefault();
            var model = new PlayerMovementModel(settings);
            bool? flightChanged = null;
            model.FlightStateChanged += v => flightChanged = v;

            // Jump from ground (tap 1)
            model.Tick(0.02f, MakeInput(Vector2.zero), isGrounded: true, isCeilingBlocked: false);
            model.Tick(0.02f, MakeInput(Vector2.zero, jumpPressed: true, jumpHeld: true), isGrounded: true, isCeilingBlocked: false);
            Assert.IsFalse(model.IsFlying);

            // Second tap in air within DoubleTapSpaceWindow -> enters Flight
            model.Tick(0.08f, MakeInput(Vector2.zero, jumpPressed: true, jumpHeld: true), isGrounded: false, isCeilingBlocked: false);
            Assert.IsTrue(model.IsFlying);
            Assert.AreEqual(true, flightChanged);

            // Hold Descend -> vertical velocity becomes negative
            var descendInput = MakeInput(Vector2.zero);
            descendInput.DescendHeld = true;
            for (int i = 0; i < 15; i++)
                model.Tick(0.02f, descendInput, isGrounded: false, isCeilingBlocked: false);
            Assert.Less(model.VerticalVelocity, -1f);

            // Touch ground while descending -> exits flight
            model.Tick(0.02f, descendInput, isGrounded: true, isCeilingBlocked: false);
            Assert.IsFalse(model.IsFlying);
            Assert.AreEqual(false, flightChanged);
        }

        [Test]
        public void ShiftBoost_AndAirDash_WorkInFlight()
        {
            var settings = LocomotionSettings.CreateDefault();
            var model = new PlayerMovementModel(settings);
            model.SetFlying(true);

            bool boostFired = false;
            model.BoostStateChanged += b => { if (b) boostFired = true; };

            var boostInput = MakeInput(Vector2.up);
            boostInput.BoostHeld = true;
            boostInput.CameraLookDirection = new Vector3(0f, 0.35f, 1f).normalized;

            for (int i = 0; i < 30; i++)
                model.Tick(0.02f, boostInput, isGrounded: false, isCeilingBlocked: false);

            Assert.IsTrue(boostFired);
            Assert.IsTrue(model.IsBoosting);
            Assert.Greater(model.TotalVelocity.magnitude, 18f);
            Assert.Greater(model.VerticalVelocity, 3f);

            // Now Q Snap Air-Dash to the left (-X) -> cancels forward momentum immediately
            Vector3 dashedDir = Vector3.zero;
            model.AirDashTriggered += d => dashedDir = d;
            var dashInput = MakeInput(Vector2.left);
            dashInput.AirDashPressed = true;
            model.Tick(0.02f, dashInput, isGrounded: false, isCeilingBlocked: false);

            Assert.IsTrue(model.IsAirDashing);
            Assert.Less(dashedDir.x, -0.8f);
            Assert.Less(model.PlanarVelocity.x, -20f);
            Assert.That(model.PlanarVelocity.z, Is.EqualTo(0f).Within(0.5f));
        }
    }
}
