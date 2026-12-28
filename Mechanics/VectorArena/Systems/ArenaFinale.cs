using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Difficulty.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// The one place other branches connect to the finish line (vr2-finale merge notes in docs/vector-r2-vr2-finale.md):
    /// the final wave (vr2-sectors' rotation owns it at merge), the loop count (vr2-upgrades' scaling reads it) and the
    /// loop-local wave the boss rotation uses.
    /// </summary>
    public static class ArenaFinaleHooks
    {
        /// <summary>The wave of the final fight in every loop (<c>ArenaBossRotation.FinalWave</c>).</summary>
        public static int FinalWave(World world) => ArenaBossRotation.FinalWave;

        /// <summary>Final bosses beaten this run: 0 in the first loop, 1 after the first LOOP... (endless scaling reads
        /// the run loop through <c>ArenaRunLoops.LoopFor</c>, which the finale sets on LOOP).</summary>
        public static int LoopsCompleted(World world) => ArenaFinale.LoopsCompleted(world);

    }

    /// <summary>
    /// Arcade finish line rules in a live world (data: <see cref="ArenaFinaleRules"/>, <see cref="ArenaLoopModifiers"/>):
    /// whether this run has a finale, the final fight's spawn and pick (random pool / secret), the hooks the run, boss,
    /// score and reward code call, and the CASH OUT / LOOP outcomes. Stages are driven by <see cref="ArenaFinaleSystem"/>.
    /// </summary>
    public static class ArenaFinale
    {
        /// <summary>This run ends at a final fight: ARCADE or DAILY, never Story or the sandbox.</summary>
        public static bool IsActive(World world)
        {
            if (ArenaStorySystem.IsInStoryRun(world) || ArenaSandboxTools.IsActive(world)) return false;
            return ArenaFinaleRules.ModeHasFinale(ArenaModeRun.Mode(world));
        }

        public static bool TryGet(World world, out Entity runEntity, out ArenaFinaleRunComponent state)
        {
            foreach (var entity in world.Query<ArenaRunComponent, ArenaFinaleRunComponent>())
            {
                runEntity = entity;
                state = world.GetComponent<ArenaFinaleRunComponent>(entity);
                return true;
            }
            runEntity = null; state = default;
            return false;
        }

        /// <summary>The run's finale state, created on first use (the run entity is the holder).</summary>
        public static ArenaFinaleRunComponent Ensure(World world, out Entity runEntity)
        {
            if (TryGet(world, out runEntity, out var state)) return state;
            if (!ArenaVoltageRun.TryGetRun(world, out runEntity, out _)) return ArenaFinaleRunComponent.Fresh();
            state = ArenaFinaleRunComponent.Fresh();
            state.CapsulesAtLoopStart = CapsulesCollected(world);
            world.AddComponent(runEntity, state);
            return state;
        }

        public static void Write(World world, Entity runEntity, ArenaFinaleRunComponent state)
        {
            if (runEntity != null) world.AddComponent(runEntity, state);
        }

        public static int LoopsCompleted(World world) => TryGet(world, out _, out var state) ? state.LoopsCompleted : 0;

        public static ulong Stacks(World world) => IsActive(world) && TryGet(world, out _, out var state) ? state.Stacks : 0UL;

        /// <summary>A finale screen (RUN COMPLETE, CASH OUT / LOOP, modifier pick) is open: gameplay pauses.</summary>
        public static bool IsModalOpen(World world) => TryGet(world, out _, out var state) && state.IsModal;

        /// <summary>The run must not move on to the next wave (the final boss is down and the player has not chosen yet).</summary>
        public static bool HoldsRun(World world) =>
            TryGet(world, out _, out var state) && state.Stage is ArenaFinaleStage.Defeated or ArenaFinaleStage.Victory or ArenaFinaleStage.Choice
                or ArenaFinaleStage.Pick or ArenaFinaleStage.CashedOut;

        /// <summary>Wave inside the current loop: wave - loops x final wave (1-based).</summary>
        public static int LocalWave(World world, int wave)
        {
            if (!IsActive(world)) return wave;
            int final = Math.Max(5, ArenaFinaleHooks.FinalWave(world));
            int loops = LoopsCompleted(world);
            int local = wave - loops * final;
            return local >= 1 ? local : wave;
        }

        /// <summary>The run is on its final wave (in any loop).</summary>
        public static bool IsFinalWave(World world, int wave) => IsActive(world) && wave > 0 && LocalWave(world, wave) == ArenaFinaleHooks.FinalWave(world);

        /// <summary>
        /// ArenaRunSystem: a new wave's enemy count. The final wave has none (the final fight is the wave); otherwise SWARM
        /// stacks multiply it.
        /// </summary>
        public static int AdjustWaveSize(World world, int wave, int count)
        {
            if (!IsActive(world)) return count;
            if (IsFinalWave(world, wave)) return 0;
            float swarm = ArenaLoopModifiers.Product(Stacks(world), ArenaLoopModifier.Swarm);
            return swarm != 1f ? (int)MathF.Ceiling(count * swarm) : count;
        }

        /// <summary>Score multiplier from the picked loop modifiers (1 without).</summary>
        public static float ScoreMultiplier(World world) => ArenaLoopModifiers.ScoreMultiplier(Stacks(world));

        /// <summary>CORE multiplier from the picked loop modifiers (1 without).</summary>
        public static float CoreMultiplier(World world) => ArenaLoopModifiers.CoreMultiplier(Stacks(world));

        /// <summary>Enemy shot speed from OVERCLOCK (1 without).</summary>
        public static float EnemyShotSpeed(World world) => ArenaLoopModifiers.Product(Stacks(world), ArenaLoopModifier.Overclock);

        /// <summary>
        /// The run's end-of-run CORE with the finish line: the base reward times the loop CORE multiplier, plus the
        /// completion CORE banked by each final boss beaten (times the multiplier too). Used by the results reward.
        /// </summary>
        public static int ApplyToReward(World world, int baseReward)
        {
            if (!TryGet(world, out _, out var state)) return baseReward;
            float multiplier = ArenaLoopModifiers.CoreMultiplier(state.Stacks);
            return (int)MathF.Round((baseReward + state.BankedCompletionCore) * multiplier);
        }

        /// <summary>HUD tag: "LOOP 2" in front of the rest once the first final boss is beaten.</summary>
        public static string LoopTag(World world, string rest)
        {
            int loops = IsActive(world) ? LoopsCompleted(world) : 0;
            // Between the final boss's defeat and the pick, the run is still on the loop it just cleared.
            if (loops > 0 && TryGet(world, out _, out var state) && state.Stage is ArenaFinaleStage.Defeated or ArenaFinaleStage.Victory
                    or ArenaFinaleStage.Choice or ArenaFinaleStage.Pick or ArenaFinaleStage.CashedOut) loops--;
            if (loops <= 0) return rest;
            string loop = $"LOOP {loops + 1}";
            return string.IsNullOrEmpty(rest) ? loop : $"{loop}  ·  {rest}";
        }

        /// <summary>Tag under the boss bar: "FINAL FIGHT" / "SECRET FIGHT" (with the loop) during the final fight, else <see cref="LoopTag"/>.</summary>
        public static string BossTag(World world, string rest)
        {
            if (!IsActive(world) || !TryGet(world, out _, out var state) || state.Stage != ArenaFinaleStage.Fighting) return LoopTag(world, rest);
            string fight = state.FinalIsSecret ? "SECRET FIGHT" : "FINAL FIGHT";
            return state.LoopsCompleted > 0 ? $"LOOP {state.LoopsCompleted + 1}  \u00B7  {fight}" : fight;
        }

        /// <summary>Repair capsules collected this run (ArenaHealthDrops state).</summary>
        public static int CapsulesCollected(World world)
        {
            foreach (var entity in world.Query<ArenaHealthDropStateComponent>()) return world.GetComponent<ArenaHealthDropStateComponent>(entity).Collected;
            return 0;
        }

        /// <summary>
        /// The secret fight's condition for this loop: a mode with repair capsules, enough of the loop really played, and no
        /// capsule collected since the loop started.
        /// </summary>
        public static bool SecretConditionMet(World world, in ArenaFinaleRunComponent state)
        {
            if (!ArenaFinaleRules.ModeHasSecret(ArenaModeRun.Mode(world)) || !ArenaHealthDrops.IsOn(world)) return false;
            if (state.WavesPlayedThisLoop < ArenaFinaleRules.SecretMinWavesPlayed) return false;
            return CapsulesCollected(world) == state.CapsulesAtLoopStart;
        }

        /// <summary>The hint line may play: the condition holds so far (it only fails by collecting a capsule).</summary>
        public static bool SecretStillPossible(World world, in ArenaFinaleRunComponent state)
        {
            if (!ArenaFinaleRules.ModeHasSecret(ArenaModeRun.Mode(world)) || !ArenaHealthDrops.IsOn(world)) return false;
            if (CapsulesCollected(world) != state.CapsulesAtLoopStart) return false;
            // On track to have played enough of the loop by the final wave.
            int wavesLeft = ArenaFinaleHooks.FinalWave(world) - ArenaFinaleRules.HintWave;
            return state.WavesPlayedThisLoop + wavesLeft >= ArenaFinaleRules.SecretMinWavesPlayed;
        }

        /// <summary>Which final boss this loop gets: forced (footage), the secret one when earned, else the random pool (DAILY: the day's stream).</summary>
        public static ArenaBossKind PickFinal(World world, in ArenaFinaleRunComponent state, out bool secret)
        {
            secret = false;
            if (state.ForcedFinal.HasValue)
            {
                secret = state.ForcedFinal.Value == ArenaFinaleRules.SecretBoss;
                return state.ForcedFinal.Value;
            }
            if (SecretConditionMet(world, state)) { secret = true; return ArenaFinaleRules.SecretBoss; }
            var pool = ArenaFinaleRules.RandomPool();
            var random = ArenaModeRun.WaveRandom(world) ?? WorldRandom.Get(world);
            return pool[random.Next(pool.Length)];
        }

        /// <summary>
        /// ArenaBossSystem: on the final wave, spawns the final fight instead of the rotation boss. True when this wave
        /// belongs to the finale (spawned now or already).
        /// </summary>
        public static bool TrySpawnFinal(World world, Rectangle arena, int wave)
        {
            if (!IsFinalWave(world, wave)) return false;
            var state = Ensure(world, out var runEntity);
            if (state.FinalWaveSpawned == wave) return true;
            var kind = PickFinal(world, state, out bool secret);
            var boss = ArenaFinaleBosses.Spawn(world, arena, kind, state.LoopsCompleted, secret);
            state.FinalWaveSpawned = wave;
            state.FinalBossId = boss?.Id ?? 0;
            state.FinalKind = kind;
            state.FinalIsSecret = secret;
            state.Stage = ArenaFinaleStage.Fighting;
            state.StageTimer = 0f;
            string twist = ArenaFinaleRules.TwistLine(kind, state.LoopsCompleted);
            ShowBanner(ref state, secret ? "SECRET FIGHT" : "FINAL WAVE",
                string.IsNullOrEmpty(twist) ? ArenaBossArchetypes.Boss(kind).Name : $"{ArenaBossArchetypes.Boss(kind).Name}  \u00B7  {twist.TrimEnd('.').ToUpperInvariant()}",
                secret ? ArenaFinaleTuning.Rainbow[5] : new Color(255, 214, 120));
            Write(world, runEntity, state);
            Console.WriteLine($"[finale] wave {wave}: {kind}{(secret ? " (secret)" : "")}, loop {state.LoopsCompleted + 1}");
            return true;
        }

        public static void ShowBanner(ref ArenaFinaleRunComponent state, string title, string sub, Color color)
        {
            state.Banner = title; state.BannerSub = sub; state.BannerColor = color; state.BannerTimer = ArenaFinaleRules.BannerSeconds;
        }

        /// <summary>The final boss is down: bank its CORE, record it, count the loop. Called once (Fighting -> Defeated).</summary>
        public static void OnFinalDefeated(World world, Entity runEntity, ref ArenaFinaleRunComponent state)
        {
            state.LoopsCompleted++;
            state.BankedCompletionCore += ArenaFinaleRules.CompletionCore;
            state.Stage = ArenaFinaleStage.Defeated;
            state.StageTimer = ArenaFinaleRules.VictoryDelay;
            state.FinalBossId = 0;
            bool ranked = !ArenaVoltageRun.IsUnranked(world) && !ArenaModeRun.IsPractice(world);
            int tier = ArenaVoltageRun.ActiveTier(world);
            var mode = ArenaModeRun.Mode(world);
            state.TierCompletedNow = ranked && mode == ArenaMode.Arcade && !ArenaFinaleProgress.Data.TierCompleted(tier);
            if (ranked) ArenaFinaleProgress.NoteBeaten(state.FinalKind, tier, mode, state.LoopsCompleted, state.FinalIsSecret);
            ArenaFinaleBosses.ClearArena(world);
            Console.WriteLine($"[finale] {state.FinalKind} defeated: loop {state.LoopsCompleted} complete{(ranked ? "" : " (unranked)")}");
        }

        /// <summary>CASH OUT: the run ends here (results: RUN COMPLETE).</summary>
        public const string CashOutReason = "RUN COMPLETE";

        public static void CashOut(World world, Entity runEntity, ref ArenaFinaleRunComponent state)
        {
            state.Stage = ArenaFinaleStage.CashedOut;
            Write(world, runEntity, state);
            ArenaModeRun.Finish(world, CashOutReason);
            Console.WriteLine($"[finale] cash out after {state.LoopsCompleted} loop(s)");
        }

        /// <summary>LOOP: rolls the three modifiers on offer.</summary>
        public static void OfferModifiers(World world, ref ArenaFinaleRunComponent state)
        {
            var random = ArenaModeRun.UpgradeRandom(world) ?? WorldRandom.Get(world);
            var offer = ArenaLoopModifiers.Offer(random, state.Stacks, ArenaHealthDrops.IsOn(world));
            state.OfferA = offer.Length > 0 ? (int)offer[0] : -1;
            state.OfferB = offer.Length > 1 ? (int)offer[1] : -1;
            state.OfferC = offer.Length > 2 ? (int)offer[2] : -1;
            state.Selection = 0;
            state.Stage = ArenaFinaleStage.Pick;
        }

        /// <summary>The modifier is picked: it stacks, GLASS HULL bites at once, and the next loop starts (the run moves on).</summary>
        public static void BeginNextLoop(World world, Entity runEntity, ref ArenaFinaleRunComponent state, ArenaLoopModifier? picked)
        {
            if (picked.HasValue)
            {
                state.Stacks = ArenaLoopModifiers.AddStack(state.Stacks, picked.Value);
                if (picked.Value == ArenaLoopModifier.GlassHull) ApplyGlassHull(world);
            }
            state.Stage = ArenaFinaleStage.None;
            state.OfferA = state.OfferB = state.OfferC = -1;
            state.CapsulesAtLoopStart = CapsulesCollected(world);
            state.WavesPlayedThisLoop = 0;
            state.HintShownThisLoop = false;
            SyncRunLoop(world, runEntity, state.LoopsCompleted);
            ShowBanner(ref state, $"LOOP {state.LoopsCompleted + 1}", picked.HasValue ? $"{ArenaLoopModifiers.Get(picked.Value).Name}  ·  THE FINAL FIGHT RETURNS STRONGER" : "THE FINAL FIGHT RETURNS STRONGER",
                new Color(120, 196, 255));
            Console.WriteLine($"[finale] loop {state.LoopsCompleted + 1} begins: {ArenaLoopModifiers.Summary(state.Stacks)} (score x{ArenaLoopModifiers.ScoreMultiplier(state.Stacks):0.00}, CORE x{ArenaLoopModifiers.CoreMultiplier(state.Stacks):0.00})");
        }

        /// <summary>GLASS HULL: max hull -2 (never below 3); health follows down.</summary>
        internal static void ApplyGlassHull(World world)
        {
            float cut = ArenaLoopModifiers.Get(ArenaLoopModifier.GlassHull).Amount;
            if (!ArenaWorld.TryGetPlayer(world, out var player, out _) || !world.TryGetComponent<StatsComponent>(player, out var stats)) return;
            stats.MaxHealth = Math.Max(3f, stats.MaxHealth - cut);
            stats.Health = Math.Min(stats.Health, stats.MaxHealth);
            world.AddComponent(player, stats);
        }

        /// <summary>Footage / tests: forces the next final boss.</summary>
        public static void Force(World world, ArenaBossKind kind)
        {
            var state = Ensure(world, out var runEntity);
            state.ForcedFinal = kind;
            Write(world, runEntity, state);
        }

        /// <summary>Footage / tests: start the run as if <paramref name="loops"/> final bosses were already beaten.</summary>
        public static void SetLoops(World world, int loops)
        {
            var state = Ensure(world, out var runEntity);
            state.LoopsCompleted = Math.Max(0, loops);
            Write(world, runEntity, state);
            SyncRunLoop(world, runEntity, state.LoopsCompleted);
        }

        /// <summary>
        /// Tells vr2-upgrades' endless scaling which loop the run is on (<see cref="ArenaRunLoopComponent"/>, read through
        /// <c>ArenaRunLoops.LoopFor</c>). Before the first LOOP the boss rotation's default stands (loop 0); after
        /// N final bosses (waves 40N+1 on) the run is on loop N, the same numbering as the boss rotation's HARD loop.
        /// </summary>
        internal static void SyncRunLoop(World world, Entity runEntity, int loopsCompleted)
        {
            if (runEntity == null) return;
            if (loopsCompleted <= 0) { world.RemoveComponent<ArenaRunLoopComponent>(runEntity); return; }
            world.AddComponent(runEntity, new ArenaRunLoopComponent(loopsCompleted));
        }

        /// <summary>Screen tour: opens a finale screen over a live run (as if <see cref="ArenaFinaleRules.SecretBoss"/> or the pool's first just died).</summary>
        public static void DebugOpen(World world, ArenaFinaleStage stage)
        {
            var state = Ensure(world, out var runEntity);
            if (state.LoopsCompleted == 0) { state.LoopsCompleted = 1; state.BankedCompletionCore = ArenaFinaleRules.CompletionCore; }
            state.FinalKind = ArenaFinaleRules.RandomPool()[0];
            state.Stage = stage;
            state.StageTimer = 0f;
            state.Selection = stage == ArenaFinaleStage.Choice ? 1 : 0;
            if (stage == ArenaFinaleStage.Pick) OfferModifiers(world, ref state);
            Write(world, runEntity, state);
        }
    }
}
