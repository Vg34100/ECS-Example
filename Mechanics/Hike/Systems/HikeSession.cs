using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.Tutorial.Data;
using ECS_Base.Mechanics.Tutorial.Systems;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>What the next world should be: the title backdrop, a fresh game, or the saved game.</summary>
    public enum HikeStart : byte { Title, NewGame, Continue }

    /// <summary>Builds a Highpine world (no rendering, no devices: tests call it directly).</summary>
    public static class HikeSession
    {
        public static HikeGame Build(World world, IHikeStore store, HikeStart start, HikeSettings settings = null)
        {
            settings ??= store?.LoadSettings() ?? new HikeSettings();
            HikeProgress progress = start switch
            {
                HikeStart.Continue => store?.LoadProgress() ?? new HikeProgress(),
                HikeStart.NewGame => new HikeProgress(),
                _ => store?.HasSave == true ? store.LoadProgress() ?? new HikeProgress() : new HikeProgress(),
            };
            if (start == HikeStart.NewGame) { store?.DeleteProgress(); progress.Set(HikeFlags.Started); }

            var terrain = HikeTerrain.CreateIsland();
            var game = new HikeGame(world, terrain, progress, store, settings);
            var holder = world.CreateEntity();
            world.AddComponent(holder, new HikeGameComponent(game));
            // The shared side-scroller reads the island through these two singletons.
            world.AddComponent(holder, new SideScrollerLevelComponent(terrain.CollisionMap));
            world.AddComponent(holder, new SideScrollerEnvironmentComponent(terrain));
            // The day clock (saved with the progress; a new game starts in the morning).
            var clock = new ECS_Base.Mechanics.DayCycle.Components.TimeOfDayComponent(HikeTuning.DayLengthSeconds,
                progress.TimeOfDay > 0f ? progress.TimeOfDay : HikeTuning.DayStart) { Day = progress.Days };
            world.AddComponent(holder, clock);
            HikeWorldBuilder.Populate(world, game);

            if (start == HikeStart.Title)
            {
                game.SetMode(HikeMode.Title);
                return game;
            }
            HikeWorldBuilder.SpawnPlayer(world, game, HikeWorldBuilder.WakePoint(game));
            game.SetMode(HikeMode.Play);
            game.Fade = 1f;
            if (!progress.Has(HikeFlags.TutorialDone)) TutorialSequenceSystem.Start(world);
            if (start == HikeStart.NewGame) game.Save();
            return game;
        }

        /// <summary>Gameplay bodies move in play, and critters also on the title backdrop.</summary>
        public static bool BodiesSuspended(World world) => HikeGame.Of(world) is not { } g || !(g.IsPlaying || g.Mode == HikeMode.Title);

        /// <summary>
        /// The gameplay pipeline in order (the config and the tests use the same list): hero input, critter AI, the shared
        /// move step, then the hero's and the critters' rules.
        /// </summary>
        public static object[] GameplaySystems() => new object[]
        {
            new HikeInputSystem(),
            new HopperSenseSystem(HikeCritterSystem.Target, BodiesSuspended),
            new SideScrollerAiSystem(HikeCritterSystem.Target, BodiesSuspended),
            // Round 4 creatures and obstacles (shared AI pieces, then Highpine's obstacle rules, then gusts).
            new CurlRollerSystem(HikeCritterSystem.Target, BodiesSuspended),
            new SwooperSystem(HikeCritterSystem.Target, BodiesSuspended),
            new SurfaceCrawlerSystem(BodiesSuspended),
            new DropHazardSystem(HikeCritterSystem.Target, BodiesSuspended),
            new HikeObstacleSystem(),
            new ForceZoneSystem(BodiesSuspended),
            new SideMoveStaminaGateSystem(BodiesSuspended),
            new SideMovesSystem(BodiesSuspended),
            new SideMoveStaminaDrainSystem(BodiesSuspended),
            new HikePlayerSystem(),
            new HikeCritterSystem(),
            new HikeClockSystem(),
            new HikeNightSystem(),
        };

        /// <summary>The music player (one per process; tracks render on worker threads at first use).</summary>
        public static ProceduralMusicPlayer Music
        {
            get
            {
                if (_music == null)
                {
                    _music = new ProceduralMusicPlayer { CrossfadeSeconds = 2.5f, StemFadeSeconds = 2f };
                    _music.LoadAsync(HikeMusic.All);
                }
                return _music;
            }
        }
        private static ProceduralMusicPlayer _music;
    }

    /// <summary>The opening tutorial: four short steps on the beach, drawn by the HUD.</summary>
    public static class HikeTutorial
    {
        public static IReadOnlyList<TutorialStep> Steps() => new[]
        {
            new TutorialStep
            {
                Id = "move", Title = "WALK",
                Body = w => Keys(w, "Walk with {Left} and {Right}."),
                Progress = (w, dt) => (HikeGame.Of(w)?.WalkedDistance ?? 0f) / 120f,
            },
            new TutorialStep
            {
                Id = "jump", Title = "JUMP",
                Body = w => Keys(w, "Press {Jump} to jump. Hold it to jump higher."),
                Progress = (w, dt) => (HikeGame.Of(w)?.Jumps ?? 0) / 2f,
            },
            new TutorialStep
            {
                Id = "talk", Title = "SAY HELLO",
                Body = w => Keys(w, "Odo the ranger is down the beach. Walk up and press {Talk}."),
                Progress = (w, dt) => HikeGame.Of(w)?.TalkedOnce == true ? 1f : 0f,
            },
            new TutorialStep
            {
                Id = "bonk", Title = "BONK",
                Body = w => Keys(w, "Critters bump you around. Press {Bonk} to bonk one, or jump on it."),
                Progress = (w, dt) => HikeGame.Of(w)?.Bonks > 0 ? 1f : 0f,
            },
        };

        private static string Keys(World w, string text) => HikeGame.Of(w)?.Keys(text) ?? text;

        public static bool Suspended(World w) => HikeGame.Of(w)?.Mode != HikeMode.Play;

        public static void Finished(World w, bool skipped)
        {
            var game = HikeGame.Of(w);
            if (game == null) return;
            game.Progress.Set(HikeFlags.TutorialDone);
            game.Save();
        }
    }
}
