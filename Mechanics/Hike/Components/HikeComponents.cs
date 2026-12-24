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

    /// <summary>The hero's game-side state (the movement lives in the shared SideScroller components).</summary>
    public struct HikePlayerComponent
    {
        public float BonkTimer, BonkCooldown, Invulnerable, Squash, RespawnTimer, IdleTime;
        public int BonkDirection;
        public bool Respawning;
        public float StepDust;
        /// <summary>X at the start of the frame (walked distance for the tutorial).</summary>
        public int XBefore;
        /// <summary>Where the body is held during the respawn fade.</summary>
        public Microsoft.Xna.Framework.Point FreezeAt;
    }

    public enum HikeCritterKind : byte { Beetle, Hopper, Moth, Crab, Swift, PillBug, WallSnail, Bat, Jelly, Wisp }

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
        /// <summary>Round 4: not out right now (night-only NPCs by day); not drawn, can't be talked to.</summary>
        public bool Hidden;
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
