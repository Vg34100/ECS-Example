using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Loop modifiers (append only: stacks are stored by index in the run's packed counter).</summary>
    public enum ArenaLoopModifier { Swarm, Hardened, Overclock, NoRepairs, EliteSurge, BossFury, GlassHull }

    /// <summary>One loop modifier: what it does and what it adds to the run's score and CORE multipliers.</summary>
    public sealed class ArenaLoopModifierDefinition
    {
        public ArenaLoopModifier Id { get; init; }
        public string Name { get; init; } = "";
        public string Text { get; init; } = "";
        /// <summary>Added to the score multiplier per stack (0.2 = +20%).</summary>
        public float ScoreBonus { get; init; }
        /// <summary>Added to the CORE multiplier per stack.</summary>
        public float CoreBonus { get; init; }
        /// <summary>The effect's size per stack (meaning depends on the modifier; stacks multiply).</summary>
        public float Amount { get; init; }
        /// <summary>Only offered when the mode has repair capsules.</summary>
        public bool NeedsRepairs { get; init; }
        public int MaxStacks { get; init; } = 15;
        public Color Color { get; init; } = Color.White;
        public UIPreviewShape Shape { get; init; } = UIPreviewShape.Diamond;
    }

    /// <summary>
    /// LOOP MODIFIERS (vr2-finale): after a final boss, LOOP offers 3 of these; the pick makes every loop after it harder
    /// for a bigger score and CORE multiplier. They stack (picking SWARM twice = two stacks). Effects live in
    /// <see cref="Systems.ArenaLoopModifierSystem"/> and the hooks in <see cref="Systems.ArenaFinale"/>.
    /// </summary>
    public static class ArenaLoopModifiers
    {
        public const int OfferCount = 3;
        public const int BitsPerStack = 4;

        public static readonly ArenaLoopModifierDefinition[] All =
        {
            new() { Id = ArenaLoopModifier.Swarm, Name = "SWARM", Text = "Waves bring 30% more enemies.", Amount = 1.3f, ScoreBonus = .25f, CoreBonus = .2f,
                Color = new Color(238, 72, 82), Shape = UIPreviewShape.Triangle },
            new() { Id = ArenaLoopModifier.Hardened, Name = "HARDENED", Text = "Enemies have 30% more health.", Amount = 1.3f, ScoreBonus = .25f, CoreBonus = .2f,
                Color = new Color(150, 162, 186), Shape = UIPreviewShape.RoundedSquare },
            new() { Id = ArenaLoopModifier.Overclock, Name = "OVERCLOCK", Text = "Enemy shots fly 20% faster.", Amount = 1.2f, ScoreBonus = .2f, CoreBonus = .15f,
                Color = new Color(255, 168, 72), Shape = UIPreviewShape.Circle },
            new() { Id = ArenaLoopModifier.NoRepairs, Name = "NO REPAIRS", Text = "No repair capsules drop.", Amount = 0f, ScoreBonus = .3f, CoreBonus = .3f,
                NeedsRepairs = true, MaxStacks = 1, Color = new Color(96, 220, 160), Shape = UIPreviewShape.Plus },
            new() { Id = ArenaLoopModifier.EliteSurge, Name = "ELITE SURGE", Text = "One enemy in ten spawns as an elite.", Amount = .1f, ScoreBonus = .25f, CoreBonus = .2f,
                Color = new Color(255, 196, 92), Shape = UIPreviewShape.Star },
            new() { Id = ArenaLoopModifier.BossFury, Name = "BOSS FURY", Text = "Bosses have 40% more health.", Amount = 1.4f, ScoreBonus = .2f, CoreBonus = .25f,
                Color = new Color(220, 72, 92), Shape = UIPreviewShape.Octagon },
            new() { Id = ArenaLoopModifier.GlassHull, Name = "GLASS HULL", Text = "Max hull -2 (never below 3).", Amount = 2f, ScoreBonus = .35f, CoreBonus = .3f,
                MaxStacks = 4, Color = new Color(120, 200, 255), Shape = UIPreviewShape.Hexagon },
        };

        public static ArenaLoopModifierDefinition Get(ArenaLoopModifier id) => All[(int)id];

        public static int Count => All.Length;

        // ---- packed stacks: 4 bits per modifier in a ulong (value-type friendly for a struct component) ----

        public static int Stacks(ulong packed, ArenaLoopModifier id) => (int)((packed >> ((int)id * BitsPerStack)) & 0xF);

        public static ulong AddStack(ulong packed, ArenaLoopModifier id)
        {
            int current = Stacks(packed, id);
            if (current >= Math.Min(15, Get(id).MaxStacks)) return packed;
            int shift = (int)id * BitsPerStack;
            return (packed & ~(0xFUL << shift)) | ((ulong)(current + 1) << shift);
        }

        public static int TotalStacks(ulong packed) => All.Sum(m => Stacks(packed, m.Id));

        /// <summary>Score multiplier from the picked modifiers: 1 + the bonuses of every stack.</summary>
        public static float ScoreMultiplier(ulong packed) => 1f + All.Sum(m => m.ScoreBonus * Stacks(packed, m.Id));

        /// <summary>CORE multiplier from the picked modifiers.</summary>
        public static float CoreMultiplier(ulong packed) => 1f + All.Sum(m => m.CoreBonus * Stacks(packed, m.Id));

        /// <summary>A multiplicative effect over the stacks (SWARM 1.3 twice = 1.69).</summary>
        public static float Product(ulong packed, ArenaLoopModifier id) => MathF.Pow(Get(id).Amount, Stacks(packed, id));

        /// <summary>
        /// Up to <see cref="OfferCount"/> distinct modifiers that can still stack, drawn from <paramref name="random"/>;
        /// <paramref name="repairs"/> = the mode has repair capsules (NO REPAIRS is pointless otherwise).
        /// </summary>
        public static ArenaLoopModifier[] Offer(Random random, ulong packed, bool repairs)
        {
            var pool = All.Where(m => (repairs || !m.NeedsRepairs) && Stacks(packed, m.Id) < Math.Min(15, m.MaxStacks)).Select(m => m.Id).ToList();
            var offer = new List<ArenaLoopModifier>(OfferCount);
            random ??= new Random();
            while (offer.Count < OfferCount && pool.Count > 0)
            {
                int index = random.Next(pool.Count);
                offer.Add(pool[index]);
                pool.RemoveAt(index);
            }
            return offer.ToArray();
        }

        /// <summary>"SWARM x2  ·  HARDENED" for the HUD / results.</summary>
        public static string Summary(ulong packed)
        {
            var parts = All.Where(m => Stacks(packed, m.Id) > 0).Select(m => Stacks(packed, m.Id) > 1 ? $"{m.Name} x{Stacks(packed, m.Id)}" : m.Name).ToList();
            return parts.Count == 0 ? "" : string.Join("  ·  ", parts);
        }
    }
}
