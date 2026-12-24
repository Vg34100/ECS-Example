using ECS_Base.Mechanics.PipMote.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Components
{
    /// <summary>The hero. Health lives in the shared StatsComponent; this is the rest of Pip's state.</summary>
    public struct PipHeroComponent
    {
        /// <summary>Power-up worn now (one at a time).</summary>
        public PipPower Power;
        /// <summary>Hits the power-up still takes (the helm starts at two).</summary>
        public int PowerHits;
        /// <summary>Seconds since the power-up changed (pickup flash).</summary>
        public float PowerFlash;
        /// <summary>Seeds picked up in a row (rising pitch); resets after <see cref="Data.PipJuice.SeedChainWindow"/>.</summary>
        public int SeedChain;
        public float SeedChainTimer;
        public bool Coat => Power != PipPower.None;
        public float DeadTimer;
        public bool Dead;
        public int PreviousBottom;
        public float HurtFlash;
        public float Squash;
        /// <summary>Seconds since the last throw (anim).</summary>
        public float ThrowAnim;
        public float RunCycle;
        public bool Frozen;
    }

    public enum PipEnemyKind : byte { Beetle, Spikeshell, Hopper, Flitter, Spitter, Roller, Boss }

    public struct PipEnemyComponent
    {
        public PipEnemyKind Kind;
        public int Health;
        /// <summary>Flipped by Mote (spikeshell): stompable and harmless while &gt; 0.</summary>
        public float Flipped;
        public float HurtFlash;
        /// <summary>Spitter: time to the next shot, and the wind-up tell.</summary>
        public float ShotTimer;
        public bool WindingUp;
        public float Anim;
    }

    /// <summary>An enemy that was stomped or knocked out: tumbles off screen, then is removed.</summary>
    public struct PipDefeatedComponent
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public Point Size;
        public PipEnemyKind Kind;
        public float Time;
        public bool Squashed;
    }

    public enum PipPickupKind : byte { Seed, Sunstone, Heart, Coat, Power }

    public struct PipPickupComponent
    {
        public PipPickupKind Kind;
        public Vector2 Position;
        public int Index;
        /// <summary>Popped out of a prize block: flies up then falls to a rest point.</summary>
        public Vector2 Velocity;
        public float Life;
        public float Bob;
        /// <summary>Already found on an earlier run (sunstones drawn as outlines).</summary>
        public bool Found;
        /// <summary>&gt; 0: fades away when it runs out (a power-up knocked off Pip).</summary>
        public float Expire;
    }

    /// <summary>Which partner this companion is and which player it follows (slot 0 = Mote with player 1).</summary>
    public struct PipPartnerComponent
    {
        public int Slot;
        public string Partner;
        public int OwnerSlot;
    }

    /// <summary>A power-up on a stand. Taken = empty for a few seconds, then it grows back.</summary>
    public struct PipPedestalComponent
    {
        public Point Tile;
        public PipPower Power;
        public float Regrow;
        public readonly bool Ready => Regrow <= 0f;
    }

    /// <summary>A seed pod tile: a Mote hit pops the power-up out; the pod grows back later.</summary>
    public struct PipPodComponent
    {
        public Point Tile;
        public PipPower Power;
        public float Regrow;
        public bool Open;
    }

    public struct PipFlagComponent
    {
        public Point Tile;
        public int Order;
        public bool Reached;
        public float Wave;
    }

    public struct PipGoalComponent
    {
        public Point Tile;
        /// <summary>The second exit of a level (opens a secret path on the map).</summary>
        public bool Secret;
    }

    public struct PipSignComponent
    {
        public Point Tile;
        public string Text;
    }

    public struct PipNpcComponent
    {
        public Point Tile;
        public int TalkIndex;
        public string Name;
    }

    public struct PipLanternComponent
    {
        public Point Tile;
        public bool Lit;
        public float Flicker;
    }

    public struct PipShotComponent
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Life;
        public bool FromBoss;
    }

    /// <summary>Boss state (Thornback).</summary>
    public struct PipBossComponent
    {
        public int Phase;
        public PipBossState State;
        public float Timer;
        public int Direction;
        public int ShotsLeft;
        public bool Started;
        public bool Defeated;
        public float DefeatTimer;
        public int ArenaLeft, ArenaRight, FloorY;
        /// <summary>Phase 3: charges left before he stops at a wall.</summary>
        public int ChargesLeft;
        /// <summary>Flipped on his back (Mote hit him mid-leap): the daze lasts longer.</summary>
        public bool Flipped;
    }

    public enum PipStoneState : byte { Hanging, Shaking, Falling, Gone }

    /// <summary>A loose stone in the boss arena ceiling: a ground pound shakes the nearest one down; it dazes Thornback.</summary>
    public struct PipCeilingStoneComponent
    {
        public Point Tile;
        public PipStoneState State;
        public float Timer;
        public Vector2 Position;
        public float VelocityY;
    }

    public enum PipBossState : byte { Idle, Intro, WindUp, Charge, Dazed, Leap, Land, Spit, Hurt, Defeated }

    /// <summary>A small particle (dust, sparks, leaves, seeds).</summary>
    public struct PipParticleComponent
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Life;
        public float MaxLife;
        public Color Color;
        public float Size;
        public float Gravity;
    }

    /// <summary>Floating text ("+5", "FLAG").</summary>
    public struct PipPopupComponent
    {
        public Vector2 Position;
        public string Text;
        public Color Color;
        public float Life;
    }

    /// <summary>A shockwave travelling along the floor (boss landing).</summary>
    public struct PipShockwaveComponent
    {
        /// <summary>Height of the ridge in px (hurts Pip below it).</summary>
        public float Height;
        public Vector2 Position;
        public int Direction;
        public float Speed;
        public float Life;
    }
}

namespace ECS_Base.Mechanics.PipMote.Components
{
    /// <summary>World singleton pointing at the game context (footage bot and tools read the game state through it).</summary>
    public struct PipContextComponent
    {
        public ECS_Base.Mechanics.PipMote.Systems.PipContext Context;
        public PipContextComponent(ECS_Base.Mechanics.PipMote.Systems.PipContext context) { Context = context; }
    }
}
