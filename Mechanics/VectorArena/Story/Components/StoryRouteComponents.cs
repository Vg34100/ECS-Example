using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story.Components
{
    // Round 2 secret-route missions (Story/Missions/RouteMissions.cs).

    /// <summary>SCRAP FIELD: a scrap magnet (its pull is a PullFieldComponent; rewritten, it pulls enemies instead).</summary>
    public struct StoryMagnetComponent { public int Index; public float CrushTimer; public StoryMagnetComponent(int index) { Index = index; CrushTimer = 0f; } }

    /// <summary>SCRAP FIELD: the buried relay (jammed until the magnets are yours).</summary>
    public struct StoryBuriedRelayComponent { }

    /// <summary>LANTERN LINE: a lantern post. A rewritten ally led into its ring becomes its light.</summary>
    public struct StoryLanternPostComponent { public int Index; public bool Lit; public StoryLanternPostComponent(int index) { Index = index; Lit = false; } }

    /// <summary>SPLIT SIGNAL: one half of a split relay. Half 0 carries the pair's charge.</summary>
    public struct StorySplitRingComponent
    {
        public int Pair, Half;
        /// <summary>The ally holding this half (-1 = none).</summary>
        public int HolderId;
        public float Charge;
        public bool Locked;
        public StorySplitRingComponent(int pair, int half) { Pair = pair; Half = half; HolderId = -1; Charge = 0f; Locked = false; }
    }

    /// <summary>THE QUIET: a sleeping shape (held by an ActionLock). Noise or a bump wakes it; REWRITE does not.</summary>
    public struct StorySleeperComponent
    {
        public int Group;
        public bool Warden;
        public Color Fill;
        /// <summary>&gt; 0: woken by a neighbor, wakes when it runs out.</summary>
        public float WakeIn;
        public StorySleeperComponent(int group, bool warden, Color fill) { Group = group; Warden = warden; Fill = fill; WakeIn = 0f; }
    }

    /// <summary>THE QUIET: a door warden (asleep or awake): only REWRITE opens its seal.</summary>
    public struct StoryWardenComponent { public int Index; public StoryWardenComponent(int index) { Index = index; } }

    /// <summary>THE QUIET: a sound (shot, death) that has already been made, so it is heard once.</summary>
    public struct StoryHeardComponent { }

    /// <summary>GHOST RELAY: a ghost shape that phases out (unhurtable, dim) on a cycle; REWRITE reaches it anyway.</summary>
    public struct StoryGhostComponent
    {
        public float Timer;
        public bool Phased;
        public Color Fill;
        public StoryGhostComponent(float offset, Color fill) { Timer = offset; Phased = false; Fill = fill; }
    }

    /// <summary>THE KEY: one of the seal's locks (a caster that writes your allies back until you rewrite it).</summary>
    public struct StoryKeyLockComponent { public int Index; public StoryKeyLockComponent(int index) { Index = index; } }

    /// <summary>THE KEY: the seal core.</summary>
    public struct StoryKeyCoreComponent { }
}
