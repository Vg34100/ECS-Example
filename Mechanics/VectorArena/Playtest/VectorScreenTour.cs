using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Playtest
{
    /// <summary>
    /// Opens a menu screen directly, for footage of screens a bot cannot reach by playing (bot "screen-&lt;key&gt;", and the
    /// "screens" / "screens-play" tours). "modes" is the Arcade loadout with the MODE row selected (DAILY, unless the
    /// scenario picked a mode); in-play "timeup" runs a timed mode's clock out (with --scenario mode:blitz) and "rushclear"
    /// stages a cleared BOSS RUSH for its results screen (with --scenario mode:boss-rush). Story screens get plausible sandboxed progress (two missions cleared, some SP,
    /// some printer unlocks) so locked and unlocked states both show. Never used by the game itself.
    /// </summary>
    public static class VectorScreenTour
    {
        /// <summary>Front-end screens, in tour order.</summary>
        public static readonly string[] FrontEnd =
        {
            "home", "achievements", "leaderboards",
            "settings", "settings-audio", "settings-controls", "settings-accessibility", // round 2: one key per category
            "codex", "codex-enemies", "codex-bosses", "codex-weapons", "codex-abilities", "codex-upgrades", "codex-modules", "codex-story",
            "loadout", "modes", "runsetup", "voltage", "shop", "inventory", "ships", "challenges", "weapons", "abilities", // Arcade: before the Story screens (they leave a Story run open)
            "printer", "printer-abilities", "printer-attachments", "firmware", "debrief", "failed", "storyloadout",
            "medals", "medals-expert", "medals-rewards", // round 2 (vr2-medals)
        };

        /// <summary>Screens that need a run in progress (opened from gameplay).</summary>
        public static readonly string[] InPlay = { "victory", "cashorloop", "looppick", "cashout", "dailycard", "toast", "timeup", "rushclear", "pause", "levelup", "gameover", "gameover-voltage", "sandbox", "sandbox-weapons", "sandbox-abilities", "sandbox-upgrades", "sandbox-hub", "sandbox-spawn", "sandbox-player", "sandbox-arena", "sandbox-features" };

        /// <summary>The sandbox menu page each sandbox key opens.</summary>
        public static int SandboxPage(string key) => key switch
        {
            "sandbox" => ArenaDebugSystem.SpawnGridPage,
            "sandbox-upgrades" => ArenaDebugSystem.UpgradesPage,
            "sandbox-spawn" => ArenaDebugSystem.SpawnPage,
            "sandbox-player" => ArenaDebugSystem.PlayerPage,
            "sandbox-arena" => ArenaDebugSystem.ArenaPage,
            "sandbox-features" => ArenaDebugSystem.FeaturesPage,
            "sandbox-weapons" => ArenaDebugSystem.PrimaryPage,
            "sandbox-abilities" => ArenaDebugSystem.AbilityPage,
            _ => ArenaDebugSystem.HubPage,
        };

        /// <summary>Bot "screen-settings-access": Settings with FLASHES, SCREEN SHAKE and RUMBLE selected in turn (stills).</summary>
        public const string AccessibilitySettings = "settings-access";

        /// <summary>Opens Settings (screen 6) from the home screen with <paramref name="row"/> selected.</summary>
        public static void OpenSettings(World world, int row)
        {
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                if (!meta.HomeOpen || meta.FrontEndScreen != ArenaMetaSystem.SettingsScreen)
                {
                    meta.HomeOpen = true;
                    meta.FrontEndScreen = 0; meta.MenuHistoryCount = 0;
                    ArenaMetaSystem.PushMenuScreen(ref meta, ArenaMetaSystem.SettingsScreen);
                }
                meta.MenuSelection = row;
                world.AddComponent(entity, meta);
            }
        }

        /// <summary>
        /// Footage (bot "records-sample"): example runs with ships and loadouts on the ARCADE tier 0-2, DAILY, BOSS RUSH and
        /// BLITZ boards, in memory only (nothing is persisted), the last one marked as the latest run.
        /// </summary>
        public static void SeedSampleBoards()
        {
            var data = ArenaLeaderboards.Data;
            var ships = new[] { ArenaShip.Vector, ArenaShip.Needle, ArenaShip.Prism, ArenaShip.Echo, ArenaShip.Anchor, ArenaShip.Tether };
            var weapons = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().ToArray();
            var abilities = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().ToArray();
            var random = new Random(1227);
            void Fill(ArenaMode mode, int tier, int count, int top)
            {
                for (int i = 0; i < count; i++)
                {
                    int score = (int)(top * Math.Pow(.82, i) * (0.92 + random.NextDouble() * .1));
                    int wave = Math.Max(3, (int)(score / (top / 34.0)));
                    var entry = new ECS_Base.Mechanics.Leaderboards.Data.LeaderboardEntry
                    {
                        Score = score, Wave = mode == ArenaMode.BossRush ? 25 : wave, Seconds = 60 + wave * 38 + random.Next(30),
                        Date = 20261227 - random.Next(0, 9), Tag = ArenaShips.Get(ships[random.Next(ships.Length)]).Name,
                        Seed = mode == ArenaMode.Daily ? 20261227 - i : 0,
                        Parts = ArenaMetaSystem.BoardLoadoutParts(weapons[random.Next(weapons.Length)], weapons[random.Next(weapons.Length)], abilities[random.Next(abilities.Length)]),
                    };
                    ArenaLeaderboards.Submit(data, mode, tier, entry);
                }
            }
            Fill(ArenaMode.Arcade, 1, 8, 182000);
            Fill(ArenaMode.Arcade, 2, 5, 96000);
            Fill(ArenaMode.Daily, 0, 6, 64000);
            Fill(ArenaMode.BossRush, 0, 3, 41000);
            Fill(ArenaMode.Blitz, 0, 7, 88000);
            Fill(ArenaMode.Arcade, 0, 9, 240000);
            var board = ArenaLeaderboards.KeyFor(ArenaMode.Arcade, 0);
            var list = data.Top(board);
            if (list.Count > 2) ArenaMetaSystem.NoteLatestForFootage(board, list[2].Order);
            ArenaMetaSystem.LeaderboardPage = 0;
        }

        public static bool IsFrontEnd(string key) => Array.IndexOf(FrontEnd, key) >= 0;
        public static bool IsInPlay(string key) => Array.IndexOf(InPlay, key) >= 0;

        /// <summary>The ArenaMetaProgressionComponent.FrontEndScreen a front-end key opens (-1 for in-play keys).</summary>
        public static int FrontEndScreen(string key) => key switch
        {
            "codex" => ArenaMetaSystem.CodexHubScreen,
            _ when key.StartsWith("codex-") => ArenaMetaSystem.CodexPageScreen,
            "printer" or "printer-abilities" or "printer-attachments" => 16,
            "firmware" => 15,
            "debrief" => 14,
            "failed" => 13,
            "loadout" or "modes" or "runsetup" or "storyloadout" => 1,
            "inventory" => 4,
            "voltage" => ArenaMetaSystem.VoltageScreen,
            "shop" => 5,
            "ships" => ArenaMetaSystem.ShipScreen,
            "challenges" => ArenaMetaSystem.ChallengeScreen,
            "home" => 0,
            "achievements" => ArenaMetaSystem.AchievementsScreen,
            "leaderboards" => ArenaMetaSystem.LeaderboardsScreen,
            "settings" or "settings-audio" or "settings-controls" or "settings-accessibility" => ArenaMetaSystem.SettingsScreen,
            "weapons" => 2,
            "abilities" => 3,
            "medals" or "medals-expert" or "medals-rewards" => ArenaMetaSystem.MedalsScreen,
            _ => -1,
        };

        /// <summary>Opens <paramref name="key"/>. Front-end keys work from anywhere; in-play keys need a live run. False if unknown.</summary>
        public static bool Open(World world, string key)
        {
            if (IsFrontEnd(key)) { OpenFrontEnd(world, key); return true; }
            switch (key)
            {
                case "pause": ArenaPauseSystem.SetPaused(world, true); return true;
                case "victory":
                case "cashorloop":
                case "looppick":
                case "cashout":
                {
                    // vr2-finale: the finish line screens over a live Arcade run, as if the final boss had just died at wave 40.
                    foreach (var run in world.Query<ArenaRunComponent>().ToList())
                    {
                        var state = world.GetComponent<ArenaRunComponent>(run);
                        state.Wave = Math.Max(state.Wave, ArenaFinaleRules.FinalWave); state.BossSpawnedWave = state.Wave;
                        state.Score = Math.Max(state.Score, 184360); state.Kills = Math.Max(state.Kills, 1290); state.ElapsedTime = Math.Max(state.ElapsedTime, 1525f);
                        world.AddComponent(run, state);
                    }
                    var stage = key switch { "cashorloop" => ArenaFinaleStage.Choice, "looppick" => ArenaFinaleStage.Pick, _ => ArenaFinaleStage.Victory };
                    ArenaFinale.DebugOpen(world, stage);
                    if (key == "cashout" && ArenaFinale.TryGet(world, out var finaleRun, out var finale)) ArenaFinale.CashOut(world, finaleRun, ref finale);
                    return true;
                }
                case "toast":
                    // Footage: an achievement toast over live play (a real one: the first not yet earned is shown as earned).
                    ArenaAchievementSystem.ShowToastForFootage(world);
                    return true;
                case "dailycard":
                    // A ranked DAILY that just ended: score and wave set, then a real death (results show the DAILY card).
                    ArenaArcadeProgress.Data.Daily.RankedDay = 0;
                    ArenaModeRun.Begin(world, ArenaMode.Daily);
                    foreach (var run in world.Query<ArenaRunComponent>().ToList())
                    {
                        var state = world.GetComponent<ArenaRunComponent>(run);
                        state.Score = Math.Max(state.Score, 48210); state.Wave = Math.Max(state.Wave, 14); state.Kills = Math.Max(state.Kills, 212); state.ElapsedTime = Math.Max(state.ElapsedTime, 412f);
                        world.AddComponent(run, state);
                    }
                    goto case "gameover";
                case "rushclear":
                    // Footage of the BOSS RUSH results (with --scenario mode:boss-rush): five bosses banked at plausible times, cleared.
                    foreach (var run in world.Query<ArenaRunComponent, ArenaModeRunComponent>().ToList())
                    {
                        var state = world.GetComponent<ArenaModeRunComponent>(run);
                        if (state.Mode != ArenaMode.BossRush) continue;
                        state.BossesBeaten = ArenaModes.RushBosses;
                        state.BankedScore = new[] { 41f, 66f, 88f, 52f, 70f }.Sum(ArenaModes.RushBossScore);
                        world.AddComponent(run, state);
                        var runState = world.GetComponent<ArenaRunComponent>(run);
                        runState.Wave = 25; runState.BossSpawnedWave = 25; runState.ElapsedTime = 371f; runState.Kills = 64;
                        runState.Score = (int)(state.BankedScore * ArenaRunSystem.ScoreMultiplier(world, ArenaVoltageRun.ActiveTier(world)));
                        world.AddComponent(run, runState);
                        ArenaModeRun.Finish(world, ArenaModeSystem.RushCleared);
                    }
                    return true;
                case "timeup":
                    // A timed mode's clock runs out on the next live frame (ArenaModeSystem ends the run: TIME UP).
                    foreach (var run in world.Query<ArenaRunComponent, ECS_Base.Mechanics.RunModes.Components.RunCountdownComponent>().ToList())
                    {
                        var countdown = world.GetComponent<ECS_Base.Mechanics.RunModes.Components.RunCountdownComponent>(run);
                        countdown.Remaining = .02f;
                        world.AddComponent(run, countdown);
                    }
                    return true;
                case "levelup":
                    foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>().ToList())
                    {
                        var experience = world.GetComponent<ArenaExperienceComponent>(player);
                        for (int i = Math.Max(1, experience.Required - experience.Current); i > 0; i--) ArenaPickupSystem.AddExperience(world, player);
                    }
                    return true;
                case "gameover-voltage":
                    // A tier-3 run that just cleared its tier (unlocking tier 4), then a real death.
                    PrepareArcadeEconomy();
                    ArenaVoltageRun.BeginRun(world, 3);
                    foreach (var run in world.Query<ArenaRunComponent, ECS_Base.Mechanics.Difficulty.Components.DifficultyTierComponent>().ToList())
                    {
                        var tier = world.GetComponent<ECS_Base.Mechanics.Difficulty.Components.DifficultyTierComponent>(run);
                        tier.Cleared = true; tier.UnlockedTier = 4;
                        world.AddComponent(run, tier);
                    }
                    goto case "gameover";
                case "gameover":
                    // A real death: CombatSystem ends the run (reward, defeat record) the next frame.
                    foreach (var player in world.Query<PlayerComponent, StatsComponent>().ToList())
                    {
                        var stats = world.GetComponent<StatsComponent>(player);
                        stats.Health = 0f; stats.IsInvulnerable = false;
                        world.AddComponent(player, stats);
                    }
                    return true;
                case "sandbox":
                case "sandbox-upgrades":
                case "sandbox-hub":
                case "sandbox-spawn":
                case "sandbox-player":
                case "sandbox-arena":
                case "sandbox-features":
                case "sandbox-weapons":
                case "sandbox-abilities":
                    foreach (var entity in world.Query<ArenaDebugSandboxComponent>().ToList())
                    {
                        var sandbox = world.GetComponent<ArenaDebugSandboxComponent>(entity);
                        if (!sandbox.Active) ArenaSandboxTools.Begin(world, ref sandbox);
                        sandbox.Active = true; sandbox.MenuOpen = true; sandbox.Page = SandboxPage(key); sandbox.Selection = 0;
                        world.AddComponent(entity, sandbox);
                    }
                    SetHome(world, open: false);
                    return true;
            }
            return false;
        }

        private static void OpenFrontEnd(World world, string key)
        {
            int screen = FrontEndScreen(key);
            if (screen == 0 || ArenaMetaSystem.IsRecordsScreen(screen)) { OpenRecords(world, screen); return; }
            if (screen == ArenaMetaSystem.SettingsScreen)
            {
                int category = key switch { "settings-audio" => ArenaMetaSystem.CategoryAudio, "settings-controls" => ArenaMetaSystem.CategoryControls, "settings-accessibility" => ArenaMetaSystem.CategoryAccessibility, _ => ArenaMetaSystem.CategoryDisplay };
                OpenSettings(world, ECS_Base.Mechanics.UI.Systems.UISettingsNavigation.FirstRow(ArenaMetaSystem.SettingsCategoryOf, ArenaMetaSystem.SettingsEntryCount, category));
                return;
            }
            bool arcade = key != "storyloadout" && (screen == 1 || screen == 2 || screen == 3 || screen == 4 || screen == 5 || screen == ArenaMetaSystem.VoltageScreen || screen == ArenaMetaSystem.ShipScreen || screen == ArenaMetaSystem.ChallengeScreen);
            bool story = (screen >= 13 && !arcade) || key == "storyloadout";
            if (arcade) { OpenArcadeEconomy(world, screen, key); return; }
            if (story) PrepareStory(world, key);
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                meta.HomeOpen = true;
                if (story) ArenaMetaSystem.ShowStoryScreen(ref meta, screen);
                // The Story loadout with an Arcade-only pick equipped (BURST SHOT): it shows the printed stand-in it flies with.
                if (key == "storyloadout") meta.PrimaryWeapon = ArenaLoadoutWeapon.BurstShot;
                else
                {
                    meta.FrontEndScreen = 0; meta.MenuHistoryCount = 0;
                    ArenaMetaSystem.PushMenuScreen(ref meta, 7);
                    if (screen != 7) ArenaMetaSystem.PushMenuScreen(ref meta, screen);
                }
                meta.MenuSelection = 0;
                world.AddComponent(entity, meta);
            }
            if (screen == ArenaMetaSystem.CodexPageScreen) ArenaMetaSystem.CodexPage = CodexPageIndex(key.Substring(6));
            if (screen == 16) ArenaMetaSystem.PrinterTab = key == "printer-abilities" ? 1 : key == "printer-attachments" ? 2 : 0;
            if (screen == ArenaMetaSystem.MedalsScreen) ArenaMetaSystem.MedalPage = key == "medals-expert" ? ArenaMetaSystem.MedalPageExpert : key == "medals-rewards" ? ArenaMetaSystem.MedalPageRewards : ArenaMetaSystem.MedalPageStory;
        }

        /// <summary>
        /// Home and the RECORDS screens, with plausible progress (sandboxed save): the Arcade economy above, a handful of
        /// achievements earned today, and a few runs on the ARCADE boards.
        /// </summary>
        private static void OpenRecords(World world, int screen)
        {
            if (screen != 0) PrepareRecords();
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                meta.HomeOpen = true;
                meta.FrontEndScreen = 0; meta.MenuHistoryCount = 0;
                if (screen != 0) ArenaMetaSystem.PushMenuScreen(ref meta, ArenaMetaSystem.AchievementsScreen);
                if (screen == ArenaMetaSystem.LeaderboardsScreen) ArenaMetaSystem.PushMenuScreen(ref meta, screen);
                meta.MenuSelection = screen == 0 ? ArenaMetaSystem.HomeRecordsEntry : 0;
                world.AddComponent(entity, meta);
            }
            ArenaMetaSystem.LeaderboardPage = 0;
        }

        private static void PrepareRecords()
        {
            if (ArenaAchievementProgress.Store is not ECS_Base.Mechanics.SaveLoad.FileTextSaveStore) return;
            PrepareArcadeEconomy();
            var achievements = ArenaAchievementProgress.Data;
            achievements.CaughtUp = true; // dated today, no toasts here
            ArenaAchievementProgress.Evaluate(achievements, ArenaAchievementProgress.GatherFacts(), ECS_Base.Mechanics.RunModes.Data.DateSeed.Today());
            ArenaAchievementProgress.Persist();
            var boards = ArenaLeaderboards.Data;
            if (boards.Top(ArenaLeaderboards.ArcadeKey(0)).Count < 5)
            {
                (int score, int wave, string ship, int seconds, int daysAgo)[] runs =
                {
                    (48210, 17, "PRISM", 702, 0), (41150, 15, "NEEDLE", 655, 1), (33980, 13, "VECTOR", 540, 3),
                    (27410, 11, "ECHO", 471, 3), (19005, 9, "VECTOR", 360, 6), (12440, 7, "VECTOR", 251, 9),
                };
                var today = DateTime.Now.Date;
                foreach (var r in runs)
                    ArenaLeaderboards.Submit(boards, ArenaMode.Arcade, 0, new ECS_Base.Mechanics.Leaderboards.Data.LeaderboardEntry
                    {
                        Score = r.score, Wave = r.wave, Tag = r.ship, Seconds = r.seconds,
                        Date = ECS_Base.Mechanics.RunModes.Data.DateSeed.DayOf(today.AddDays(-r.daysAgo)),
                    });
                ArenaLeaderboards.Persist();
            }
        }

        /// <summary>
        /// Arcade economy screens with plausible progress (sandboxed save): CORE to spend, a few modules at ranks 1-3,
        /// VOLTAGE unlocked to tier 4 with tier 2 selected and some best scores.
        /// </summary>
        private static void PrepareArcadeEconomy()
        {
            // Only the running game (autoplay: a sandboxed copy of the saves). Tests share the in-memory progress: leave it alone.
            if (ArenaArcadeProgress.Store is not ECS_Base.Mechanics.SaveLoad.FileTextSaveStore) return;
            var data = ArenaArcadeProgress.Data;
            int[] ranks = { 3, 2, 1, 1, 0, 2, 0, 1, 1, 3, 1, 1, 2, 0, 1, 2, 1 }; // the 2026-12-16 modules too (all but ABILITY OVERFLOW)
            for (int i = 0; i < ranks.Length && i < data.ModuleRanks.Length; i++) data.ModuleRanks[i] = Math.Max(data.ModuleRanks[i], ranks[i]);
            var record = data.Voltage;
            record.UnlockedTier = Math.Max(record.UnlockedTier, 4);
            record.SelectedTier = 2;
            record.RecordScore(0, 48210); record.RecordScore(1, 39575); record.RecordScore(2, 27140); record.RecordScore(3, 9860);
            PrepareChallenges();
            // Ships: NEEDLE, ECHO and PRISM found, ANCHOR and TETHER still locked (their challenges show), PRISM flying.
            if (ArenaShipProgress.Store is ECS_Base.Mechanics.SaveLoad.FileTextSaveStore)
            {
                ArenaShipProgress.Unlock(ArenaShip.Needle);
                ArenaShipProgress.Unlock(ArenaShip.Echo);
                ArenaShipProgress.Unlock(ArenaShip.Prism);
                ArenaShipProgress.Select(ArenaShip.Prism);
            }
        }

        /// <summary>
        /// Challenge screens with a plausible early player (sandboxed save): four challenges done, some lifetime and best-run
        /// progress, nothing kept from before challenges, so locked cards show.
        /// </summary>
        private static void PrepareChallenges()
        {
            if (ArenaChallengeProgress.Store is not ECS_Base.Mechanics.SaveLoad.FileTextSaveStore) return;
            ArenaChallengeProgress.ResetToFresh();
            var data = ArenaChallengeProgress.Data;
            foreach (var id in new[] { "spread-60-kills", "burst-wave-4", "repulse-clean-wave", "ricochet-watcher" }) data.Completed.Add(id);
            void Set(string key, int value) => data.Lifetime[key] = value;
            Set(ArenaChallenges.Counters.Kills, 184); Set(ArenaChallenges.Counters.Hits, 9); Set(ArenaChallenges.Counters.Grazes, 64);
            Set(ArenaChallenges.Counters.Bosses, 1);
            string Best(string counter) => ECS_Base.Mechanics.Challenges.Data.ChallengeRecord.BestKey(counter);
            Set(Best(ArenaChallenges.Counters.Dashes), 26); Set(Best(ArenaChallenges.Counters.AbilityUses), 5); Set(Best(ArenaChallenges.Counters.Grazes), 11);
            Set(Best(ArenaChallenges.Counters.Rewrites), 2); Set(Best(ArenaChallenges.Counters.CleanWaves), 3); Set(Best(ArenaChallenges.Counters.AlliesAtOnce), 2);
            Set(Best(ArenaChallenges.Counters.Kills), 71); Set(Best(ArenaChallenges.Counters.Wave), 9);
            Set(ECS_Base.Mechanics.Challenges.Data.ChallengeRecord.LevelKey(Best(ArenaChallenges.Counters.Kills), 1), 96);
            Set(ECS_Base.Mechanics.Challenges.Data.ChallengeRecord.LevelKey(Best(ArenaChallenges.Counters.Wave), 1), 9);
            ArenaChallengeProgress.Persist();
        }

        private static bool ModifierFlagsHas(int mask, int bit) => (mask & (1 << bit)) != 0;

        private static void OpenArcadeEconomy(World world, int screen, string key = null)
        {
            PrepareArcadeEconomy();
            if (key == "modes") PrepareModes();
            ArenaMetaSystem.ShowRunSetup(key == "runsetup" || key == "modes"); // MODE and VOLTAGE live in the RUN SETUP panel
            var ranks = ArenaArcadeProgress.Data.ModuleRanks;
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                meta.HomeOpen = true;
                meta.Currency = Math.Max(meta.Currency, 1240);
                for (int i = 0; i < ranks.Length; i++) if (ranks[i] > 0) meta.UnlockedMetaMask |= 1 << i;
                meta.FrontEndScreen = 0; meta.MenuHistoryCount = 0;
                ArenaMetaSystem.PushMenuScreen(ref meta, 1);
                if (screen != 1) ArenaMetaSystem.PushMenuScreen(ref meta, screen);
                if (screen == 1 || screen == 2 || screen == 3 || screen == ArenaMetaSystem.ChallengeScreen)
                {
                    // Starters on (the rest of the kit is still locked on this demo save).
                    meta.PrimaryWeapon = ArenaLoadoutWeapon.SingleShot; meta.SecondaryWeapon = ArenaLoadoutWeapon.RayGun; meta.Ability = ArenaLoadoutAbility.Bomb;
                }
                if (screen == 2 || screen == 3) meta.InventorySlot = 0;
                // A few of the 2026-12-16 modules equipped, so the loadout shows them lit.
                foreach (var module in new[] { ArenaMetaUpgrade.LongDash, ArenaMetaUpgrade.DashCharge, ArenaMetaUpgrade.Reroll })
                    if (ModifierFlagsHas(meta.UnlockedMetaMask, (int)module)) meta.EquippedMetaMask |= 1 << (int)module;
                meta.MenuSelection = key == "modes" || key == "runsetup" ? ArenaMetaSystem.LoadoutModeEntry : screen == 4 ? 2 : screen == 1 ? ArenaMetaSystem.LoadoutVoltageEntry : screen == 5 ? 1
                    : screen == ArenaMetaSystem.ShipScreen ? (int)ArenaShipProgress.Selected
                    : screen == 2 ? (int)ArenaLoadoutWeapon.Piercer : screen == 3 ? (int)ArenaLoadoutAbility.Shield
                    : screen == ArenaMetaSystem.ChallengeScreen ? 0 : ArenaArcadeProgress.Data.Voltage.SelectedTier;
                world.AddComponent(entity, meta);
            }
        }

        /// <summary>
        /// The MODE row with plausible progress (sandboxed save): BOSS RUSH unlocked with a best, BLITZ still locked, today's
        /// DAILY attempt ready; DAILY selected unless the scenario already picked a mode.
        /// </summary>
        private static void PrepareModes()
        {
            if (ArenaArcadeProgress.Store is not ECS_Base.Mechanics.SaveLoad.FileTextSaveStore) return;
            var data = ArenaArcadeProgress.Data;
            ArenaChallengeProgress.Data.Grant(ArenaModes.Reward(ArenaMode.BossRush));
            ArenaChallengeProgress.Persist();
            data.RecordModeScore(ArenaMode.BossRush, 6420);
            if (data.SelectedMode == ArenaModes.Get(ArenaMode.Arcade).Key) data.SelectedMode = ArenaModes.Get(ArenaMode.Daily).Key;
            ArenaArcadeProgress.Persist();
        }

        /// <summary>Index of the Codex page whose id is <paramref name="pageId"/> ("enemies", "bosses", ...), 0 if unknown.</summary>
        public static int CodexPageIndex(string pageId)
        {
            var pages = ECS_Base.Mechanics.VectorArena.Codex.VectorCodexContent.Pages;
            for (int i = 0; i < pages.Count; i++) if (pages[i].Category.Id == pageId) return i;
            return 0;
        }

        /// <summary>Story context for the story screens: in a story run, two missions cleared, SP to spend, a few prints.</summary>
        private static void PrepareStory(World world, string key)
        {
            if (!ArenaStorySystem.IsInStoryRun(world))
            {
                var save = StoryProgress.Save;
                var campaign = StoryProgress.Campaign;
                if (!StoryProgress.IsCompleted(save, campaign, 0))
                    StoryProgress.Complete(save, campaign, 0, 94f, StoryProgress.BonusClear | StoryProgress.BonusFleetIntact | StoryProgress.BonusPar);
                if (!StoryProgress.IsCompleted(save, campaign, 1))
                    StoryProgress.Complete(save, campaign, 1, 71f, StoryProgress.BonusClear | StoryProgress.BonusFleetIntact);
                ArenaStorySystem.OpenStory(world);
                ArenaStorySystem.SelectMission(world, Math.Min(2, Math.Max(0, campaign.Count - 1)));
            }
            foreach (var entity in world.Query<ArenaStoryComponent>().ToList())
            {
                var story = world.GetComponent<ArenaStoryComponent>(entity);
                story.InRun = true;
                story.SkillPoints = Math.Max(story.SkillPoints, 5);
                story.ShipHullLevel = Math.Max(story.ShipHullLevel, 1);
                story.UnlockedWeaponsMask |= 0b11;    // single shot + spread
                story.UnlockedAbilitiesMask |= 0b1;
                story.UnlockedAttachmentsMask |= 0b1;
                if (key == "debrief")
                {
                    story.LastCompletedMission = Math.Max(0, story.Mission - 1);
                    story.LastMissionTime = 96.4f; story.LastMissionKills = 47;
                    story.LastMissionStartShips = 3; story.LastMissionShipsLeft = 2;
                    story.LastBonusMask = StoryProgress.BonusClear | StoryProgress.BonusPar; story.LastPaidBefore = StoryProgress.BonusClear;
                    story.LastMissionEarnedSP = 1; story.LastBestTime = 94f;
                }
                if (key == "failed") story.Failed = true;
                world.AddComponent(entity, story);
                if (key == "debrief") world.AddComponent(entity, StoryMedalFootage.SampleDebrief(story.LastCompletedMission)); // round 2: medal strip
            }
        }

        private static void SetHome(World world, bool open)
        {
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                meta.HomeOpen = open;
                world.AddComponent(entity, meta);
            }
        }
    }
}
