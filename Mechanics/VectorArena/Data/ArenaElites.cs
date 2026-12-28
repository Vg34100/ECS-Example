using System;
using ECS_Base.Mechanics.Elites.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Elite traits (ids are EliteTraitComponent.Trait; never renumber).</summary>
    public enum ArenaEliteTrait { Swift = 0, Armored = 1, Regen = 2, Giant = 3 }

    /// <summary>
    /// vr2 Arcade elites outside VOLTAGE: from wave 12 a spawn may come as an elite (double health, the elite ring, one
    /// trait). VOLTAGE 6 elites (ArenaVoltageRun) get a trait too. All numbers here.
    /// </summary>
    public static class ArenaElites
    {
        public static readonly EliteTable Table = new(new[]
        {
            new EliteTraitDefinition { Id = (int)ArenaEliteTrait.Swift, Name = "SWIFT", Weight = 1f, MinLevel = 0 },
            new EliteTraitDefinition { Id = (int)ArenaEliteTrait.Armored, Name = "ARMORED", Weight = 1f, MinLevel = 0 },
            new EliteTraitDefinition { Id = (int)ArenaEliteTrait.Regen, Name = "REGEN", Weight = .8f, MinLevel = 16 },
            new EliteTraitDefinition { Id = (int)ArenaEliteTrait.Giant, Name = "GIANT", Weight = .7f, MinLevel = 20 },
        })
        { FirstLevel = 12, BaseChance = .03f, ChancePerLevel = .002f, MaxChance = .12f };

        public const float SwiftSpeed = 1.35f;
        /// <summary>StatsComponent.Defense: damage x 100/(100+70) = about 0.59.</summary>
        public const float ArmoredDefense = 70f;
        public const float RegenPerSecond = .06f, RegenDelay = 1.5f;
        public const float GiantSize = 1.4f, GiantHealth = 1.5f, GiantSpeed = .85f;
        /// <summary>Reward for an elite kill: bonus score, XP shards dropped (instead of 1).</summary>
        public const int KillScore = 300, KillShards = 3;

        public static string Name(ArenaEliteTrait trait) => Table.Traits[(int)trait].Name;

        public static Color Color(ArenaEliteTrait trait) => trait switch
        {
            ArenaEliteTrait.Swift => new Color(120, 232, 255),
            ArenaEliteTrait.Armored => new Color(196, 206, 222),
            ArenaEliteTrait.Regen => new Color(117, 240, 160),
            _ => new Color(255, 204, 92),
        };
    }
}
