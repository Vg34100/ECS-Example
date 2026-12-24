using ECS_Base.Mechanics.GardenCrew.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Components
{
    public enum GardenScreen { Title, Playing, Paused, Settings, Controls, NestPanel, DaySummary, Win, Map }

    /// <summary>The screen the game is on (one per world).</summary>
    public struct GardenFlowComponent
    {
        public GardenScreen Screen;
        /// <summary>Where Settings / Controls go back to.</summary>
        public GardenScreen ReturnTo;
        public float ScreenTime;
        /// <summary>Nest panel row (helper kind).</summary>
        public int PanelRow;
    }

    /// <summary>The player character (also has the shared squad leader).</summary>
    public struct KeeperComponent
    {
        public float HurtFlash;
        public bool KnockedOut;
        /// <summary>Cursor from the mouse (true) or placed ahead of the keeper (false).</summary>
        public bool MouseCursor;
        public float WalkCycle;
    }

    /// <summary>A helper waiting in the ground (cocoon, dormant stone, leaf bud). Pull it to recruit it.</summary>
    public struct CocoonComponent
    {
        public HelperKind Kind;
        public float Age;
        /// <summary>Wild ones in the garden (first discovery of a type) vs hatched at the nest.</summary>
        public bool Wild;
        public CocoonComponent(HelperKind kind, bool wild) { Kind = kind; Age = 0f; Wild = wild; }
    }

    public enum LootShape { Seed, Berry, Acorn, Carcass, Twig, Pollen, Spore, Nozzle }

    /// <summary>Food loot: hatches <see cref="Value"/> cocoons at the nest.</summary>
    public struct LootComponent
    {
        public int Value;
        public LootShape Shape;
        public CreatureKind FromCreature;
        public LootComponent(int value, LootShape shape) { Value = value; Shape = shape; FromCreature = CreatureKind.Mite; }
    }

    /// <summary>A treasure or dial piece (with a shared carryable).</summary>
    public struct TreasureComponent
    {
        public int TreasureId;
        public TreasureComponent(int id) { TreasureId = id; }
    }

    /// <summary>The nest at camp (shared squad destination).</summary>
    public struct NestComponent { public float Pulse; }

    /// <summary>The broken sundial at camp (shows the pieces brought home).</summary>
    public struct SundialComponent { }

    public enum GardenFlag
    {
        BridgeBuilt = 0,
        RockGateCrackBroken = 1,
        ShedWallBroken = 2,
        NookWallBroken = 3,
        DialRoomWallBroken = 4,
        BossDefeated = 5,
        Lantern0 = 8, Lantern1 = 9, Lantern2 = 10, Lantern3 = 11, Lantern4 = 12,
        SeenRockery = 16, SeenShed = 17, SeenSouthBank = 18,
        /// <summary>The nest was explained (the first day it held helpers).</summary>
        NestTaught = 24,
        /// <summary>Fairy loot (pollen, spores) was explained.</summary>
        PollenTaught = 25,
        /// <summary>Lab scenario only (never in the garden).</summary>
        LabWall = 40, LabPuddle = 41, LabBuried = 42,
        // Round 4 landmarks.
        FallenStemBroken = 26, LatticeBroken = 27, RootKnotBroken = 28, HoseBuilt = 29,
        Lantern5 = 30, Lantern6 = 31, Lantern7 = 32,
        SeenFlowerBed = 33, SeenUnderDeck = 34, SeenCompost = 35, SeenOldTree = 36,
    }

    /// <summary>A cracked wall (shared Break site + ground blocker). <see cref="Flag"/> remembers it broken.</summary>
    public struct BreakWallComponent
    {
        public GardenFlag Flag;
        public Vector3 Size;
        public float Shake;
        public BreakWallComponent(GardenFlag flag, Vector3 size) { Flag = flag; Size = size; Shake = 0f; }
    }

    /// <summary>A gate held open by a pressure plate (shared Press site <see cref="PlateId"/>).</summary>
    public struct PlateGateComponent
    {
        public int PlateId;
        public Vector3 Size;
        /// <summary>0 = closed, 1 = fully open (animated).</summary>
        public float Open;
    }

    /// <summary>The stream crossing (shared Build site); planks show as they arrive.</summary>
    public struct BridgeComponent
    {
        public int GapBlockerId;
        public Vector3 Span;
    }

    /// <summary>A lantern flower (shared Light site). Lit lanterns light the ground round them.</summary>
    public struct LanternComponent
    {
        public GardenFlag Flag;
        public bool Lit;
        public float Glow;
    }

    /// <summary>Ground without light: loot can't be carried through it, gloom moths live here.</summary>
    public struct DarkZoneComponent
    {
        public Vector2 Min, Max;
        public readonly bool Contains(Vector3 p) => p.X >= Min.X && p.X <= Max.X && p.Z >= Min.Y && p.Z <= Max.Y;
    }

    /// <summary>A permanent light circle (skylight) inside a dark zone.</summary>
    public struct LightPoolComponent { public float Radius; }

    /// <summary>Visual block: hedge, fence, rock, stream water. Pure look (walls also carry a ground blocker).</summary>
    public struct SceneryComponent
    {
        public SceneryLook Look;
        public Vector3 Size;
        public Color Color;
    }

    public enum SceneryLook { Hedge, Fence, Rock, Water, Pot, Path, Patch, Shed, Crate, Boundary, Stem, Lattice, Trunk, Post }

    /// <summary>A creature of GARDEN CREW (look + drop). Behavior comes from shared Creatures3D components.</summary>
    public struct GardenCreatureComponent
    {
        public CreatureKind Kind;
        public float HurtFlash;
        public float LastHealth;
        public bool Dead;
        public float DeadTime;
        public GardenCreatureComponent(CreatureKind kind) { Kind = kind; HurtFlash = 0f; LastHealth = -1f; Dead = false; DeadTime = 0f; }
    }

    /// <summary>A puddle (shared Break site needing Soak + ground blocker): soaked up, it dries and the way opens.</summary>
    public struct PuddleComponent
    {
        public float Radius;
        public GardenFlag Flag;
        public PuddleComponent(float radius, GardenFlag flag) { Radius = radius; Flag = flag; }
    }

    /// <summary>Something buried (shared Break site needing Dig): dug up, it pops out as loot or a treasure.</summary>
    public struct BuriedComponent
    {
        /// <summary>Treasure id to dig up (-1 = food loot of <see cref="LootValue"/>).</summary>
        public int TreasureId;
        public int LootValue;
        public GardenFlag Flag;
    }

    /// <summary>Marked on the map by a leaf scout that walked past it.</summary>
    public struct MapMarkComponent { }

    /// <summary>A walkable deck that opens when a build site gets its deliveries (the twig bridge, the hose) or a wall breaks (the roots).</summary>
    public struct DeckOpenerComponent
    {
        public string Deck;
        public GardenFlag Flag;
        public string Banner;
        public string Body;
    }

    /// <summary>The garden sprinkler: sprays on a timer (shared <c>Hazard3D</c> cycle), knocks light helpers away; a valve plate turns it off.</summary>
    public struct SprinklerComponent
    {
        public float Radius;
        /// <summary>Press site that shuts the water off while held (-1 = none).</summary>
        public int ValveId;
        public float Spin;
    }

    /// <summary>A named area: entering it shows its title once.</summary>
    public struct AreaComponent
    {
        public GardenArea Area;
        public Vector2 Min, Max;
        public readonly bool Contains(Vector3 p) => p.X >= Min.X && p.X <= Max.X && p.Z >= Min.Y && p.Z <= Max.Y;
    }

    /// <summary>A model on display (footage lineup only): drawn by the renderer, no gameplay.</summary>
    public struct GardenShowcaseComponent
    {
        public string Group;
        public float Yaw;
        public float Scale;
        /// <summary>Walk in place (legs and wings move).</summary>
        public bool Walk;
        /// <summary>Centered models (loot, the moth) hover at this height above the ground.</summary>
        public float Lift;
    }
}
