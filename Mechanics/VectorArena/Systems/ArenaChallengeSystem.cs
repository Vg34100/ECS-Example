using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Challenges.Components;
using ECS_Base.Mechanics.Challenges.Data;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Graze.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Arcade challenges in play: turns run state into challenge counters (kills, waves, hits, grazes, dashes, ability uses,
    /// rewrites, bosses...) on the run's <see cref="ChallengeRunComponent"/>, checks the table every frame, unlocks what a
    /// completed challenge gives (a ship goes into vector_ships.json) and shows a toast. Ranked Arcade runs only: Story and
    /// unranked (sandbox) runs never count. Saves on completion, every wave and at game over. Runs after ArenaBossSystem.
    /// </summary>
    public class ArenaChallengeSystem
    {
        /// <summary>Seconds a toast stays up (fade in and out included).</summary>
        public const float ToastSeconds = 3.6f, ToastFade = .3f;

        public void Update(World world, float deltaTime)
        {
            UpdateToast(world, deltaTime);
            if (ArenaStorySystem.IsInStoryRun(world)) return;
            if (!ArenaVoltageRun.TryGetRun(world, out var runEntity, out var run)) return;

            if (!world.TryGetComponent<ChallengeRunComponent>(runEntity, out var challengeRun) || challengeRun.Run == null)
            {
                // A run starts counting the first live frame (BEGIN ENDLESS RUN, or a restart straight into play).
                if (ArenaMetaSystem.IsHomeOpen(world) || run.IsGameOver) return;
                challengeRun = new ChallengeRunComponent(new ChallengeRun(ArenaVoltageRun.ActiveTier(world)));
                world.AddComponent(runEntity, challengeRun);
                world.AddComponent(runEntity, new ArenaChallengeWatchComponent(NewWatch(world, run)));
                return;
            }
            var watch = world.GetComponent<ArenaChallengeWatchComponent>(runEntity).Watch;
            if (watch.Ended) return;
            // Modes: only those whose waves and bosses mean what the challenges say (ARCADE, a ranked DAILY).
            bool counting = !ArenaVoltageRun.IsUnranked(world) && ArenaModeRun.Current(world).CountsChallenges && !ArenaModeRun.IsPractice(world);
            Observe(world, run, challengeRun.Run, watch, counting, deltaTime);
            if (counting) Check(world, challengeRun.Run);
            if (run.IsGameOver)
            {
                watch.Ended = true;
                if (counting) ArenaChallengeProgress.Persist();
            }
        }

        private static ArenaChallengeWatch NewWatch(World world, ArenaRunComponent run)
        {
            var watch = new ArenaChallengeWatch { Kills = run.Kills, Wave = 0 };
            if (TryGetPlayer(world, out var player))
            {
                if (world.TryGetComponent<StatsComponent>(player, out var stats)) watch.Health = stats.Health;
                if (world.TryGetComponent<GrazerComponent>(player, out var grazer)) watch.Grazes = grazer.TotalGrazes;
                if (world.TryGetComponent<ArenaWeaponComponent>(player, out var weapon)) watch.AbilityCooldown = weapon.AbilityCooldown;
                if (world.TryGetComponent<ECS_Base.Mechanics.Combat.Components.AbilityChargesComponent>(player, out var charges)) watch.AbilityExtraUses = charges.Bank.Uses;
            }
            foreach (var ally in world.Query<ArenaRewrittenComponent>()) watch.Rewritten.Add(ally.Id);
            watch.BossUp = ArenaBossSystem.HasBoss(world);
            return watch;
        }

        /// <summary>One frame of observation. With <paramref name="counting"/> false (unranked) only the baselines move.</summary>
        private static void Observe(World world, ArenaRunComponent run, ChallengeRun challengeRun, ArenaChallengeWatch watch, bool counting, float deltaTime)
        {
            var record = ArenaChallengeProgress.Data;
            void Add(string counter, int amount = 1) { if (counting) ChallengeTracker.Add(record, challengeRun, counter, amount); }
            void Max(string counter, int value) { if (counting) ChallengeTracker.Max(record, challengeRun, counter, value); }

            TryGetPlayer(world, out var player);
            bool alive = player != null && world.TryGetComponent<StatsComponent>(player, out var lifeStats) && !lifeStats.IsDead && lifeStats.Health > 0f;

            // Hits: any drop in health (i-frames make one hit one drop).
            if (player != null && world.TryGetComponent<StatsComponent>(player, out var stats))
            {
                if (watch.Health >= 0f && stats.Health < watch.Health - .001f)
                {
                    Add(ArenaChallenges.Counters.Hits);
                    watch.HitThisWave = true;
                    watch.HitThisRun = true;
                    watch.UnhitKills = 0;
                }
                watch.Health = stats.Health;
            }

            // vr2 pacing counters: runs played and seconds flown (the pacing table reads them).
            if (!watch.RunCounted) { watch.RunCounted = true; Add(ArenaChallenges.Counters.Runs); }
            if (alive && !run.IsGameOver && deltaTime > 0f)
            {
                watch.Seconds += deltaTime;
                if (watch.Seconds >= 1f) { int whole = (int)watch.Seconds; watch.Seconds -= whole; Add(ArenaChallenges.Counters.Seconds, whole); }
            }

            int kills = run.Kills - watch.Kills;
            if (kills > 0)
            {
                Add(ArenaChallenges.Counters.Kills, kills);
                if (ArenaPrism.LivingAllies(world) >= ArenaShipTuning.PrismChallengeAllies) Add(ArenaShipTuning.PrismChallengeCounter, kills); // PRISM's challenge
                watch.UnhitKills += kills;
                Max(ArenaChallenges.Counters.UnhitKills, watch.UnhitKills);
            }
            watch.Kills = run.Kills;

            if (run.Wave > watch.Wave)
            {
                if (watch.Wave >= 1 && !watch.HitThisWave && alive) Add(ArenaChallenges.Counters.CleanWaves);
                watch.HitThisWave = false;
                watch.Wave = run.Wave;
                Max(ArenaChallenges.Counters.Wave, run.Wave);
                if (!watch.HitThisRun) Max(ArenaChallenges.Counters.FlawlessWave, run.Wave);
                // vr2 sectors: the sector reached, and a sector seen through to its last wave.
                if (ArenaSectorSystem.SectorsOn(world))
                {
                    int sector = ArenaSectors.IndexForWave(run.Wave);
                    Max(ArenaChallenges.Counters.Sector, sector + 1);
                    if (sector > 0 && run.Wave % ArenaSectors.WavesPerSector == 0) Add(ArenaChallenges.Counters.SectorCleared(ArenaSectors.Definition(sector).Id));
                }
                if (counting && run.Wave > 1) ArenaChallengeProgress.Persist();
            }

            if (player != null)
            {
                if (world.TryGetComponent<GrazerComponent>(player, out var grazer))
                {
                    int grazes = grazer.TotalGrazes >= watch.Grazes ? grazer.TotalGrazes - watch.Grazes : grazer.TotalGrazes; // a swapped grazer restarts at 0
                    if (grazes > 0) Add(ArenaChallenges.Counters.Grazes, grazes);
                    watch.Grazes = grazer.TotalGrazes;
                }
                if (world.TryGetComponent<ArenaDashComponent>(player, out var dash))
                {
                    if (dash.ActiveTime > 0f && watch.DashActive <= 0f) Add(ArenaChallenges.Counters.Dashes);
                    watch.DashActive = dash.ActiveTime;
                }
                if (world.TryGetComponent<ArenaWeaponComponent>(player, out var weapon))
                {
                    // The ability cooldown only ever jumps up when the ability fires.
                    if (weapon.AbilityCooldown > watch.AbilityCooldown + .05f) Add(ArenaChallenges.Counters.AbilityUses);
                    watch.AbilityCooldown = weapon.AbilityCooldown;
                }
                if (world.TryGetComponent<ECS_Base.Mechanics.Combat.Components.AbilityChargesComponent>(player, out var charges))
                {
                    for (int use = watch.AbilityExtraUses; use < charges.Bank.Uses; use++) Add(ArenaChallenges.Counters.AbilityUses);
                    watch.AbilityExtraUses = charges.Bank.Uses;
                }
            }

            int allies = 0;
            foreach (var ally in world.Query<ArenaRewrittenComponent, ConvertedComponent>())
            {
                if (world.GetComponent<ConvertedComponent>(ally).Free) continue; // pieces riding along with a whole-unit rewrite
                allies++;
                if (watch.Rewritten.Add(ally.Id)) Add(ArenaChallenges.Counters.Rewrites);
            }
            Max(ArenaChallenges.Counters.AlliesAtOnce, allies);

            // A boss that was up and is gone while the player lives was defeated: the boss of the wave that spawned it.
            bool bossUp = ArenaBossSystem.HasBoss(world);
            if (watch.BossUp && !bossUp && alive && !run.IsGameOver && run.BossSpawnedWave >= 5)
            {
                var kind = watch.LastBossKind ?? ArenaModeRun.BossForWave(world, run.BossSpawnedWave);
                Add(ArenaChallenges.Counters.Boss(kind));
                Add(ArenaChallenges.Counters.Bosses);
                if (ArenaHardMode.BossesHardAtWave(world, run.BossSpawnedWave)) Add(ArenaChallenges.Counters.HardBosses);
            }
            watch.BossUp = bossUp;
            if (bossUp)
                foreach (var bossEntity in world.Query<ArenaBossComponent>()) { watch.LastBossKind = world.GetComponent<ArenaBossComponent>(bossEntity).Kind; break; }
            else watch.LastBossKind = null;
        }

        /// <summary>
        /// vr2: another system reports a counter (an event got through, an elite destroyed). Counts only where challenges
        /// count (ranked ARCADE / DAILY run, not Story or the sandbox).
        /// </summary>
        internal static void Report(World world, string counter, int amount = 1, bool highWater = false)
        {
            if (ArenaStorySystem.IsInStoryRun(world) || ArenaVoltageRun.IsUnranked(world) || !ArenaModeRun.Current(world).CountsChallenges || ArenaModeRun.IsPractice(world)) return;
            var run = CurrentRun(world);
            if (run == null) return;
            if (highWater) ChallengeTracker.Max(ArenaChallengeProgress.Data, run, counter, amount);
            else ChallengeTracker.Add(ArenaChallengeProgress.Data, run, counter, amount);
        }

        /// <summary>Completes whatever is reached: unlock, log, toast, save.</summary>
        internal static void Check(World world, ChallengeRun challengeRun)
        {
            var done = ChallengeTracker.Evaluate(ArenaChallenges.Book, ArenaChallengeProgress.Data, challengeRun);
            if (done.Count == 0) return;
            foreach (var challenge in done)
            {
                if (ArenaChallenges.TryDecode(challenge.RewardId, out _, out _, out var ship) && ship.HasValue) ArenaShipProgress.Unlock(ship.Value);
                int core = ArenaChallenges.CoreOf(challenge.RewardId);
                if (core > 0) lock (ArenaChallengeProgress.Data) ArenaChallengeProgress.Data.PendingCore += core; // paid at the next ranked game over
                Console.WriteLine($"[challenge] completed {challenge.Id}: {ArenaModes.RewardName(challenge.RewardId)}{(core > 0 ? "" : " unlocked")}");
                EnqueueToast(world, challenge.Id);
            }
            if (!VectorAudioService.PlayJingle(JingleKind.Unlock)) VectorAudioService.PlayUpgrade(); // round 1: unlock jingle
            ArenaChallengeProgress.Persist();
        }

        internal static void EnqueueToast(World world, string challengeId)
        {
            var queue = Toast(world);
            if (IsCoreGoal(challengeId)) { queue.Pending.Enqueue(challengeId); return; }
            // vr2: an unlock goes ahead of CORE goal toasts (one showing goes back in line after it).
            var rest = queue.Pending.ToList();
            queue.Pending.Clear();
            var goals = rest.Where(IsCoreGoal).ToList();
            foreach (var id in rest.Where(id => !IsCoreGoal(id))) queue.Pending.Enqueue(id);
            queue.Pending.Enqueue(challengeId);
            if (queue.Current != null && IsCoreGoal(queue.Current)) { goals.Insert(0, queue.Current); queue.Current = null; queue.Time = 0f; }
            foreach (var id in goals) queue.Pending.Enqueue(id);
        }

        private static bool IsCoreGoal(string challengeId) => ArenaChallenges.IsCoreReward(ArenaChallenges.Book.Get(challengeId)?.RewardId);

        private static ArenaChallengeToastQueue Toast(World world)
        {
            foreach (var entity in world.Query<ArenaChallengeToastComponent>())
                return world.GetComponent<ArenaChallengeToastComponent>(entity).Queue;
            var toast = world.CreateEntity();
            var queue = new ArenaChallengeToastQueue();
            world.AddComponent(toast, new ArenaChallengeToastComponent(queue));
            world.AddComponent(toast, new UITitleCardComponent(VectorHudLayout.ChallengeToast));
            return queue;
        }

        /// <summary>Shows queued toasts one after another over live play (hidden behind menus, paused while home is open).</summary>
        private static void UpdateToast(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaChallengeToastComponent, UITitleCardComponent>().ToList())
            {
                var queue = world.GetComponent<ArenaChallengeToastComponent>(entity).Queue;
                var card = world.GetComponent<UITitleCardComponent>(entity);
                bool showing = !ArenaMetaSystem.IsHomeOpen(world) && !ArenaStorySystem.IsInStoryRun(world);
                if (queue.Current == null && queue.Pending.Count > 0) { queue.Current = queue.Pending.Dequeue(); queue.Time = 0f; }
                if (queue.Current != null && showing)
                {
                    queue.Time += deltaTime;
                    if (queue.Time >= ToastSeconds) { queue.Current = null; queue.Time = 0f; }
                }
                var challenge = queue.Current != null ? ArenaChallenges.Book.Get(queue.Current) : null;
                card.Visible = showing && challenge != null;
                if (challenge != null)
                {
                    bool goal = ArenaChallenges.IsCoreReward(challenge.RewardId);
                    card.Kicker = goal ? "GOAL COMPLETE" : "CHALLENGE COMPLETE";
                    card.Title = ArenaModes.RewardName(challenge.RewardId) + (goal ? "" : " UNLOCKED");
                    card.Subtitle = challenge.Text;
                    card.Accent = ArenaMetaSystem.RewardColor(challenge.RewardId);
                    card.Alpha = ToastAlpha(queue.Time);
                    card.Icons = Array.Empty<UIPreviewShape>();
                }
                world.AddComponent(entity, card);
            }
        }

        public static float ToastAlpha(float time) =>
            MathHelper.Clamp(Math.Min(time / ToastFade, (ToastSeconds - time) / ToastFade), 0f, 1f);

        /// <summary>The challenges completed in this world's current run (game over banner).</summary>
        public static string[] CompletedThisRun(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent, ChallengeRunComponent>())
                return world.GetComponent<ChallengeRunComponent>(entity).Run?.CompletedThisRun.ToArray() ?? Array.Empty<string>();
            return Array.Empty<string>();
        }

        /// <summary>The current run's challenge counters (null outside a counted run).</summary>
        public static ChallengeRun CurrentRun(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent, ChallengeRunComponent>())
                return world.GetComponent<ChallengeRunComponent>(entity).Run;
            return null;
        }

        private static bool TryGetPlayer(World world, out Entity player)
        {
            foreach (var candidate in world.Query<PlayerComponent, StatsComponent>()) { player = candidate; return true; }
            player = null;
            return false;
        }
    }
}
