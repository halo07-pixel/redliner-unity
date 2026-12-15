using System;
using System.Collections.Generic;
using UnityEngine;

namespace Redliner.Core
{
    /// <summary>
    /// Tunable locomotion, jump, and roll parameters shared between config assets and pure movement logic.
    /// </summary>
    [Serializable]
    public struct LocomotionSettings
    {
        public float MoveSpeed;
        public float CrouchSpeed;
        public float Acceleration;
        public float Deceleration;
        public float AirAcceleration;
        public float AirDeceleration;
        public float TurnSpeedDeg;

        public float JumpHeight;
        public float Gravity;
        public float FallGravityMultiplier;
        public float JumpCutMultiplier;
        public float CoyoteTime;
        public float JumpBufferTime;

        public float RollSpeed;
        public float RollDuration;
        public float RollCooldown;

        public float StandingHeight;
        public float CrouchHeight;

        public FlightSettings Flight;

        public static LocomotionSettings CreateDefault() => new LocomotionSettings
        {
            MoveSpeed = 6.2f,
            CrouchSpeed = 3.2f,
            Acceleration = 38f,
            Deceleration = 48f,
            AirAcceleration = 18f,
            AirDeceleration = 6f,
            TurnSpeedDeg = 720f,

            JumpHeight = 1.65f,
            Gravity = -24f,
            FallGravityMultiplier = 1.75f,
            JumpCutMultiplier = 0.45f,
            CoyoteTime = 0.12f,
            JumpBufferTime = 0.12f,

            RollSpeed = 9.5f,
            RollDuration = 0.44f,
            RollCooldown = 0.55f,

            StandingHeight = 1.85f,
            CrouchHeight = 0.95f,

            Flight = FlightSettings.CreateDefault()
        };
    }

    /// <summary>
    /// Tunable 3D flight parameters (hover, Shift boost, Q snap air-dash, lean angles).
    /// </summary>
    [Serializable]
    public struct FlightSettings
    {
        public float DoubleTapSpaceWindow;
        public float HoverSpeed;
        public float HoverVerticalSpeed;
        public float HoverAcceleration;
        public float HoverDeceleration;
        public float BoostSpeed;
        public float BoostAcceleration;
        public float AirDashSpeed;
        public float AirDashDuration;
        public float AirDashCooldown;
        public float FlightTurnSpeedDeg;
        public float MaxPitchDeg;
        public float MaxBankDeg;

        public static FlightSettings CreateDefault() => new FlightSettings
        {
            DoubleTapSpaceWindow = 0.32f,
            HoverSpeed = 15f,
            HoverVerticalSpeed = 10f,
            HoverAcceleration = 36f,
            HoverDeceleration = 22f,
            BoostSpeed = 34f,
            BoostAcceleration = 72f,
            AirDashSpeed = 42f,
            AirDashDuration = 0.24f,
            AirDashCooldown = 0.45f,
            FlightTurnSpeedDeg = 600f,
            MaxPitchDeg = 42f,
            MaxBankDeg = 42f
        };
    }

    /// <summary>
    /// Per-frame locomotion input snapshot decoupled from Unity Input System.
    /// </summary>
    public struct PlayerMoveInput
    {
        public Vector2 MoveAxes;
        public Vector3 CameraPlanarForward;
        public Vector3 CameraPlanarRight;
        public Vector3 CameraLookDirection;
        public bool JumpPressed;
        public bool JumpHeld;
        public bool DescendHeld;
        public bool BoostHeld;
        public bool RollPressed;
        public bool AirDashPressed;
        public bool HasLockOnDirection;
        public Vector3 LockOnDirection;
    }

    /// <summary>
    /// Targetable entity for Cinemachine Lock-On and directional attacks/rolls.
    /// </summary>
    public interface ILockOnTarget
    {
        Transform LockOnPoint { get; }
        bool IsLockOnAvailable { get; }
        string DisplayName { get; }
    }

    public interface ILockOnProvider
    {
        ILockOnTarget CurrentLockOnTarget { get; }
    }

    /// <summary>
    /// Zero-allocation registry of active Lock-On targets.
    /// </summary>
    public static class LockOnRegistry
    {
        private static readonly List<ILockOnTarget> _targets = new List<ILockOnTarget>();
        public static IReadOnlyList<ILockOnTarget> Targets => _targets;

        public static void Register(ILockOnTarget target)
        {
            if (target != null && !_targets.Contains(target))
                _targets.Add(target);
        }

        public static void Unregister(ILockOnTarget target)
        {
            if (target != null)
                _targets.Remove(target);
        }
    }

    public enum RagdollState
    {
        Animated = 0,
        Ragdoll = 1,
        Settled = 2,
        BlendingToGetUp = 3
    }

    /// <summary>
    /// Contract for toggling physical ragdoll and smooth get-up recovery.
    /// </summary>
    public interface IRagdollController
    {
        RagdollState State { get; }
        event Action<RagdollState> StateChanged;
        void EnterRagdoll(Vector3 worldImpulse = default);
        bool TryStartGetUp();
    }
}
