using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.RunModes.Data;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// vr2 RUN EVENTS (data: ArenaRunEvents). At the start of each wave: settle the last wave's event (reward, result line,
    /// challenge counters), then maybe roll a new one (RunEventTable). DAILY rolls from its seeded "events" stream, so
    /// everyone gets the same events. ARCADE / DAILY / BLITZ (sectors on) only. Runs right after ArenaRunSystem, before
    /// the wave's first spawn. The spawn and kill sides live in <see cref="ArenaWaveExtras"/>.
    /// </summary>
    public class ArenaRunEventSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (!ArenaVoltageRun.TryGetRun(world, out var runEntity, out var run) || run.IsGameOver) return;
            if (!ArenaSectorSystem.SectorsOn(world)) return;
            if (!world.TryGetComponent<ArenaRunEventStateComponent>(runEntity, out var state)) state = new ArenaRunEventStateComponent(0);
            if (run.Wave != state.SeenWave)
            {
                bool advanced = run.Wave > state.SeenWave;
                Settle(world, ref state, advanced && PlayerAlive(world));
                state.SeenWave = run.Wave;
                if (advanced && run.Wave >= 1) Roll(world, ref run, ref state);
                world.AddComponent(runEntity, run);
            }
            world.AddComponent(runEntity, state);
        }

        /// <summary>The event running this wave (null when none).</summary>
        public static ArenaRunEventDefinition Active(World world)
        {
            foreach (var e in world.Query<ArenaRunComponent, ArenaRunEventStateComponent>())
            {
                var s = world.GetComponent<ArenaRunEventStateComponent>(e);
                return s.Active >= 0 ? ArenaRunEvents.Get((ArenaRunEventKind)s.Active) : null;
            }
            return null;
        }

        public static bool IsActive(World world, ArenaRunEventKind kind) => Active(world)?.Kind == kind;

        /// <summary>The random events roll from: the DAILY stream, else the world's.</summary>
        internal static Random EventRandom(World world) => RunStreams.Get(world, ArenaRunEvents.Stream) ?? WorldRandom.Get(world);

        private static void Roll(World world, ref ArenaRunComponent run, ref ArenaRunEventStateComponent state)
        {
            // A sector's first wave already has its banner (and wave 1 is the run's start): no event there.
            bool eligible = ArenaRunEvents.Eligible(run.Wave) && (run.Wave - 1) % ArenaSectors.WavesPerSector != 0;
            var rolled = ArenaRunEvents.Table.Roll(EventRandom(world), run.Wave, state.LastId, state.LastWave, eligible);
            if (rolled == null) return;
            Begin(world, ref run, ref state, ArenaRunEvents.Get(rolled.Id));
        }

        /// <summary>Starts <paramref name="definition"/> on the current wave (also the footage key "event:").</summary>
        internal static void Begin(World world, ref ArenaRunComponent run, ref ArenaRunEventStateComponent state, ArenaRunEventDefinition definition)
        {
            state.Active = (int)definition.Kind;
            state.ActiveWave = run.Wave;
            state.LastId = definition.Id;
            state.LastWave = run.Wave;
            state.ForcedElites = 0; state.EliteHuntKilled = 0; state.BountyPending = false; state.BountyClaimed = false;
            switch (definition.Kind)
            {
                case ArenaRunEventKind.Swarm: run.SpawnRemaining = (int)MathF.Ceiling(run.SpawnRemaining * ArenaRunEvents.SwarmCount); break;
                case ArenaRunEventKind.Blackout: ArenaSectorSystem.SetDarkness(world, sector: false, on: true); break;
                case ArenaRunEventKind.EliteHunt: state.ForcedElites = ArenaRunEvents.EliteHuntCount; break;
                case ArenaRunEventKind.Bounty: state.BountyPending = true; break;
            }
            ArenaAnnouncerSystem.Show(world, "RUN EVENT", definition.Name, definition.Line, definition.Accent, 2.8f);
            VectorAudioService.PlayWarning();
            Console.WriteLine($"[event] {definition.Id} on wave {run.Wave}");
        }

        /// <summary>Footage / tests: start <paramref name="kind"/> on the current wave now (an event already running ends first, unpaid).</summary>
        public static void Force(World world, ArenaRunEventKind kind)
        {
            if (!ArenaVoltageRun.TryGetRun(world, out var runEntity, out var run)) return;
            if (!world.TryGetComponent<ArenaRunEventStateComponent>(runEntity, out var state)) state = new ArenaRunEventStateComponent(0) { SeenWave = run.Wave };
            if (state.Active >= 0 && (ArenaRunEventKind)state.Active == ArenaRunEventKind.Blackout) ArenaSectorSystem.SetDarkness(world, sector: false, on: false);
            state.Active = -1;
            Begin(world, ref run, ref state, ArenaRunEvents.Get(kind));
            world.AddComponent(runEntity, run);
            world.AddComponent(runEntity, state);
        }

        /// <summary>Footage: the next <paramref name="count"/> wave spawns come as elites.</summary>
        public static void ForceElites(World world, int count)
        {
            if (!ArenaVoltageRun.TryGetRun(world, out var runEntity, out var run)) return;
            if (!world.TryGetComponent<ArenaRunEventStateComponent>(runEntity, out var state)) state = new ArenaRunEventStateComponent(0) { SeenWave = run.Wave };
            state.ForcedElites = count;
            world.AddComponent(runEntity, state);
        }

        /// <summary>The wave is over: pay the event, show the result, count it; switch its effect off.</summary>
        private static void Settle(World world, ref ArenaRunEventStateComponent state, bool survived)
        {
            if (state.Active < 0) return;
            var definition = ArenaRunEvents.Get((ArenaRunEventKind)state.Active);
            state.Active = -1;
            if (definition.Kind == ArenaRunEventKind.Blackout) ArenaSectorSystem.SetDarkness(world, sector: false, on: false);
            bool success = survived && definition.Kind switch
            {
                ArenaRunEventKind.EliteHunt => state.EliteHuntKilled >= ArenaRunEvents.EliteHuntCount,
                ArenaRunEventKind.Bounty => state.BountyClaimed,
                _ => true,
            };
            if (!success) return;
            if (definition.Kind != ArenaRunEventKind.Bounty) // the bounty pays (and says so) when it dies
            {
                if (definition.Reward > 0) ArenaWaveExtras.AddScore(world, definition.Reward);
                ArenaAnnouncerSystem.Show(world, "EVENT CLEARED", definition.Name, definition.Reward > 0 ? $"+{definition.Reward} SCORE" : "Wave cleared.", definition.Accent, 1.8f);
            }
            ArenaChallengeSystem.Report(world, ArenaChallenges.Counters.Events);
            ArenaChallengeSystem.Report(world, ArenaChallenges.Counters.Event(definition.Id));
        }

        private static bool PlayerAlive(World world)
        {
            foreach (var e in world.Query<PlayerComponent, StatsComponent>())
            {
                var s = world.GetComponent<StatsComponent>(e);
                return !s.IsDead && s.Health > 0f;
            }
            return false;
        }
    }
}
