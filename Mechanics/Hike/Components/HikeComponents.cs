using ECS_Base.Mechanics.Hike.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Components
{
    /// <summary>World singleton: the running game (terrain, save, mode, menus). One per world, never static.</summary>
    public struct HikeGameComponent
    {
        public HikeGame Game;
        public HikeGameComponent(HikeGame game) { Game = game; }
    }

    /// <summary>The hero's game-side state (the movement lives in the shared PixelPlatformer components).</summary>
    public struct HikePlayerComponent
    {
        public float BonkTimer, BonkCooldown, Invulnerable, Squash, RespawnTimer, IdleTime;
        public int BonkDirection;
        public bool Respawning;
        public float StepDust;
    }

    public enum HikeCritterKind : byte { Beetle, Hopper, Moth, Crab }

    public struct HikeCritterComponent
    {
        public HikeCritterKind Kind;
        public Point Home;
        public bool Dead;
        public float RespawnTimer, Flash, Anim;
    }

    public struct HikeNpcComponent
    {
        public int Id;
        public Vector2 Foot;
        public int Facing;
        /// <summary>Kip during a race: drawn along the race path instead of at home.</summary>
        public bool Racing;
    }

    public struct HikePickupComponent
    {
        public HikeMarker Kind;
        public string Id;
        public Vector2 Center;
        public float Bob;
    }

    public struct HikeCampfireComponent
    {
        public string Id;
        public string Name;
        public Vector2 Foot;
    }
}
