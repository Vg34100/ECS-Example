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
    /// (NEEDLE M6, ECHO M8, ANCHOR M9, TETHER M12); a Story unlock is a ship in the Arcade too. PRISM is not shown yet.
    /// Save keys are the enum names: never rename one that shipped.
    /// </summary>
    public enum ArenaShip { Vector, Needle, Echo, Anchor, Tether }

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
        /// <summary>The in-play silhouette's box (the ship's collider is 28 px).</summary>
        public const float DrawSize = 32f;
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
                // A long dart with a split tail.
                Outline = new[] { new Vector2(0f, -1f), new Vector2(.34f, .5f), new Vector2(.2f, .92f), new Vector2(0f, .6f), new Vector2(-.2f, .92f), new Vector2(-.34f, .5f) },
            },
            new ArenaShipDefinition
            {
                Ship = ArenaShip.Echo, Name = "ECHO", Rule = "EARNED echoes: 10 kills unhit earn a shooting echo. It takes an ally slot.",
                UnlockHint = "FREE IT IN STORY M8", Accent = new Color(255, 196, 92),
                // An arrowhead with a deep notch (two wings).
                Outline = new[] { new Vector2(0f, -.95f), new Vector2(.86f, .8f), new Vector2(0f, .36f), new Vector2(-.86f, .8f) },
            },
            new ArenaShipDefinition
            {
                Ship = ArenaShip.Anchor, Name = "ANCHOR", Rule = "WRECKAGE: kills leave hollow wrecks that stop shots. One heart more.",
                UnlockHint = "REWRITE IT IN STORY M9", Accent = new Color(255, 160, 96),
                // A broad, flat-nosed shield.
                Outline = new[] { new Vector2(-.5f, -.86f), new Vector2(.5f, -.86f), new Vector2(.96f, -.12f), new Vector2(.62f, .86f), new Vector2(-.62f, .86f), new Vector2(-.96f, -.12f) },
            },
            new ArenaShipDefinition
            {
                Ship = ArenaShip.Tether, Name = "TETHER", Rule = "REWRITE specialist: 4 allies, faster channel, allies last longer.",
                UnlockHint = "REWRITE IT IN STORY M12", Accent = new Color(150, 240, 150), Unreleased = true,
                // A four-point star (the threads it holds).
                Outline = new[] { new Vector2(0f, -.96f), new Vector2(.26f, -.26f), new Vector2(.96f, 0f), new Vector2(.26f, .26f), new Vector2(0f, .96f), new Vector2(-.26f, .26f), new Vector2(-.96f, 0f), new Vector2(-.26f, -.26f) },
            },
        };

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
            if (!world.TryGetComponent<StatsComponent>(player, out var stats)) return;
            float delta = HealthDelta(ship);
            if (delta == 0f) return;
            stats.MaxHealth = Math.Max(2f, stats.MaxHealth + delta);
            stats.Health = stats.MaxHealth;
            world.AddComponent(player, stats);
        }
    }
}
