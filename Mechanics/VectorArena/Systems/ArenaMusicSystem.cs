using System;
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
                    _player.LoadAsync(VectorMusicTracks.All);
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

        public void Update(World world, float deltaTime)
        {
            var cue = Decide(Read(world));
            Entity holder = null;
            foreach (var entity in world.Query<MusicCueComponent>()) { holder = entity; break; }
            holder ??= world.CreateEntity();
            world.AddComponent(holder, cue);
        }
    }
}
