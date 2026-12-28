using System;
using System.Linq;
using ECS_Base.Mechanics.RunEvents.Data;
using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Run event kinds (ids are save-free; the challenge counters use <see cref="ArenaRunEventDefinition.Id"/>).</summary>
    public enum ArenaRunEventKind { Swarm, Blackout, Overcharge, EliteHunt, Bounty }

    public sealed class ArenaRunEventDefinition
    {
        public ArenaRunEventKind Kind { get; init; }
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string Line { get; init; } = "";
        public Color Accent { get; init; }
        public float Weight { get; init; } = 1f;
        public int MinWave { get; init; }
        /// <summary>Score for getting through the wave (or claiming the target).</summary>
        public int Reward { get; init; }
    }

    /// <summary>
    /// vr2 RUN EVENTS: occasional waves with a twist, announced with a banner. Rolled at the start of a non-boss wave
    /// (RunEventTable: chance, never two waves in a row, never the same twice in a row). Numbers here.
    /// </summary>
    public static class ArenaRunEvents
    {
        public const float Chance = .18f;
        public const int FirstWave = 6;
        /// <summary>DAILY: the seeded stream events roll from (ArenaModeRun seeds it from the day).</summary>
        public const string Stream = "events";

        public const float SwarmCount = 1.8f, SwarmInterval = .55f;
        public static readonly ArenaEnemyRole[] SwarmRoles = { ArenaEnemyRole.Seeker, ArenaEnemyRole.Hunter, ArenaEnemyRole.Seeker, ArenaEnemyRole.Charger };
        public const int EliteHuntCount = 3;
        public const float BountyHealth = 5f;
        public static readonly ArenaEnemyRole[] BountyRoles = { ArenaEnemyRole.Tank, ArenaEnemyRole.Hunter, ArenaEnemyRole.Charger, ArenaEnemyRole.Sprayer };
        public const float OverchargeScore = 2f;

        public static readonly ArenaRunEventDefinition[] All =
        {
            new() { Kind = ArenaRunEventKind.Swarm, Id = "swarm", Name = "SWARM", Line = "Nearly twice the enemies, fast and fragile.", Accent = new Color(255, 196, 92), Weight = 1.2f, MinWave = 6, Reward = 600 },
            new() { Kind = ArenaRunEventKind.Overcharge, Id = "overcharge", Name = "OVERCHARGE", Line = "Every kill this wave scores double.", Accent = new Color(255, 236, 140), Weight = 1f, MinWave = 6, Reward = 0 },
            new() { Kind = ArenaRunEventKind.Blackout, Id = "blackout", Name = "BLACKOUT", Line = "The lights go out for one wave.", Accent = new Color(170, 120, 255), Weight = 1f, MinWave = 8, Reward = 800 },
            new() { Kind = ArenaRunEventKind.EliteHunt, Id = "elite-hunt", Name = "ELITE HUNT", Line = "Three elites join this wave. Take all three.", Accent = new Color(255, 140, 72), Weight = .9f, MinWave = 10, Reward = 1200 },
            new() { Kind = ArenaRunEventKind.Bounty, Id = "bounty", Name = "BOUNTY", Line = "One marked target. Destroy it for a reward.", Accent = new Color(255, 96, 110), Weight = .9f, MinWave = 12, Reward = 2000 },
        };

        public static ArenaRunEventDefinition Get(ArenaRunEventKind kind) => All.First(e => e.Kind == kind);
        public static ArenaRunEventDefinition Get(string id) => All.FirstOrDefault(e => e.Id == id);

        public static readonly RunEventTable Table = new(All.Select(e => new RunEventDefinition { Id = e.Id, Weight = e.Weight, MinLevel = e.MinWave }), Chance, FirstWave);

        /// <summary>Waves that may carry an event: not a boss wave.</summary>
        public static bool Eligible(int wave) => wave % ArenaBossRotation.WavesPerBoss != 0;
    }
}
