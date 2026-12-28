using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.RunModes.Components;
using ECS_Base.Mechanics.RunModes.Data;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>The DAILY's fixed kit for a day.</summary>
    public readonly struct ArenaDailyKit
    {
        public readonly ArenaShip Ship;
        public readonly ArenaLoadoutWeapon Primary, Secondary;
        public readonly ArenaLoadoutAbility Ability;
        public ArenaDailyKit(ArenaShip ship, ArenaLoadoutWeapon primary, ArenaLoadoutWeapon secondary, ArenaLoadoutAbility ability)
        { Ship = ship; Primary = primary; Secondary = secondary; Ability = ability; }
    }

    /// <summary>
    /// Arcade modes in a live world: which mode the selection and the run use, starting a run in a mode (seeds, the DAILY
    /// attempt, the BLITZ clock), the mode's boss schedule, seeded streams, payout scale and the run-end rule.
    /// Story and the sandbox always play ARCADE rules (and the sandbox stays unranked).
    /// </summary>
    public static class ArenaModeRun
    {
        public const string WaveStream = "waves", UpgradeStream = "upgrades";
        private const int SaltWorld = 1, SaltBosses = 2, SaltKit = 3;

        // ---------------- selection (the MODE row) ----------------
        public static ArenaMode SelectedMode() => ArenaModes.FromKey(ArenaArcadeProgress.Data.SelectedMode);

        public static bool IsUnlocked(ArenaMode mode)
        {
            var reward = ArenaModes.Get(mode).UnlockReward;
            return string.IsNullOrEmpty(reward) || ArenaChallengeProgress.Data.HasReward(ArenaChallenges.Book, reward);
        }

        /// <summary>The mode a run started now would play: the selected one if unlocked, else ARCADE.</summary>
        public static ArenaMode EffectiveSelectedMode() => IsUnlocked(SelectedMode()) ? SelectedMode() : ArenaMode.Arcade;

        /// <summary>Puts <paramref name="mode"/> on the MODE row (locked modes may be shown; BEGIN refuses them). True when it changed.</summary>
        public static bool Select(ArenaMode mode)
        {
            var data = ArenaArcadeProgress.Data;
            string key = ArenaModes.Get(mode).Key;
            if (data.SelectedMode == key) return false;
            data.SelectedMode = key;
            ArenaArcadeProgress.Persist();
            return true;
        }

        /// <summary>The next mode in table order (wraps).</summary>
        public static ArenaMode Step(ArenaMode mode, int direction) =>
            (ArenaMode)(((int)mode + Math.Sign(direction) + ArenaModes.Count) % ArenaModes.Count);

        // ---------------- the run's mode ----------------
        public static bool TryGet(World world, out Entity entity, out ArenaModeRunComponent mode)
        {
            foreach (var candidate in world.Query<ArenaRunComponent, ArenaModeRunComponent>())
            {
                entity = candidate;
                mode = world.GetComponent<ArenaModeRunComponent>(candidate);
                return true;
            }
            entity = null;
            mode = default;
            return false;
        }

        private static bool ArcadeOnly(World world) => ArenaStorySystem.IsInStoryRun(world) || ArenaSandboxTools.IsActive(world);

        /// <summary>The mode this run plays (ARCADE in Story, in the sandbox and before the run has started).</summary>
        public static ArenaMode Mode(World world) => !ArcadeOnly(world) && TryGet(world, out _, out var mode) ? mode.Mode : ArenaMode.Arcade;

        public static ArenaModeDefinition Current(World world) => ArenaModes.Get(Mode(world));

        /// <summary>The run's mode, or the one a run started now would get (loadout effects applied before the run starts).</summary>
        public static ArenaMode PendingMode(World world)
        {
            if (ArcadeOnly(world)) return ArenaMode.Arcade;
            return TryGet(world, out _, out var mode) ? mode.Mode : EffectiveSelectedMode();
        }

        /// <summary>DAILY practice run (the day's ranked attempt was already used).</summary>
        public static bool IsPractice(World world) => !ArcadeOnly(world) && TryGet(world, out _, out var mode) && mode.Practice;

        /// <summary>Tier a run of <paramref name="mode"/> plays at when <paramref name="selectedTier"/> is chosen (DAILY: always 0).</summary>
        public static int TierFor(ArenaMode mode, int selectedTier) => ArenaModes.Get(mode).UsesVoltage ? selectedTier : 0;

        /// <summary>BEGIN on the Arcade loadout: the selected mode (ARCADE if locked) at the selected tier.</summary>
        public static void BeginRun(World world, int day = 0)
        {
            var mode = EffectiveSelectedMode();
            Begin(world, mode, day);
            ArenaVoltageRun.BeginRun(world, TierFor(mode, ArenaVoltageRun.SelectedTier()));
        }

        /// <summary>
        /// Starts the run in <paramref name="mode"/>: a DAILY seeds the world and its streams from <paramref name="day"/>
        /// (0 = today), draws the day's boss order and uses the day's ranked attempt if it is still there; a timed mode
        /// gets its clock. Replaces any earlier mode on the run.
        /// </summary>
        public static void Begin(World world, ArenaMode mode, int day = 0)
        {
            var definition = ArenaModes.Get(mode);
            foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
            {
                var state = new ArenaModeRunComponent(mode);
                if (definition.Seed == ArenaModeSeed.Date)
                {
                    state.Day = day > 0 ? day : DateSeed.Today();
                    WorldRandom.Seed(world, DateSeed.Seed(state.Day, SaltWorld));
                    RunStreams.Seed(world, WaveStream, DateSeed.Seed(state.Day, WaveStream));
                    RunStreams.Seed(world, UpgradeStream, DateSeed.Seed(state.Day, UpgradeStream));
                    RunStreams.Seed(world, ArenaRunEvents.Stream, DateSeed.Seed(state.Day, ArenaRunEvents.Stream)); // vr2: run events and elites, the same for everyone
                    state.BossOrder = DailyBossOrder(state.Day);
                    if (definition.OneRankedAttemptPerDay)
                    {
                        state.Practice = !ArenaArcadeProgress.Data.Daily.TryStartRanked(state.Day);
                        if (!state.Practice) ArenaArcadeProgress.Persist();
                    }
                }
                else RunStreams.Clear(world);
                world.AddComponent(runEntity, state);
                if (definition.TimeLimit > 0f) world.AddComponent(runEntity, new RunCountdownComponent(definition.TimeLimit));
                else if (world.HasComponent<RunCountdownComponent>(runEntity)) world.RemoveComponent<RunCountdownComponent>(runEntity);
                Console.WriteLine($"[mode] {definition.Name}" + (state.Day > 0 ? $" {DateSeed.Key(state.Day)}{(state.Practice ? " practice" : " ranked")}" : ""));
            }
        }

        /// <summary>A run without a mode yet (restart straight into gameplay) takes the selected one. Never in Story or the sandbox.</summary>
        public static void Ensure(World world, Entity runEntity)
        {
            if (ArcadeOnly(world) || world.HasComponent<ArenaModeRunComponent>(runEntity)) return;
            Begin(world, EffectiveSelectedMode());
        }

        // ---------------- rules ----------------
        /// <summary>The boss a wave schedules in this run's mode (DAILY: the day's shuffled rotation).</summary>
        public static ArenaBossKind BossForWave(World world, int wave)
        {
            // DAILY: the day's order on the first five boss waves of each loop; ECHO, THE CHORUS and the final as usual.
            int slot = ArenaBossRotation.Slot(Math.Max(5, wave));
            if (TryGet(world, out _, out var mode) && !ArcadeOnly(world) && mode.BossOrder != null && mode.BossOrder.Length == ArenaBossSystem.ArcadeBossCount
                && slot >= 0 && slot < ArenaBossSystem.ArcadeBossCount)
                return (ArenaBossKind)mode.BossOrder[slot];
            return ArenaBossSystem.BossForWave(wave);
        }

        /// <summary>The day's boss order: one shuffled pass of the Arcade rotation.</summary>
        public static int[] DailyBossOrder(int day)
        {
            var random = new Random(DateSeed.Seed(day, SaltBosses));
            var order = Enumerable.Range(0, ArenaBossSystem.ArcadeBossCount).ToArray();
            for (int i = order.Length - 1; i > 0; i--) { int j = random.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            return order;
        }

        /// <summary>The day's fixed ship and loadout (two different weapons).</summary>
        public static ArenaDailyKit DailyKit(int day)
        {
            var random = new Random(DateSeed.Seed(day, SaltKit));
            var weapons = ArenaModes.DailyWeapons;
            var abilities = ArenaModes.DailyAbilities;
            var ship = ArenaModes.DailyShips[random.Next(ArenaModes.DailyShips.Length)];
            var primary = weapons[random.Next(weapons.Length)];
            var secondary = weapons[random.Next(weapons.Length - 1)];
            if (secondary == primary) secondary = weapons[weapons.Length - 1];
            return new ArenaDailyKit(ship, primary, secondary, abilities[random.Next(abilities.Length)]);
        }

        /// <summary>The day of the pending DAILY (the run's day, else today).</summary>
        public static int PendingDay(World world) => TryGet(world, out _, out var mode) && mode.Day > 0 ? mode.Day : DateSeed.Today();

        /// <summary>The seeded wave stream of a DAILY (null otherwise: the director uses its own).</summary>
        public static Random WaveRandom(World world) => RunStreams.Get(world, WaveStream);
        /// <summary>The seeded level-up stream of a DAILY (null otherwise).</summary>
        public static Random UpgradeRandom(World world) => RunStreams.Get(world, UpgradeStream);

        /// <summary>The meta save as this run sees it: a fixed-loadout mode (DAILY) ignores the player's modules.</summary>
        public static ArenaMetaProgressionComponent EffectiveMeta(World world, ArenaMetaProgressionComponent meta)
        {
            if (!ArenaModes.Get(PendingMode(world)).FixedLoadout) return meta;
            meta.EquippedMetaMask = 0; meta.FireLevel = 0; meta.HullLevel = 0; meta.BombLevel = 0;
            return meta;
        }

        /// <summary>The Arcade CORE formula scaled for this run's mode.</summary>
        public static int ScaleCore(World world, int arcadeReward) => (int)MathF.Round(arcadeReward * Current(world).CoreScale);

        /// <summary>Ends the run by the mode's own rule (BOSS RUSH cleared, BLITZ time up): game over without a death.</summary>
        public static void Finish(World world, string reason)
        {
            foreach (var entity in world.Query<ArenaRunComponent, ArenaModeRunComponent>().ToList())
            {
                var state = world.GetComponent<ArenaModeRunComponent>(entity);
                state.Finished = true;
                state.FinishReason = reason;
                world.AddComponent(entity, state);
                var run = world.GetComponent<ArenaRunComponent>(entity);
                run.IsGameOver = true;
                world.AddComponent(entity, run);
            }
            foreach (var entity in world.Query<UIModalStateComponent>().ToList())
            {
                var modal = world.GetComponent<UIModalStateComponent>(entity);
                modal.IsOpen = true;
                world.AddComponent(entity, modal);
            }
            Console.WriteLine($"[mode] run finished: {reason}");
        }

        /// <summary>The run ended by its mode's rule (not a death); <paramref name="reason"/> says how.</summary>
        public static bool IsFinished(World world, out string reason)
        {
            reason = null;
            if (!TryGet(world, out _, out var mode) || !mode.Finished) return false;
            reason = mode.FinishReason;
            return true;
        }

        /// <summary>Seconds left on a timed run (null when the run has no clock).</summary>
        public static float? TimeLeft(World world)
        {
            if (ArcadeOnly(world)) return null;
            foreach (var entity in world.Query<ArenaRunComponent, RunCountdownComponent>())
                return world.GetComponent<RunCountdownComponent>(entity).Remaining;
            return null;
        }
    }
}
