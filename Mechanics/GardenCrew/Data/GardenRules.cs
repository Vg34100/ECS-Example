using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>Tuning numbers of GARDEN CREW (untuned first pass).</summary>
    public static class GardenRules
    {
        public const string Title = "GARDEN CREW";

        // Day.
        public const float DayLength = 480f;      // 8 minutes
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

        // World.
        public static readonly Vector2 BoundsMin = new Vector2(-34f, -56f);
        public static readonly Vector2 BoundsMax = new Vector2(58f, 52f);
        public const float LanternRadius = 7.5f;
        public const float FairyLightRadius = 3.2f;
        public const float LanternWork = 4f;

        // Camera.
        public const float CameraDistance = 19f;
        public const float CameraPitch = -.78f;
        public const float CameraTurnSpeed = 1.9f;

        /// <summary>Cocoons a delivered loot value hatches (value 1 = 1 cocoon).</summary>
        public static int CocoonsFor(int value) => value;
    }
}
