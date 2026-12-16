using Microsoft.Xna.Framework;

using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Components
{
    public enum DigPocketKind
    {
        /// <summary>A gem core and gold ring sealed in hard rock (slow to open).</summary>
        HardShell,
        /// <summary>The vein is the thin ceiling of a chamber with air above it: mine it and the rest comes down.</summary>
        ThinCeiling,
        /// <summary>An open chamber with a vein in its wall and something living on it (grub, mimic, fire bat...).</summary>
        Guarded,
        /// <summary>A chamber with a vein and a nest heart that keeps spawning until destroyed.</summary>
        Nest,
    }

    /// <summary>
    /// An ore pocket worth a detour (one entity per pocket, from DigPocketPlanner): where it is, its kind, what it was
    /// worth when made and how much ore is still in it (DigPocketSystem recounts now and then). The glint
    /// (DigGlowRenderSystem) reads from a distance until it is mined out.
    /// </summary>
    public struct DigOrePocketComponent
    {
        public Vector2 Center;
        public int Radius;
        public DigPocketKind Kind;
        public int Value;
        public int OreCells;
        public int OreCellsLeft;
        public float RecountTimer;
        public bool Gem;
        /// <summary>Gold its ore is worth now (recounted with OreCellsLeft; the hint and callout show it) and the first
        /// recount of it (the pocket's full worth as the map really is).</summary>
        public int ValueLeft;
        public int ValueStart;

        public bool MinedOut => OreCellsLeft <= OreCells / 6;
    }

    /// <summary>TOPSOIL ORE GRUB: sleeps on a pocket; digging near it (or touching it) wakes it, it hop-lunges at you while you stay near its home, then curls up again.</summary>
    public struct DigGrubComponent
    {
        public Vector2 Home;
        public bool Awake;
        public float HopTimer;
        public float CalmTimer;
        public Vector2 Velocity;
        public Vector2 Remainder;
        public bool Grounded;
        /// <summary>The way it faces (-1/1): set when a hop starts, kept while it lands and waits (0 = right).</summary>
        public int Facing;
    }

    public enum DigThiefState { Wander, Chase, Flee }

    /// <summary>TOPSOIL PILFERER: walks the floor; spots a miner with gold, runs in, steals a share, flees and digs out with it. Kill it to get the gold back.</summary>
    public struct DigThiefComponent
    {
        public DigThiefState State;
        public int Stolen;
        public float FleeTimer;
        /// <summary>After a wall or ledge turned it round, it keeps the new way this long.</summary>
        public float TurnLock;
        public DigCrawlerComponent Walk;
        /// <summary>Route over the terrain (chase and flee; 2026-12-15): climbs tunnel walls, drops down shafts, goes round the miner.</summary>
        public ECS_Base.Mechanics.PixelTerrain.Systems.PixelNavAgent Nav;
        /// <summary>Seconds the chase has had no route to the miner (gives up after <c>DigReasonsRules.ThiefLoseRoute</c>).</summary>
        public float NoRoute;
        /// <summary>Seconds it has been cornered while fleeing (no way farther from the miner).</summary>
        public float Cornered;
        /// <summary>x where it last moved the way it faces: it turns only after going DigCritterAiRules.RouteTurnDistance px back.</summary>
        public float FacingAnchor;
    }

    /// <summary>TOPSOIL DROP TICK: clings to a ceiling; a miner passing under makes it drop, then it hops after them.</summary>
    public struct DigTickComponent
    {
        public bool Dropped;
        public float HopTimer;
        public Vector2 Velocity;
        public Vector2 Remainder;
        public bool Grounded;
        /// <summary>The way it faces once dropped (-1/1): set when a hop starts (0 = right).</summary>
        public int Facing;
    }

    /// <summary>CAVERNS ORE MIMIC: looks like a gold vein; touch it or hit it and it bites, chases a while, then sits still again (pays gold when killed).</summary>
    public struct DigMimicComponent
    {
        public bool Awake;
        public float AwakeTimer;
        public float HopTimer;
        public Vector2 Velocity;
        public Vector2 Remainder;
        public bool Grounded;
        public float LastHealth;
        /// <summary>Bite / contact damage when awake (0 = 1, the classic bite; threat:new caverns mimics bite for 2).</summary>
        public float Bite;
    }

    /// <summary>CAVERNS SPITTER: keeps its distance on the floor and lobs burning globs in an arc.</summary>
    public struct DigSpitterComponent
    {
        public float ShotTimer;
        public float Windup;
        public DigCrawlerComponent Walk;
        /// <summary>Its range choice: -1 backing off, 1 closing in, 0 holding (facing the miner). Changes at most every
        /// DigCritterAiRules.SpitterCommit s (<see cref="ModeTimer"/>) and only past a dead band.</summary>
        public int Mode;
        public float ModeTimer;
        /// <summary>Backing off, a ledge or wall stopped it with the miner on this side (-1/1; 0 = not cornered): it faces them and stands.</summary>
        public int CorneredSide;
    }

    /// <summary>A spitter's glob in flight (a PixelProjectileComponent carries the motion).</summary>
    public struct DigGlobComponent
    {
        public float Damage;
    }

    public enum DigMoleState
    {
        /// <summary>Not placed yet: the first step buries it if it starts in rock, else it starts on the surface.</summary>
        Start,
        /// <summary>In the rock, hidden; rests, then listens for a miner in reach.</summary>
        Buried,
        /// <summary>Tunnelling along a route through rock (never through open air), carving a narrow tunnel and shedding dirt.</summary>
        Burrowing,
        /// <summary>At the rock over the miner: hollows it so the slab under it loses its hold.</summary>
        Hollowing,
        /// <summary>Digging toward the miner until it breaks out into the air.</summary>
        Surfacing,
        /// <summary>Out in the open: falls with gravity, walks the floor, bites on contact, can be hit.</summary>
        Exposed,
        /// <summary>Digging itself back down into the floor under it.</summary>
        Diving,
    }

    /// <summary>
    /// CAVERNS MOLE: lives inside the rock. Buried it is hidden; it tunnels (on a route through solid rock only) to the
    /// rock over a miner and hollows it so the slab under it comes down, then breaks out and drops into the room, walks
    /// and bites for a few seconds, and digs back down into the floor. Numbers in DigReasonsRules.Mole*.
    /// </summary>
    public struct DigMoleComponent
    {
        public DigMoleState State;
        /// <summary>Where the current dig is headed (the hollow spot, or the miner when surfacing).</summary>
        public Vector2 Target;
        /// <summary>The planned route through rock (centre points), and the next point on it.</summary>
        public Vector2[] Route;
        public int RouteIndex;
        /// <summary>The route ends under the ceiling over the miner (hollow it), or just in rock near them (surface straight away).</summary>
        public bool HollowAtEnd;
        public float RestTimer;
        public float DigTimer;
        public float RumbleTimer;
        public float StateTimer;
        public Vector2 Remainder;
        public Vector2 Velocity;
        public int Facing;
        public bool Grounded;
        /// <summary>Seconds before it may turn again (open floor).</summary>
        public float TurnLock;
        /// <summary>Breach tell: seconds it has sat at the point it will break out (<see cref="BreachAt"/>, along <see cref="BreachDir"/>).</summary>
        public float BreachTimer;
        public Vector2 BreachAt;
        public Vector2 BreachDir;
        /// <summary>Recent centres while buried (the crack trail; DigCritterAiRules.MoleTrail*), newest at <see cref="TrailHead"/>.</summary>
        public Vector2[] Trail;
        public int TrailHead;
        public int TrailCount;
        public float TrailTimer;

        /// <summary>Under the rock: no contact damage, not drawn as a body (the painter shows the churned dirt instead).</summary>
        public bool IsBuried => State == DigMoleState.Buried || State == DigMoleState.Burrowing || State == DigMoleState.Hollowing || State == DigMoleState.Surfacing;
        /// <summary>Busy digging toward the miner (the clarity telegraph).</summary>
        public bool Digging => State == DigMoleState.Burrowing || State == DigMoleState.Hollowing || State == DigMoleState.Surfacing;
    }

    public enum DigFireBatState { Perch, Stalk, Windup, Dive, Recover }

    /// <summary>DEEP FIRE BAT: stalks at range, flares up (tell), then dives in a straight line; a hit burns for 2.</summary>
    public struct DigFireBatComponent
    {
        public DigFireBatState State;
        public float Timer;
        public Vector2 Home;
        public Vector2 DiveDirection;
        public Vector2 Remainder;
        public float Orbit;
        public bool HitThisDive;
        /// <summary>Dive damage (0 = DigReasonsRules.FireBatDamage; threat:new deep bats burn for 3).</summary>
        public float Damage;
    }

    /// <summary>DEEP LISTENER WORM: lies still in the rock until it hears digging (drill loud, pickaxe quiet, bombs very loud), then tunnels to the sound.</summary>
    public struct DigWormComponent
    {
        public Vector2 Heading;
        public Vector2 Remainder;
        public Vector2 LastHeard;
        public float Interest;
        /// <summary>Hears a sound within its reach x this (0 = 1; threat:new worms hear further).</summary>
        public float Hearing;
        public float RumbleTimer;
        /// <summary>Recent head positions (the body is drawn along them).</summary>
        public Vector2[] Trail;
        public int TrailHead;
        public float TrailTimer;
    }

    /// <summary>DEEP MAGMA SLUG: crawls slowly and leaves burning slime that hurts for a few seconds.</summary>
    public struct DigSlugComponent
    {
        public float TrailTimer;
        public DigCrawlerComponent Walk;
    }

    /// <summary>A burning patch (slug slime): hurts the player on touch until it fades.</summary>
    public struct DigHazardSpotComponent
    {
        public float Age;
        public float Lifetime;
        public float Damage;
        public string Cause;
    }

    public enum DigTremorPhase { Calm, Warning, Falling }

    /// <summary>
    /// Per-level tremor state (on the level entity, DigTremorPressure): calm until the start time, a warning, then
    /// rock drops from ceilings near the player, each cracked and trickling first, heavier as time goes on.
    /// </summary>
    public struct DigTremorComponent
    {
        public DigTremorPhase Phase;
        /// <summary>Level time the warning starts (scenario tremor:N; float.MaxValue = off).</summary>
        public float StartAt;
        public float SinceStart;
        public float NextDrop;
        public int[] PendingCells;
        public float PendingTimer;
        public Vector2 PendingAt;
        public int Drops;
        public float RumbleTimer;

        // ---- styles A/B/C (2026-12-15, DigTremorRules; CLASSIC uses only the fields above) ----
        public DigTremorStyle Style;
        /// <summary>Drops cracking now, each with its own release timer (A/B/C).</summary>
        public System.Collections.Generic.List<DigTremorDrop> Queue;
        /// <summary>Clusters (A) or failures (B) started so far.</summary>
        public int Events;
        /// <summary>B: where the player has been (breadcrumbs), newest last.</summary>
        public System.Collections.Generic.List<Vector2> Trail;
        public float TrailTimer;
        /// <summary>C: the front line. Positions are distances along <see cref="FrontAxis"/> from <see cref="FrontLift"/>
        /// (negative = before the lift); everything with a smaller value is behind the front.</summary>
        public bool FrontReady;
        public Vector2 FrontAxis;
        public Vector2 FrontLift;
        public float FrontAt;
        public float FrontShakeTimer;

        // ---- D CAVE-IN (DigCaveInRules; uses the C front fields above too) ----
        /// <summary>Along value up to which the band behind the front has been filled in.</summary>
        public float FillAt;
        /// <summary>Front start distance behind the player (0 = <see cref="DigCaveInRules.CaveStartGap"/>; footage key frontgap:N).</summary>
        public float FrontGap;
        /// <summary>Current front speed (px/s), for the HUD.</summary>
        public float FrontSpeed;
        public float PourTimer;
        public int Pours;
        public int CellsFilled;
        public float BuriedTimer;
        /// <summary>B failures in D run on their own clock.</summary>
        public float NextFailure;
        /// <summary>Footage (failevery:N): seconds between D's failures (0 = <see cref="DigTremorRules.FailInterval"/> x the D scale).</summary>
        public float FailEvery;
    }

    /// <summary>One queued tremor drop: cracking and trickling until <see cref="Timer"/> runs out, then detached as rubble.</summary>
    public sealed class DigTremorDrop
    {
        public int[] Cells;
        public Vector2 At;
        public float Timer;
        /// <summary>Total warning (for the trickle's progress).</summary>
        public float Warning;
        public string Kind;
    }

    /// <summary>
    /// The shift's "reasons" switches for this level (on the level entity): HEAVY POCKETS (hook 3) on/off. Set from
    /// the session preference when the level is built; F8 (dev) flips it.
    /// </summary>
    public struct DigReasonsSwitchComponent
    {
        public bool HeavyPockets;
    }
}
