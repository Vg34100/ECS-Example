using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>Tuning numbers of GARDEN CREW (untuned first pass).</summary>
    public static class GardenRules
    {
        public const string Title = "GARDEN CREW";

        // Day.
        public const float DayLength = 600f;      // 10 minutes (the open garden is about twice the old three gardens)
        public const float DuskSeconds = 60f;
        /// <summary>Clock segments on the HUD sun bar.</summary>
        public const int ClockSegments = 16;

        // Squad.
        public const int MaxFollowers = 60;
        /// <summary>Helpers + cocoons allowed out in the garden at once; the rest wait in the nest.</summary>
        public const int FieldCap = 100;
        public const float ThrowRange = 9f;
        public const float WhistleRadius = 6f;
        public const float PullReach = 1.5f;
        public const float NestReach = 3.2f;

        // Keeper.
        public const float KeeperSpeed = 5.6f;
        public const float KeeperHealth = 10f;
        public const float KeeperRegenAtCamp = 1f;   // per second
        public const float KeeperHurtInvulnerable = 1f;

        // Camp.
        public static readonly Vector3 CampCenter = Vector3.Zero;
        public const float CampRadius = 8.5f;
        public static readonly Vector3 NestPosition = new Vector3(0f, 0f, -2.5f);
        public const float NestDeliveryRadius = 1.7f;
        public static readonly Vector3 KeeperStart = new Vector3(0f, 0f, 4.5f);
        public const float CocoonRingMin = 3.2f;
        public const float CocoonRingMax = 6.5f;

        // World (one open garden, see GardenMap).
        public static readonly Vector2 BoundsMin = GardenMap.Min;
        public static readonly Vector2 BoundsMax = GardenMap.Max;
        public const float LanternRadius = 7.5f;
        public const float FairyLightRadius = 3.2f;
        public const float LanternWork = 4f;

        // Camera (third person: three zoom stops, each with its own distance and pitch).
        public const float CameraZoomNear = 9f, CameraZoomMid = 15f, CameraZoomFar = 24f;
        public const float CameraPitchNear = -.36f, CameraPitchMid = -.6f, CameraPitchFar = -.86f;
        public const float CameraFov = 50f;
        public const float CameraFollow = 7f;
        public const float CameraTurnSpeed = 2.2f;
        /// <summary>Lock-on reach (meters from the keeper) and how far the view leans toward the locked creature.</summary>
        public const float LockOnRange = 14f;
        /// <summary>Aim assist: a throw snaps to a target whose body edge is this close to the cursor (mouse / pad stick).</summary>
        /// <summary>Locked targets nearer than this don't swing the camera (round 4: a mite at your feet spun the view).</summary>
        public const float LockNoSwingDistance = 4f;

        public const float AimAssistRadius = 1.3f, AimAssistRadiusPad = 2.2f;
        public const float CameraClearance = .9f;

        /// <summary>Follow camera: swings behind the keeper while walking (fraction per second, delay, min speed, hold after Q/E).</summary>
        public const float CameraFollowRate = .9f, CameraFollowDelay = .6f, CameraFollowMinSpeed = 1.5f, CameraFollowManualHold = 1.6f;

        public static ECS_Base.Mechanics.Camera3D.Components.ThirdPersonRigComponent CameraRig()
        {
            var rig = ECS_Base.Mechanics.Camera3D.Components.ThirdPersonRigComponent.Create(
                CameraZoomNear, CameraZoomMid, CameraZoomFar, CameraPitchNear, CameraPitchMid, CameraPitchFar);
            rig.GroundClearance = CameraClearance;
            rig.LockFraming = .45f;
            rig.LockYawFollow = 1.6f;
            rig.LockYawMinDistance = LockNoSwingDistance;
            rig.LockZoomPerMeter = .3f;
            rig.AutoFollowRate = CameraFollowRate;
            rig.AutoFollowDelay = CameraFollowDelay;
            rig.AutoFollowMinSpeed = CameraFollowMinSpeed;
            rig.AutoFollowManualHold = CameraFollowManualHold;
            return rig;
        }

        /// <summary>Leaf scouts mark buried spots and treasures within this distance on the map.</summary>
        public const float ScoutMarkRadius = 9f;

        /// <summary>A glow spore lights the ground round itself (so it can be found, and carried, in the dark).</summary>
        public const float SporeLightRadius = 2.2f;

        /// <summary>The sprinkler: seconds on / off, how hard it throws light helpers, weight that holds its valve down.</summary>
        /// <summary>How dark unlit dark ground is drawn (round 3 was .9: the shed read as a flat navy sheet).</summary>
        public const float DarkVeilAlpha = .66f;

        /// <summary>Carrier cocoons for finishing all three of today's goals.</summary>
        public const int GoalReward = 4;

        public const float SprinklerOn = 3.5f, SprinklerOff = 3f, SprinklerKnock = 6f, ValveWeight = 6f;

        /// <summary>Cocoons a delivered loot value hatches (value 1 = 1 cocoon).</summary>
        public static int CocoonsFor(int value) => value;
    }
}
