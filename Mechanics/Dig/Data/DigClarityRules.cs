using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>One first-sighting callout: the name tag and its 4-6 word job ("{0}" in the job = the pocket's value).</summary>
    public readonly struct DigCallout
    {
        public readonly string Key;
        public readonly string Name;
        public readonly string Job;
        public readonly Color Color;

        public DigCallout(string key, string name, string job, Color color)
        {
            Key = key;
            Name = name;
            Job = job;
            Color = color;
        }

        public string JobFor(int value) => Job.Contains("{0}") ? string.Format(Job, DigClarityRules.Estimate(value)) : Job;
    }

    /// <summary>How a reasons-to-dig enemy is drawn: pixel scale of its mask (Scale2x-smoothed at 2), whether it gets a
    /// drawn outline (none do since 2026-12-15: the miner has none, so creatures read by value contrast, the wind-up glow
    /// and the hurt flash), and which point of its collider the bigger sprite stays pinned to.</summary>
    public readonly struct DigCritterLook
    {
        public enum Pin { Bottom, Center, Top }

        public readonly int Scale;
        public readonly bool Outline;
        public readonly Pin Anchor;

        public DigCritterLook(int scale, bool outline, Pin anchor)
        {
            Scale = scale;
            Outline = outline;
            Anchor = anchor;
        }
    }

    /// <summary>
    /// The clarity pass in one table (2026-12-13): what each enemy / pocket is called and does on first sight, how
    /// big the enemies are drawn, the pocket hint range, pickup popups, the haul ticker, the tremor countdown and the
    /// first (bigger, never-on-you) tremor drop. Presentation numbers only, except the first-drop size.
    /// </summary>
    public static class DigClarityRules
    {
        // ---------------- callouts ----------------
        public static readonly Color Danger = new Color(255, 112, 88);
        public static readonly Color Thief = new Color(255, 196, 64);
        public static readonly Color Gem = new Color(255, 120, 196);
        public static readonly Color Vein = new Color(255, 206, 90);

        private static readonly Dictionary<string, DigCallout> Table = new Dictionary<string, DigCallout>
        {
            // TOPSOIL
            [Key(DigEnemyKind.Grub)] = new DigCallout(Key(DigEnemyKind.Grub), "ORE GRUB", "GUARDS ORE, BITES IF WOKEN", Danger),
            [Key(DigEnemyKind.Thief)] = new DigCallout(Key(DigEnemyKind.Thief), "PILFERER", "STEALS GOLD, KILL TO RECOVER", Thief),
            [Key(DigEnemyKind.Tick)] = new DigCallout(Key(DigEnemyKind.Tick), "DROP TICK", "DROPS ON YOU FROM ABOVE", Danger),
            // CAVERNS
            [Key(DigEnemyKind.Mimic)] = new DigCallout(Key(DigEnemyKind.Mimic), "ORE MIMIC", "FAKE GOLD, BITES, PAYS 18", Thief),
            [Key(DigEnemyKind.Spitter)] = new DigCallout(Key(DigEnemyKind.Spitter), "SPITTER", "LOBS ACID FROM RANGE", Danger),
            [Key(DigEnemyKind.Mole)] = new DigCallout(Key(DigEnemyKind.Mole), "MOLE", "DIGS THE CEILING DOWN ON YOU", Danger),
            // DEEP
            [Key(DigEnemyKind.FireBat)] = new DigCallout(Key(DigEnemyKind.FireBat), "FIRE BAT", "FLARES UP, THEN DIVES", Danger),
            [Key(DigEnemyKind.Worm)] = new DigCallout(Key(DigEnemyKind.Worm), "LISTENER WORM", "HUNTS NOISE, DRILL IS LOUD", Danger),
            [Key(DigEnemyKind.Slug)] = new DigCallout(Key(DigEnemyKind.Slug), "MAGMA SLUG", "LEAVES BURNING SLIME", Danger),
            [Key(DigEnemyKind.NestHeart)] = new DigCallout(Key(DigEnemyKind.NestHeart), "NEST HEART", "SPAWNS UNTIL YOU BREAK IT", Danger),
            // POCKETS
            [Key(DigPocketKind.HardShell)] = new DigCallout(Key(DigPocketKind.HardShell), "GEM CORE", "HARD ROCK SHELL, {0}", Gem),
            [Key(DigPocketKind.ThinCeiling)] = new DigCallout(Key(DigPocketKind.ThinCeiling), "LOOSE VEIN", "THE CEILING FALLS, {0}", Vein),
            [Key(DigPocketKind.Guarded)] = new DigCallout(Key(DigPocketKind.Guarded), "GUARDED VEIN", "SOMETHING LIVES HERE, {0}", Vein),
            [Key(DigPocketKind.Nest)] = new DigCallout(Key(DigPocketKind.Nest), "NEST VEIN", "BREAK THE NEST FIRST, {0}", Vein),
        };

        public static string Key(DigEnemyKind kind) => "enemy:" + kind;
        public static string Key(DigPocketKind kind) => "pocket:" + kind;

        public static bool TryGet(string key, out DigCallout callout) => Table.TryGetValue(key, out callout);
        public static IEnumerable<DigCallout> All => Table.Values;

        /// <summary>A rough value for a pocket ("~340"): rounded to 10, never below 10.</summary>
        public static string Estimate(int value) => "~" + Math.Max(10, (int)MathF.Round(value / 10f) * 10);

        /// <summary>A thing is "seen" when it is on screen and this close to the miner (px): enemies near the lamp,
        /// pockets (they glint) farther.</summary>
        /// <summary>The on-screen pocket value tag hides while the miner is this close (px): the popups take over.</summary>
        public const float HintHideNear = 44f;

        public const float CalloutEnemyRange = 100f, CalloutPocketRange = 150f;

        /// <summary>A callout stays this long (fades in over the first 0.2 s and out over the last 0.5 s).</summary>
        public const float CalloutTime = 3.4f;
        /// <summary>At most this many callouts wait their turn (a sighting with the queue full is not marked seen, so it is offered again later).</summary>
        public const int CalloutQueue = 4;

        // ---------------- pockets: hint + value ----------------
        /// <summary>Pockets within this many px of the player get a hint (edge arrow when off screen, value tag when on).</summary>
        public const float HintRange = 320f;

        /// <summary>The short pocket name on its hint.</summary>
        public static string PocketShort(DigPocketKind kind) => kind switch
        {
            DigPocketKind.HardShell => "GEM CORE",
            DigPocketKind.ThinCeiling => "LOOSE VEIN",
            DigPocketKind.Guarded => "GUARDED",
            _ => "NEST VEIN",
        };

        /// <summary>What is still in a pocket: the last recount of its ore at the biome's prices (the planner's value
        /// until the first recount).</summary>
        public static int ValueLeft(in DigOrePocketComponent pocket) => pocket.ValueLeft > 0 || pocket.ValueStart > 0 ? pocket.ValueLeft : pocket.Value;

        /// <summary>A pocket stops being hinted once 80% of its worth is out (or it counts as mined out).</summary>
        public static bool WorthHinting(in DigOrePocketComponent pocket) =>
            !pocket.MinedOut && ValueLeft(pocket) > 0.2f * Math.Max(pocket.ValueStart, pocket.Value) && ValueLeft(pocket) >= 10;

        // ---------------- pickups ----------------
        /// <summary>A "+12" popup rises this long; pickups of the same ore within <see cref="PopupMergeTime"/> s and
        /// <see cref="PopupMergeRange"/> px add up into one number.</summary>
        public const float PopupLife = 1.2f, PopupMergeTime = 0.45f, PopupMergeRange = 18f;

        public static Color PopupColor(DigPopupKind kind) => kind switch
        {
            DigPopupKind.Gem => Gem,
            DigPopupKind.Crystal => new Color(140, 224, 255),
            DigPopupKind.Iron => new Color(214, 132, 92), // rusty iron (DigOres.Iron)
            DigPopupKind.Loss => new Color(255, 96, 80),
            _ => new Color(255, 206, 72),
        };

        /// <summary>The haul plate's BANK number ticks toward the real value at this many gold per second (at least),
        /// or closes 8x its gap per second, whichever is faster.</summary>
        public const float BankTickRate = 40f;

        public static float TickToward(float shown, float target, float dt)
        {
            float gap = target - shown;
            if (MathF.Abs(gap) < 0.5f) return target;
            float step = Math.Max(BankTickRate, MathF.Abs(gap) * 8f) * dt;
            return MathF.Abs(gap) <= step ? target : shown + MathF.Sign(gap) * step;
        }

        /// <summary>The lift panel counts the haul up over this many seconds after it opens.</summary>
        public const float PanelCountTime = 0.9f;

        // ---------------- tremors ----------------
        /// <summary>The wrist counts down the last <see cref="TremorCountdown"/> s before the tremors, one pip per
        /// <see cref="TremorPipSeconds"/> s.</summary>
        public const float TremorCountdown = 30f, TremorPipSeconds = 3f;
        public static int TremorPips => (int)(TremorCountdown / TremorPipSeconds);

        /// <summary>The first drop is a slab (w x h cells), landing <see cref="FirstDropMinOffset"/>..<see
        /// cref="FirstDropMaxOffset"/> px to the side of the player: near enough to see, never on them.</summary>
        public const int FirstDropWidth = 14, FirstDropHeight = 7;
        public const float FirstDropMinOffset = 26f, FirstDropMaxOffset = 60f;

        // ---------------- enemies ----------------
        /// <summary>Scale (of the fallback masks; the hand-drawn sheets are drawn 1:1, see DigCritterSheet), no outline, anchor per enemy (half the miner's 11 px or more at 1x; guards and small ones at 2x).</summary>
        public static DigCritterLook Look(DigEnemyKind kind) => kind switch
        {
            DigEnemyKind.Grub => new DigCritterLook(2, false, DigCritterLook.Pin.Bottom),
            DigEnemyKind.Mimic => new DigCritterLook(2, false, DigCritterLook.Pin.Bottom),
            DigEnemyKind.Tick => new DigCritterLook(2, false, DigCritterLook.Pin.Top),
            DigEnemyKind.Slug => new DigCritterLook(2, false, DigCritterLook.Pin.Bottom),
            DigEnemyKind.FireBat => new DigCritterLook(2, false, DigCritterLook.Pin.Center),
            DigEnemyKind.Thief => new DigCritterLook(1, false, DigCritterLook.Pin.Bottom),
            DigEnemyKind.Spitter => new DigCritterLook(1, false, DigCritterLook.Pin.Bottom),
            DigEnemyKind.Mole => new DigCritterLook(2, false, DigCritterLook.Pin.Bottom),
            DigEnemyKind.Worm => new DigCritterLook(2, false, DigCritterLook.Pin.Center),
            _ => new DigCritterLook(1, false, DigCritterLook.Pin.Bottom),
        };

        public static bool IsCritter(DigEnemyKind kind) => kind >= DigEnemyKind.Grub;

        /// <summary>Dark backing of the "!" tell (not drawn around creatures any more).</summary>
        public static readonly Color Rim = new Color(10, 8, 12);
        /// <summary>A wind-up glows over the creature's own pixels in this colour, up to <see cref="TellGlow"/> opacity at a full tell (it blinks half-way while it builds).</summary>
        public static readonly Color RimHot = new Color(255, 70, 40);
        public const float TellGlow = 0.5f;
    }
}
