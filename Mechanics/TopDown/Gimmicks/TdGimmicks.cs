using System.Collections.Generic;
using ECS_Base.Mechanics.BodyWeight.Data;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Gimmicks
{
    /// <summary>
    /// The three main-verb prototypes (round 2). None is wired into progression: a scenario key (gimmick:name) or the
    /// dev key F5 turns one on, and each has its own test area (g-swap, g-heft, g-bind).
    /// </summary>
    public enum TdGimmick : byte { None, Swap, Heft, Bind }

    /// <summary>Names, pitches and numbers of the gimmicks (one place to tune).</summary>
    public static class TdGimmickInfo
    {
        public static readonly TdGimmick[] All = { TdGimmick.Swap, TdGimmick.Heft, TdGimmick.Bind };

        public static string Name(TdGimmick g) => g switch
        {
            TdGimmick.Swap => "SWAP",
            TdGimmick.Heft => "HEFT",
            TdGimmick.Bind => "BIND",
            _ => "NONE",
        };

        public static string Area(TdGimmick g) => g switch
        {
            TdGimmick.Swap => "g-swap",
            TdGimmick.Heft => "g-heft",
            TdGimmick.Bind => "g-bind",
            _ => null,
        };

        public static TdGimmick Parse(string text) => (text ?? "").ToLowerInvariant() switch
        {
            "swap" => TdGimmick.Swap,
            "heft" or "weight" or "stone" => TdGimmick.Heft,
            "bind" or "vine" => TdGimmick.Bind,
            _ => TdGimmick.None,
        };

        /// <summary>Round 3: the gimmicks are dungeon tools. Save id ("heft") and item name ("HEFT CHARM").</summary>
        public static string ToolId(TdGimmick g) => g switch { TdGimmick.Swap => "swap", TdGimmick.Heft => "heft", TdGimmick.Bind => "bind", _ => null };

        public static TdGimmick FromTool(string id) => id switch { "swap" => TdGimmick.Swap, "heft" => TdGimmick.Heft, "bind" => TdGimmick.Bind, _ => TdGimmick.None };

        public static string ToolName(TdGimmick g) => g switch
        {
            TdGimmick.Swap => "SWAP STAFF",
            TdGimmick.Heft => "HEFT CHARM",
            TdGimmick.Bind => "BIND VINE",
            _ => "",
        };

        /// <summary>One-line pitch (shown on the test area's first sign and in the report).</summary>
        public static string Pitch(TdGimmick g) => g switch
        {
            TdGimmick.Swap => "Throw a swap seed: you trade places with whatever it hits. Totems carry you over gaps and hold plates down; enemies end up where you stood, back turned.",
            TdGimmick.Heft => "Switch between FEATHER and STONE. Feather is quick and rides the wind over pits. Stone is slow, walks the riverbed, holds heavy plates, pushes boulders and shrugs off hits.",
            TdGimmick.Bind => "Tie a vine between two things. The lighter end is pulled to the heavier one: two posts make a bridge, a crate slides to a post, two enemies slam together.",
            _ => "",
        };

        // SWAP
        public const float SwapRange = 112f, SwapSpeed = 330f, SwapCooldown = 0.45f, SwapDaze = 0.9f;
        // HEFT
        public const float HeftCooldown = 0.25f, CrumbleSeconds = 0.3f, PushSeconds = 0.22f, WindLiftForce = 60f;
        public static readonly WeightProfile Feather = new WeightProfile(speed: 1.1f, knockback: 1.3f, wind: 1f, heavy: false);
        public static readonly WeightProfile Stone = new WeightProfile(speed: 0.55f, knockback: 0f, wind: 0f, heavy: true);
        public const float StoneGuardBreakStun = 1.2f;
        // BIND
        public const float BindRange = 128f, BindSpeed = 330f, BindCooldown = 0.3f, BindPendingSeconds = 6f, PullSpeed = 250f,
            SlamDamage = 1f, SlamStun = 2f, YankStun = 2.2f;
        public const float PropSlideSpeed = 220f;
    }

    /// <summary>One end of a vine.</summary>
    public struct TdBindEnd
    {
        public enum Kinds : byte { None, Post, Prop, Enemy, Hero }
        public Kinds Kind;
        public Point Tile;
        public int EntityId;
        public bool IsSet => Kind != Kinds.None;
    }

    /// <summary>A vine bridge laid over pits / water between two posts (tiles to restore when it goes).</summary>
    public sealed class TdVineBridge
    {
        public Vector2 A, B;
        public readonly Dictionary<Point, char> Under = new Dictionary<Point, char>();
    }

    /// <summary>A vine drawn for a moment (thrown, pulling).</summary>
    public struct TdVineFlash
    {
        public Vector2 A, B;
        public float Age, Life;
    }

    /// <summary>Per-session gimmick state (no entities).</summary>
    public sealed class TdGimmickState
    {
        public TdGimmick Active;
        /// <summary>F5 picked the gimmick by hand: the equipped tool no longer overrides it (dev only).</summary>
        public bool DevOverride;
        public float Cooldown;
        // BIND
        public TdBindEnd Pending;
        public float PendingTime;
        public TdVineBridge Bridge;
        public readonly List<TdVineFlash> Flashes = new List<TdVineFlash>();
        // HEFT
        public float CrumbleTime;
        public float PushTime;
        public Point PushTile;
        public Vector2 Wind;
        // props: the tile under each prop
        public readonly Dictionary<Point, char> PropUnder = new Dictionary<Point, char>();
        /// <summary>Where each prop started (a totem lost in a pit comes back there).</summary>
        public readonly Dictionary<int, Point> PropHome = new Dictionary<int, Point>();

        public void ResetArea()
        {
            Pending = default;
            PendingTime = 0f;
            Bridge = null;
            Flashes.Clear();
            CrumbleTime = PushTime = 0f;
            PropUnder.Clear();
            PropHome.Clear();
            Wind = Vector2.Zero;
        }
    }
}
