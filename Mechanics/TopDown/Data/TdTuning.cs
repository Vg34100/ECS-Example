namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>THORNVALE numbers (one place to tune). Health is in half hearts: 2 = one heart.</summary>
    public static class TdTuning
    {
        public const float Zoom = 4f;
        /// <summary>HUD band above the room, in world pixels (x Zoom on screen).</summary>
        public const float HudWorldHeight = 20f;

        // Player
        public const float WalkSpeed = 78f;
        public const int PlayerBox = 10;
        public const int StartHearts = 3;
        /// <summary>Wardstones the lake shrine wants (round 3: the MILLRACE holds the third).</summary>
        public const int WardstonesNeeded = 3;
        public const int PiecesPerHeart = 4;
        public const float HurtInvulnerable = 1.1f;
        public const float HurtKnockback = 190f;
        public const float SwordSeconds = 0.24f;
        public const float SwordCooldown = 0.1f;
        public const float SwordReach = 21f;
        public const float SwordHalfArc = 1.25f; // radians each side of facing
        public const float SwordDamage = 1f;
        public const float SwordKnockback = 170f;

        public const float DashSeconds = 0.26f;
        public const float DashSpeed = 215f;
        public const float DashCooldown = 0.45f;

        public const float HookSpeed = 300f;
        public const float HookRange = 104f;
        public const float HookPullSpeed = 230f;
        public const float HookStun = 1.8f;

        public const float SeedFuse = 1.3f;
        public const float SeedRadius = 26f;
        public const float SeedDamage = 2f;
        public const int SeedsStart = 10;
        public const int SeedsMax = 15;

        public const float PitFallSeconds = 0.5f;
        public const float HopSeconds = 0.34f;
        public const float HopHeight = 9f;
        public const int PitDamage = 1;

        // Enemies
        public const float EnemyHurtInvulnerable = 0.28f;
        public const float BossHurtInvulnerable = 0.42f;
        public const float EnemyStunAfterHit = 0.22f;
        public const float HitStopSword = 0.055f;
        public const float HitStopKill = 0.085f;

        // Drops (chance per kill / cut)
        public const float DropGlint = 0.38f, DropGlintFive = 0.08f, DropHeart = 0.16f, DropSeeds = 0.14f;
        public const float GrassGlint = 0.18f, GrassHeart = 0.07f;
        public const float PickupLifetime = 9f;

        // Flow
        public const float ScrollSeconds = 0.55f;
        public const float FadeSeconds = 0.28f;
        public const float BannerSeconds = 3.2f;
        public const float RegionTitleSeconds = 2.2f;

        // Open overworld (round 2)
        public const float CameraDeadZoneX = 18f, CameraDeadZoneY = 10f;
        public const float CameraSmoothing = 8f;
        public const float CameraRegionBlend = 0.5f;
        /// <summary>Spawn points come alive this far outside the view (world px), and things are removed past the despawn margin.</summary>
        public const int SpawnMargin = 40, DespawnMargin = 170;
        /// <summary>NavigationField window around the hero (tiles), moved in steps of NavWindowSnap tiles.</summary>
        public const int NavWindowW = 30, NavWindowH = 18, NavWindowSnap = 4;
    }
}
