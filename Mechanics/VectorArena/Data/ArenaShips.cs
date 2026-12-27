using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Ships (approved structure 2026-12-12, docs/story-bible-rewrite.md): every ship has REWRITE; each adds one passive
    /// rule and no new buttons, and works with every weapon and ability. Unlocked by rewriting a captured unit in Story
    /// (NEEDLE M6, ECHO M8, ANCHOR M9, TETHER M12) or, for PRISM, by finishing the campaign; a Story unlock is a ship in
    /// the Arcade too, and every ship but VECTOR also has an Arcade challenge (ArenaChallenges).
    /// Save keys are the enum names: never rename one that shipped.
    /// </summary>
    public enum ArenaShip { Vector, Needle, Echo, Anchor, Tether, Prism, Halo }

    /// <summary>One ship: name, its rule in a line, how to unlock it, its colour and its silhouette.</summary>
    public sealed class ArenaShipDefinition
    {
        public ArenaShip Ship { get; init; }
        public string Name { get; init; } = "";
        /// <summary>The rule, short (cards, the loadout).</summary>
        public string Rule { get; init; } = "";
        /// <summary>How to get it (locked cards).</summary>
        public string UnlockHint { get; init; } = "";
        public Color Accent { get; init; } = Color.White;
        /// <summary>
        /// Silhouette, nose up, in a [-1, 1] box (Vector-owned art data: the ship mask and the menu outline are built
        /// from it). VECTOR itself keeps the rounded square it always had.
        /// </summary>
        public Vector2[] Outline { get; init; } = Array.Empty<Vector2>();
        /// <summary>Hidden as LOCKED even when listed (its Story beat is not built yet).</summary>
        public bool Unreleased { get; init; }
        /// <summary>
        /// Motion squash/stretch: share of VECTOR's stretch this hull takes, applied along the direction of travel with the
        /// area kept (rounder or broader hulls take less). VECTOR itself keeps its original screen-axis rectangle stretch.
        /// </summary>
        public float StretchAmount { get; init; } = 1f;
        /// <summary>Unlocked by the Story medal track only (no Arcade challenge, no Story beat).</summary>
        public bool MedalUnlock { get; init; }
    }

    /// <summary>Every number a ship rule uses.</summary>
    public static class ArenaShipTuning
    {
        /// <summary>NEEDLE: one heart less (Arcade 10 -> 8 HP, Story 6 -> 4 at Hull 0).</summary>
        public const float NeedleHealthDelta = -2f;
        /// <summary>ANCHOR: one heart more.</summary>
        public const float AnchorHealthDelta = 2f;
        /// <summary>TETHER: rewritten units at once (Story: the mission's cap + 1).</summary>
        public const int TetherAllyCap = 4;
        /// <summary>TETHER: channels take this share of the time.</summary>
        public const float TetherChannelMultiplier = .7f;
        /// <summary>TETHER: allies last this many times longer (25 s -> 35 s).</summary>
        public const float TetherAllyLifeMultiplier = 1.4f;
        /// <summary>Every ship: score for each graze that counts (no meter unless NEEDLE).</summary>
        public const float GrazeScore = 10f;
        /// <summary>PRISM (REFRACTION): its own weapon damage (every round, beam and blast it fires) is this share.</summary>
        public const float PrismDirectDamage = .8f;
        /// <summary>PRISM: a shot through a rewritten ally becomes a fan of this many shots (the shot itself is the middle one).</summary>
        public const int PrismSplitCount = 3;
        /// <summary>PRISM: radians between the fan's shots.</summary>
        public const float PrismSplitAngle = .3f;
        /// <summary>
        /// PRISM: each fan shot's damage as a share of the shot before the PRISM cut (so 3 x 50% = 150% of a plain shot,
        /// against 80% for a direct one). The lens multiplies the (already cut) shot by PrismSplitDamage / PrismDirectDamage.
        /// </summary>
        public const float PrismSplitDamage = .5f;
        /// <summary>PRISM: the lens is the ally's body plus this much (px), so grazing shots count.</summary>
        public const float PrismLensPad = 4f;
        /// <summary>PRISM: fan shots from a beam or blast (no projectile to copy): speed, life, size.</summary>
        public const float PrismBeamShotSpeed = 470f, PrismBeamShotLifetime = .7f;
        /// <summary>PRISM: how long the flash at the ally lasts.</summary>
        public const float PrismFlashSeconds = .22f;
        /// <summary>PRISM's Arcade challenge counter: kills while this many rewritten allies are alive (ArenaChallenges).</summary>
        public const string PrismChallengeCounter = "allied-kills";
        public const int PrismChallengeAllies = 3;
        /// <summary>The lens's multiplier on the shot that crosses it.</summary>
        public static float PrismLensMultiplier => PrismSplitDamage / PrismDirectDamage;
        /// <summary>HALO (COVER, round 2 medal reward): channels take this many times as long (REWRITE costs more).</summary>
        public const float HaloChannelMultiplier = 1.25f;
        /// <summary>HALO: after an ally takes a hit for it, HALO cannot be hit for this long (one bullet spray breaks one ally, not all).</summary>
        public const float HaloCoverSeconds = .6f;
        /// <summary>HALO: an ally only covers from within this distance of the ship (px, centre to centre); 0 = anywhere.</summary>
        public const float HaloCoverRange = 0f;
        /// <summary>The in-play silhouette's box (the ship's collider is 28 px).</summary>
        public const float DrawSize = 32f;
        /// <summary>
        /// Hull squash/stretch (every ship but VECTOR): spring stiffness and damping (damping under 2 x sqrt(stiffness)
        /// overshoots: a short springy settle after a stop or a turn), and how fast the stretch axis follows the motion
        /// (per second). VECTOR's rectangle keeps its own spring (190 / 15) and screen-axis stretch.
        /// </summary>
        public const float HullStretchStiffness = 240f, HullStretchDamping = 17f, HullStretchTurnRate = 14f;
    }

    public static class ArenaShips
    {
        private static readonly Vector2[] SquareOutline = { new(-.8f, -.8f), new(.8f, -.8f), new(.8f, .8f), new(-.8f, .8f) };

        public static readonly ArenaShipDefinition[] All =
        {
            new ArenaShipDefinition
            {
                Ship = ArenaShip.Vector, Name = "VECTOR", Rule = "The starter. REWRITE, no extra rule.", UnlockHint = "",
                Accent = new Color(225, 237, 255), Outline = SquareOutline,
            },
            new ArenaShipDefinition
            {
                Ship = ArenaShip.Needle, Name = "NEEDLE", Rule = "GRAZE meter: near misses charge a PULSE. One heart less.",
                UnlockHint = "REWRITE IT IN STORY M6", Accent = new Color(120, 232, 255),
                StretchAmount = .8f,
                // A long-nosed dart with swept fins and a split tail (was 0.68 wide by 1.92 tall: read as a stretched sliver next to the others).
                Outline = new[] { new Vector2(0f, -1f), new Vector2(.24f, -.2f), new Vector2(.42f, .48f), new Vector2(.62f, .94f), new Vector2(0f, .66f), new Vector2(-.62f, .94f), new Vector2(-.42f, .48f), new Vector2(-.24f, -.2f) },
            },
            new ArenaShipDefinition
            {
                Ship = ArenaShip.Echo, Name = "ECHO", Rule = "EARNED echoes: 10 kills unhit earn a shooting echo. It takes an ally slot.",
                UnlockHint = "FREE IT IN STORY M8", Accent = new Color(255, 196, 92),
                StretchAmount = .65f,
                // An arrowhead with a deep notch (two wings).
                Outline = new[] { new Vector2(0f, -.95f), new Vector2(.86f, .8f), new Vector2(0f, .36f), new Vector2(-.86f, .8f) },
            },
            new ArenaShipDefinition
            {
                Ship = ArenaShip.Anchor, Name = "ANCHOR", Rule = "WRECKAGE: kills leave hollow wrecks that stop shots. One heart more.",
                UnlockHint = "REWRITE IT IN STORY M9", Accent = new Color(255, 160, 96),
                StretchAmount = .45f,
                // A broad, flat-nosed shield.
                Outline = new[] { new Vector2(-.5f, -.86f), new Vector2(.5f, -.86f), new Vector2(.96f, -.12f), new Vector2(.62f, .86f), new Vector2(-.62f, .86f), new Vector2(-.96f, -.12f) },
            },
            new ArenaShipDefinition
            {
                Ship = ArenaShip.Tether, Name = "TETHER", Rule = "REWRITE specialist: 4 allies, faster channel, allies last longer.",
                UnlockHint = "REWRITE IT IN STORY M12", Accent = new Color(150, 240, 150),
                StretchAmount = .5f,
                // A four-point star (the threads it holds).
                Outline = new[] { new Vector2(0f, -.96f), new Vector2(.26f, -.26f), new Vector2(.96f, 0f), new Vector2(.26f, .26f), new Vector2(0f, .96f), new Vector2(-.26f, .26f), new Vector2(-.96f, 0f), new Vector2(-.26f, -.26f) },
            },
            new ArenaShipDefinition
            {
                Ship = ArenaShip.Prism, Name = "PRISM", Rule = "REFRACTION: shots through your allies split in 3. Direct shots deal 20% less.",
                UnlockHint = "FINISH THE STORY", Accent = new Color(206, 178, 255),
                StretchAmount = .6f,
                // A cut gem, point up: a wide girdle over a short base (was 1.32 wide by 1.88 tall: looked pulled upward).
                Outline = new[] { new Vector2(0f, -.92f), new Vector2(.94f, -.08f), new Vector2(.56f, .78f), new Vector2(-.56f, .78f), new Vector2(-.94f, -.08f) },
            },
            new ArenaShipDefinition
            {
                Ship = ArenaShip.Halo, Name = "HALO", Rule = "COVER: a hit breaks your oldest ally instead. Channels take longer.",
                UnlockHint = "EARN 16 STORY MEDALS", Accent = new Color(255, 150, 190), MedalUnlock = true,
                StretchAmount = .55f,
                // A thick crescent bowed toward the nose (the ring it keeps its allies in).
                Outline = Crescent(),
            },
        };

        /// <summary>HALO's silhouette: an arc 1.0 out and .5 in around a point low in the box, 210 degrees wide.</summary>
        private static Vector2[] Crescent()
        {
            const int steps = 10;
            var center = new Vector2(0f, .34f);
            var points = new Vector2[steps * 2 + 2];
            for (int i = 0; i <= steps; i++)
            {
                float a = MathHelper.ToRadians(165f + 210f * i / steps); // 165..375 degrees: over the top
                points[i] = center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * .98f;
                points[steps * 2 + 1 - i] = center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * .5f;
            }
            return points;
        }

        public static int Count => All.Length;

        public static ArenaShipDefinition Get(ArenaShip ship) => All.FirstOrDefault(d => d.Ship == ship) ?? All[0];

        /// <summary>The ship the player flies in this world (VECTOR when none is set).</summary>
        public static ArenaShip Of(World world)
        {
            foreach (var player in world.Query<PlayerComponent, ArenaShipComponent>())
                return world.GetComponent<ArenaShipComponent>(player).Ship;
            return ArenaShip.Vector;
        }

        public static bool Is(World world, ArenaShip ship) => Of(world) == ship;

        /// <summary>Max health change for a ship (added after the mode's own hull rule; never below one heart).</summary>
        public static float HealthDelta(ArenaShip ship) => ship switch
        {
            ArenaShip.Needle => ArenaShipTuning.NeedleHealthDelta,
            ArenaShip.Anchor => ArenaShipTuning.AnchorHealthDelta,
            _ => 0f,
        };

        /// <summary>
        /// Puts <paramref name="ship"/> on the player: the component every rule reads, and its health change on top of the
        /// max health already set (full health). Call it after the mode set the base hull.
        /// </summary>
        public static void Apply(World world, Entity player, ArenaShip ship)
        {
            world.AddComponent(player, new ArenaShipComponent(ship));
            if (world.TryGetComponent<ArenaVisualComponent>(player, out var visual)) { visual.FillColor = ArenaShipColors.Hull(ship); world.AddComponent(player, visual); } // medal colors
            if (!world.TryGetComponent<StatsComponent>(player, out var stats)) return;
            float delta = HealthDelta(ship);
            if (delta == 0f) return;
            stats.MaxHealth = Math.Max(2f, stats.MaxHealth + delta);
            stats.Health = stats.MaxHealth;
            world.AddComponent(player, stats);
        }
    }
}
