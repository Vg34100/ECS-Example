using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.Components;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Picks VECTOR's music each frame and writes the world's <see cref="MusicCueComponent"/>:
    /// home / game over -> HOME, a live boss -> BOSS (intensity = damage taken), otherwise -> ARCADE
    /// (intensity from wave and enemies alive). Pause ducks it. The shared <c>ProceduralMusicSystem</c> plays it.
    /// The player is static so the music keeps going across Backspace restarts (new worlds).
    /// Reactive music (Settings > REACTIVE MUSIC): living enemies set presence levels of GRID RUN's reactive layers
    /// (<see cref="VectorReactiveMusic"/>), kills and shots queue quantized one-shots. Music only, never gameplay.
    /// </summary>
    public class ArenaMusicSystem : IRealtimeSystem, IAlwaysUpdateSystem
    {
        public const float PausedDuck = .45f;

        private static ProceduralMusicPlayer _player;

        /// <summary>The game's music player; the first access starts rendering the tracks on worker threads.</summary>
        public static ProceduralMusicPlayer Player
        {
            get
            {
                if (_player == null)
                {
                    _player = new ProceduralMusicPlayer { CrossfadeSeconds = 2.5f, StemFadeSeconds = 2f };
                    _player.LoadAsync(VectorMusicTracks.All, VectorReactiveMusic.OneShots);
                }
                return _player;
            }
        }

        /// <summary>The game state the music depends on.</summary>
        public struct State
        {
            public bool HomeOpen, GameOver, Paused, BossAlive;
            public float BossHealthFraction;
            public int Wave, EnemiesAlive;
        }

        public static MusicCueComponent Decide(State state)
        {
            float duck = state.Paused ? PausedDuck : 1f;
            if (state.HomeOpen || state.GameOver) return new MusicCueComponent(VectorMusicTracks.Home, 0f, duck);
            if (state.BossAlive) return new MusicCueComponent(VectorMusicTracks.Boss, VectorMusicTracks.BossIntensity(state.BossHealthFraction), duck);
            return new MusicCueComponent(VectorMusicTracks.Combat, VectorMusicTracks.CombatIntensity(state.Wave, state.EnemiesAlive), duck);
        }

        public static State Read(World world)
        {
            var state = new State
            {
                HomeOpen = ArenaMetaSystem.IsHomeOpen(world),
                GameOver = ArenaRunSystem.IsGameOver(world) && !ArenaStorySystem.IsInStoryRun(world),
                Paused = ArenaPauseSystem.IsPaused(world),
            };
            foreach (var entity in world.Query<ArenaRunComponent>()) { state.Wave = world.GetComponent<ArenaRunComponent>(entity).Wave; break; }
            float health = 0f, max = 0f;
            foreach (var boss in world.Query<ArenaBossComponent, StatsComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(boss);
                max += stats.MaxHealth;
                if (!stats.IsDead) { state.BossAlive = true; health += Math.Max(0f, stats.Health); }
            }
            state.BossHealthFraction = max > 0f ? health / max : 1f;
            foreach (var enemy in world.Query<EnemyComponent, StatsComponent>())
                if (!world.GetComponent<StatsComponent>(enemy).IsDead && !world.HasComponent<ArenaBossComponent>(enemy)) state.EnemiesAlive++;
            return state;
        }

        private readonly int[] _counts = new int[VectorReactiveMusic.LayerCount];
        private readonly float[] _levels = new float[VectorReactiveMusic.LayerCount];
        private readonly List<MusicOneShotRequest> _queue = new List<MusicOneShotRequest>();
        private World _killWorld;
        private int _lastKills;
        private static int _shots;

        /// <summary>Presence levels sent this frame (tests, diagnostics), in <see cref="VectorReactiveMusic.Keys"/> order.</summary>
        public IReadOnlyList<float> PresenceLevels => _levels;

        public void Update(World world, float deltaTime)
        {
            var state = Read(world);
            var cue = Decide(state);
            Entity holder = null;
            foreach (var entity in world.Query<MusicCueComponent>()) { holder = entity; break; }
            holder ??= world.CreateEntity();
            world.AddComponent(holder, cue);
            UpdateReactive(world, holder, cue, state, deltaTime);
        }

        private void UpdateReactive(World world, Entity holder, MusicCueComponent cue, State state, float deltaTime)
        {
            bool reactive = VectorAudioService.ReactiveMusic;
            bool combat = cue.Track == VectorMusicTracks.Combat;
            Array.Clear(_counts, 0, _counts.Length);
            // Only GRID RUN has the layers; under the boss they fall silent (the boss deck crossfades over them anyway).
            if (combat && !state.Paused) CountLayers(world, _counts);
            if (!state.Paused) VectorReactiveMusic.Smooth(_levels, _counts, deltaTime);
            float oneShotGain = cue.Track == VectorMusicTracks.Boss ? VectorReactiveMusic.BossOneShotGain : 1f;
            world.AddComponent(holder, new MusicPresenceComponent(reactive, VectorReactiveMusic.Keys, _levels, oneShotGain));
            if (!world.HasComponent<MusicOneShotQueueComponent>(holder))
                world.AddComponent(holder, new MusicOneShotQueueComponent(_queue));

            // Kill plucks: new kills since last frame, climbing the chord with the style chain.
            int kills = 0;
            foreach (var entity in world.Query<ArenaRunComponent>()) { kills = world.GetComponent<ArenaRunComponent>(entity).Kills; break; }
            if (_killWorld != world || kills < _lastKills) { _killWorld = world; _lastKills = kills; }
            int fresh = kills - _lastKills;
            _lastKills = kills;
            if (!reactive || fresh <= 0 || (!combat && cue.Track != VectorMusicTracks.Boss)) return;
            int chain = 1;
            foreach (var entity in world.Query<ArenaStyleChainComponent>()) { chain = Math.Max(1, world.GetComponent<ArenaStyleChainComponent>(entity).Count); break; }
            int plucks = Math.Min(fresh, 3);
            for (int k = 0; k < plucks; k++)
                Queue(world, new MusicOneShotRequest(VectorReactiveMusic.KillPluck, VectorReactiveMusic.KillPluckIndex(chain - (plucks - 1 - k)), .9f));
        }

        /// <summary>Living, non-boss enemies per reactive layer.</summary>
        public static void CountLayers(World world, int[] counts)
        {
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent>())
            {
                if (world.GetComponent<StatsComponent>(entity).IsDead || world.HasComponent<ArenaBossComponent>(entity)) continue;
                int layer = VectorReactiveMusic.LayerOf(world.GetComponent<ArenaEnemyComponent>(entity).Role);
                if (layer >= 0 && layer < counts.Length) counts[layer]++;
            }
        }

        /// <summary>The player fired: a quiet in-key tick on the 8th grid (reactive music only; the mixer rate-limits it).</summary>
        public static void NotifyPlayerShot(World world)
        {
            if (!VectorAudioService.ReactiveMusic) return;
            Queue(world, new MusicOneShotRequest(VectorReactiveMusic.ShotTick, VectorReactiveMusic.ShotTickIndex(_shots++), 1f));
        }

        private static void Queue(World world, MusicOneShotRequest request)
        {
            foreach (var entity in world.Query<MusicOneShotQueueComponent>())
            {
                var queue = world.GetComponent<MusicOneShotQueueComponent>(entity).Pending;
                // Nobody drains it (no music system in this world): don't let it grow.
                if (queue != null && queue.Count < 16) queue.Add(request);
                return;
            }
        }
    }
}
