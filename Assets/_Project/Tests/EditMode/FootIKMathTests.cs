using NUnit.Framework;
using Redliner.Core;
using UnityEngine;

namespace Redliner.Tests.EditMode
{
    public sealed class FootIKMathTests
    {
        [Test]
        public void Uneven016mStep_DropsPelvisAndPlacesBothFeetAccurately()
        {
            var leftSample = new FootRaycastSample
            {
                Hit = true,
                HitPoint = new Vector3(0.1f, 0.16f, 0f),
                HitNormal = Vector3.up
            };
            var rightSample = new FootRaycastSample
            {
                Hit = true,
                HitPoint = new Vector3(-0.1f, 0.0f, 0f),
                HitNormal = Vector3.up
            };

            // Root standing at upper step (0.16m) while right foot hangs over 0.00m floor
            FootIKSolution sol = FootIKMath.Solve(
                rootY: 0.16f,
                planarSpeed: 0f,
                runSpeedReference: 6.2f,
                isGrounded: true,
                isRollingOrRagdoll: false,
                ankleHeightOffset: 0.09f,
                maxStepDrop: 0.30f,
                maxStepUp: 0.32f,
                maxSlopeDeg: 35f,
                leftSample,
                new Vector3(0.1f, 0.25f, 0f),
                Quaternion.identity,
                rightSample,
                new Vector3(-0.1f, 0.25f, 0f),
                Quaternion.identity);

            Assert.That(sol.PelvisOffsetY, Is.EqualTo(-0.16f).Within(0.001f));
            Assert.That(sol.LeftFootPosition.y, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(sol.RightFootPosition.y, Is.EqualTo(0.09f).Within(0.001f));
            Assert.That(sol.LeftWeight, Is.EqualTo(1f).Within(0.001f));
            Assert.That(sol.RightWeight, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void AirborneOrRolling_DisablesFootIK()
        {
            var hit = new FootRaycastSample { Hit = true, HitPoint = Vector3.zero, HitNormal = Vector3.up };

            var airSol = FootIKMath.Solve(
                0f, 3f, 6.2f, isGrounded: false, isRollingOrRagdoll: false,
                0.09f, 0.3f, 0.32f, 35f,
                hit, Vector3.zero, Quaternion.identity,
                hit, Vector3.zero, Quaternion.identity);

            Assert.That(airSol.LeftWeight, Is.EqualTo(0f));
            Assert.That(airSol.RightWeight, Is.EqualTo(0f));
            Assert.That(airSol.PelvisOffsetY, Is.EqualTo(0f));

            var rollSol = FootIKMath.Solve(
                0f, 9f, 6.2f, isGrounded: true, isRollingOrRagdoll: true,
                0.09f, 0.3f, 0.32f, 35f,
                hit, Vector3.zero, Quaternion.identity,
                hit, Vector3.zero, Quaternion.identity);

            Assert.That(rollSol.LeftWeight, Is.EqualTo(0f));
            Assert.That(rollSol.RightWeight, Is.EqualTo(0f));
        }
    }
}
