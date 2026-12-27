using System;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Round 1 (2026-12-27): plays VECTOR's jingles from what happens in the game, by watching state changes, so no
    /// gameplay system needs to know about them: wave clear, level up, boss intro, boss defeated, run over / new best,
    /// mission failed, act complete. (MISSION COMPLETE is played by <see cref="ArenaStorySystem"/> when the objective is
    /// done; UNLOCK by the challenge toast and, later, achievements.) Always updating, so a pause never hides an edge.
    /// </summary>
    public class ArenaJingleSystem : IAlwaysUpdateSystem
    {
        /// <summary>How long a game over waits for the run to be settled (new best known) before it picks its jingle.</summary>
        public const float GameOverSettleSeconds = .6f;

        private readonly Action<JingleKind> _play;
        private World _world;
        private bool _bossAlive, _upgradeOpen, _gameOver, _storyFailed;
        private int _clearedWave;
        private float _gameOverWait = -1f;
        private object _card;

        /// <param name="play">Where jingles go (default <see cref="VectorAudioService.PlayJingle"/>; tests pass a recorder).</param>
        public ArenaJingleSystem(Action<JingleKind> play = null)
        {
            _play = play ?? (kind => VectorAudioService.PlayJingle(kind));
        }

        public void Update(World world, float deltaTime)
        {
            var music = ArenaMusicSystem.Read(world);
            bool inStory = ArenaStorySystem.IsInStoryRun(world);
            bool upgradeOpen = ArenaProgressionSystem.IsUpgradeOpen(world);
            bool gameOver = ArenaRunSystem.IsGameOver(world) && !inStory;
            bool storyFailed = ArenaStorySystem.TryGetStory(world, out _, out var story) && story.Failed;
            var card = ArenaStorySystem.TryGetCards(world, out var cards) ? cards.Current : null;
            ArenaRunComponent run = default;
            bool hasRun = false;
            foreach (var entity in world.Query<ArenaRunComponent>()) { run = world.GetComponent<ArenaRunComponent>(entity); hasRun = true; break; }

            if (_world != world)
            {
                // A new world (restart): adopt its state without playing anything.
                _world = world;
                _bossAlive = music.BossAlive; _upgradeOpen = upgradeOpen; _gameOver = gameOver; _storyFailed = storyFailed;
                _clearedWave = !hasRun ? 0 : run.SpawnRemaining > 0 || ArenaRunSystem.CountEnemies(world) > 0 ? Math.Max(0, run.Wave - 1) : run.Wave; _gameOverWait = -1f; _card = card;
                return;
            }

            bool live = !music.HomeOpen && !gameOver;
            bool bossDefeated = _bossAlive && !music.BossAlive && live && !storyFailed;
            if (!_bossAlive && music.BossAlive && live) _play(JingleKind.BossIntro);
            if (bossDefeated) _play(JingleKind.BossDefeated);
            if (upgradeOpen && !_upgradeOpen) _play(JingleKind.LevelUp);
            if (storyFailed && !_storyFailed) _play(JingleKind.MissionFailed);
            if (card != null && !ReferenceEquals(card, _card) && (card.Kind == StoryCardKind.ActComplete || card.Kind == StoryCardKind.Ending))
                _play(JingleKind.ActComplete);

            // Wave clear (Arcade): the wave's last enemy is gone. Boss waves end with BOSS DEFEATED instead.
            if (hasRun && !inStory && live && run.Wave > _clearedWave)
            {
                bool cleared = run.Wave >= 1 && run.SpawnRemaining <= 0 && !music.BossAlive && ArenaRunSystem.CountEnemies(world) == 0;
                if (cleared)
                {
                    _clearedWave = run.Wave;
                    bool bossWave = run.BossSpawnedWave == run.Wave;
                    if (!bossWave && !bossDefeated && !IsSandbox(world)) _play(JingleKind.WaveClear);
                }
            }
            if (hasRun && run.Wave < _clearedWave) _clearedWave = run.Wave;

            // Game over (Arcade): wait for the run to settle, then NEW BEST or RUN OVER.
            if (gameOver && !_gameOver) _gameOverWait = 0f;
            if (_gameOverWait >= 0f)
            {
                _gameOverWait += Math.Max(0f, deltaTime);
                bool settled = false;
                foreach (var entity in world.Query<ArenaMetaProgressionComponent>()) { settled = world.GetComponent<ArenaMetaProgressionComponent>(entity).RunRewarded; break; }
                if (settled || _gameOverWait >= GameOverSettleSeconds)
                {
                    _play(hasRun && run.IsNewHighScore ? JingleKind.NewBest : JingleKind.RunOver);
                    _gameOverWait = -1f;
                }
                else if (!gameOver) _gameOverWait = -1f;
            }

            _bossAlive = music.BossAlive; _upgradeOpen = upgradeOpen; _gameOver = gameOver; _storyFailed = storyFailed; _card = card;
        }

        private static bool IsSandbox(World world)
        {
            foreach (var entity in world.Query<ArenaDebugSandboxComponent>())
                if (world.GetComponent<ArenaDebugSandboxComponent>(entity).Active) return true;
            return false;
        }
    }
}
