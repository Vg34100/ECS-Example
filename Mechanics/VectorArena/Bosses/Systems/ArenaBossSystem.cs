using ECS_Base.Mechanics.VectorArena.Codex;
using ECS_Base.Mechanics.Codex.Components;
using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;

using ECS_Base.Mechanics.Navigation.Components;
namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Schedules boss encounters and owns only boss lifecycle state.</summary>
    public class ArenaBossSystem
    {
        private readonly Rectangle _arena;
        public ArenaBossSystem(Rectangle arena) { _arena = arena; }

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world)) return;
            // The Divider's bar is the summed health of its segments (Hard Mode brood segments are not pool members).
            HealthPoolSystem.Aggregate(world);
            foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(runEntity);
                if (!(ArenaBossRotation.HasBoss(run.Wave) || ArenaFinale.IsFinalWave(world, run.Wave)) || run.SpawnRemaining > 0 || run.BossSpawnedWave == run.Wave || HasBoss(world)) continue;
                // vr2-finale: the final wave spawns the run's final fight (random pool or the secret one); outside ARCADE/DAILY
                // the registered final kind spawns as a plain boss.
                if (!ArenaFinale.TrySpawnFinal(world, _arena, run.Wave))
                    SpawnBoss(world, _arena, ArenaModeRun.BossForWave(world, run.Wave), ArenaHardMode.BossesHardAtWave(world, run.Wave)); // DAILY: the day's order
                run.BossSpawnedWave = run.Wave;
                world.AddComponent(runEntity, run);
            }
            ArenaArcadeEcho.Update(world, _arena); // Arcade ECHO calls in Seekers at half health
            UpdateHardLoop(world, deltaTime);
            // VOLTAGE: the wave-10 boss gone (defeated) clears the run's tier.
            ArenaVoltageRun.CheckCleared(world, HasBoss(world));
        }

        /// <summary>HARD MODE numbers (the Codex shows them): two Watchers at this share of the health each; seconds between
        /// Divider broods and False Mind confusion fields.</summary>
        internal const float HardWatcherHealth = .7f, HardBroodInterval = 8.5f, HardConfuseInterval = 7f;

        /// <summary>Arcade rotation (data: ArenaBossRotation): every 5th wave of a 40-wave loop, Watcher, Divider, False Mind,
        /// King, Insect, ECHO, THE CHORUS, then the loop's final wave (reserved for the Arcade final boss).</summary>
        public static ArenaBossKind BossForWave(int wave) => ArenaBossRotation.ForWave(wave);

        /// <summary>Waves in one pass through the rotation (the Insect closes it on wave 25).</summary>
        public static int LoopWaves => ArenaBossRotation.LastBossWave(0);

        /// <summary>Which pass through the boss rotation <paramref name="wave"/> belongs to (0-based; waves up to 29 are loop 0,
        /// the wave-30 Watcher opens loop 1). Loop 1+ is Hard Mode.</summary>
        public static int LoopForWave(int wave) => ArenaBossRotation.LoopForWave(wave);

        /// <summary>The wave that schedules <paramref name="kind"/> in loop <paramref name="loop"/> (sandbox / dev warp).</summary>
        public static int WaveForBoss(ArenaBossKind kind, int loop = 0) => ArenaBossRotation.WaveFor(kind, loop);

        /// <summary>Seconds the HARD MODE banner stays up.</summary>
        public const float HardLoopBannerSeconds = 4.5f;

        /// <summary>
        /// The end of the first loop: once the wave-25 boss (Insect) has been spawned and is gone, the run enters Hard Mode
        /// (announced once with a banner; the HUD tag shows HARD from then on). Ranked or not, but never in Story or the sandbox.
        /// </summary>
        private static void UpdateHardLoop(World world, float deltaTime)
        {
            if (ArenaStorySystem.IsInStoryRun(world) || ArenaSandboxTools.IsActive(world)) return;
            if (ArenaModeRun.Current(world).Bosses == ArenaModeBosses.Rush) return; // BOSS RUSH ends with the fifth boss
            bool bossUp = HasBoss(world);
            foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(runEntity);
                bool changed = false;
                if (!run.HardLoopReached && !run.IsGameOver && !bossUp && run.BossSpawnedWave >= LoopWaves)
                {
                    run.HardLoopReached = true;
                    // Announced only at the real end of loop 1 (a dev warp straight to a loop-2 wave just enters it).
                    // vr2-finale: after the final fight the finale's own LOOP banner says it (no HARD MODE banner over RUN COMPLETE).
                    if (run.BossSpawnedWave == LoopWaves && ArenaFinale.LoopsCompleted(world) == 0) run.HardLoopBannerRemaining = HardLoopBannerSeconds;
                    changed = true;
                }
                else if (run.HardLoopBannerRemaining > 0f)
                {
                    run.HardLoopBannerRemaining = Math.Max(0f, run.HardLoopBannerRemaining - deltaTime);
                    changed = true;
                }
                if (changed) world.AddComponent(runEntity, run);
            }
        }

        /// <summary>Every boss (the sandbox lists them all).</summary>
        public static int BossCount => Enum.GetValues(typeof(ArenaBossKind)).Length;

        /// <summary>The five classic bosses (DAILY shuffles them on the first five boss waves of each loop).</summary>
        public const int ArcadeBossCount = 5;

        public static bool IsInArcadeRotation(ArenaBossKind kind) => ArenaBossRotation.InRotation(kind);

        /// <summary>
        /// Sandbox / dev warp: a rotation boss is scheduled by moving the run to its wave (the normal spawn path); any
        /// other boss spawns right away and the current wave is marked as having had its boss.
        /// </summary>
        public static void Summon(World world, Rectangle arena, ArenaBossKind kind, bool hard)
        {
            foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(runEntity);
                run.SpawnRemaining = 0;
                // A HARD MODE rotation boss is fought on its loop-2 wave (the wave decides the variant outside the sandbox);
                if (ViaWave(kind, hard)) { run.Wave = WaveForBoss(kind, hard ? 1 : 0); run.BossSpawnedWave = -1; }
                else run.BossSpawnedWave = run.Wave;
                world.AddComponent(runEntity, run);
            }
            if (!ViaWave(kind, hard)) SpawnBoss(world, arena, kind, hard);
        }

        private static bool ViaWave(ArenaBossKind kind, bool hard) => IsInArcadeRotation(kind);

        /// <summary>Spawns the encounter for <paramref name="kind"/>; Hard Mode picks the HARD MODE variant.</summary>
        public static void SpawnBoss(World world, Rectangle arena, ArenaBossKind kind, bool hard)
        {
            hard |= StoryExpert.BossesHard(world); // Story EXPERT MODE: HARD MODE bosses
            switch (kind)
            {
                case ArenaBossKind.Eye: SpawnWatchers(world, arena, hard); break;
                case ArenaBossKind.Worm: SpawnDivider(world, arena, hard); break;
                case ArenaBossKind.Brain: SpawnFalseMind(world, arena, hard); break;
                case ArenaBossKind.Chorus: SpawnChorus(world, arena, hard); break;
                case ArenaBossKind.Echo: ArenaArcadeEcho.Spawn(world, arena, hard); break;
                case ArenaBossKind.Architect:
                case ArenaBossKind.Firewall:
                case ArenaBossKind.PrismQueen: ArenaFinaleBosses.Spawn(world, arena, kind, hard ? 1 : 0, false); break; // vr2-finale (sandbox / warp)
                default: SpawnPatternBoss(world, arena, kind, hard); break;
            }
            if (hard && ArenaHardMode.CreditsHardKills(world))
                foreach (var entity in world.Query<ArenaBossComponent, CodexSubjectComponent>().ToList())
                {
                    var subject = world.GetComponent<CodexSubjectComponent>(entity);
                    if (subject.Seen || !string.IsNullOrEmpty(subject.Variant)) continue;
                    subject.Variant = VectorCodexHooks.HardVariant;
                    world.AddComponent(entity, subject);
                }
        }

        private static void SpawnWatchers(World world, Rectangle arena, bool hard)
        {
            if (!hard) { SpawnWatcher(world, arena, 0f, 1f, 1.4f); return; }
            // Two bodies, one Codex kill: only the first one counts (both are logged as THE WATCHER).
            // HARD MODE: two Watchers, one shoots, one fires rays. Each has 70% health.
            var shooter = SpawnWatcher(world, arena, -150f, HardWatcherHealth, 1.4f);
            world.AddComponent(shooter, new TimedTargetedFireComponent(1.5f, 520f, 1f, 175f, Faction.Player, 1, .16f));
            world.AddComponent(shooter, new AttackWindupComponent(.45f));
            // The second Watcher starts its dash chain later so the two chains interleave.
            var rayer = SpawnWatcher(world, arena, 150f, HardWatcherHealth, 2.3f);
            var second = world.GetComponent<CodexSubjectComponent>(rayer); second.CountsKill = false; world.AddComponent(rayer, second);
            world.AddComponent(rayer, new TimedLineAttackComponent(3.1f, 1200f, 15f, 2f, Faction.Player));
        }

        private static Entity SpawnWatcher(World world, Rectangle arena, float offsetX, float healthScale, float firstDashDelay)
        {
            var boss = CreateBossBody(world, arena, ArenaBossKind.Eye, ArenaBossArchetypes.Boss(ArenaBossKind.Eye), offsetX, healthScale);
            world.AddComponent(boss, new NavigationAssistComponent());
            world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .18f));
            world.AddComponent(boss, new BossPatternRunnerComponent(ArenaBossRecipes.Watcher(), arena, firstDashDelay));
            return boss;
        }

        private static void SpawnFalseMind(World world, Rectangle arena, bool hard)
        {
            var boss = CreateBossBody(world, arena, ArenaBossKind.Brain, ArenaBossArchetypes.Boss(ArenaBossKind.Brain), 0f, 1f);
            world.AddComponent(boss, new NavigationAssistComponent());
            world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .055f, pulseFrequency: 1.35f));
            world.AddComponent(boss, new BossPatternRunnerComponent(ArenaBossRecipes.FalseMind(), arena));
            world.AddComponent(boss, new AttackWindupComponent(.72f)); // driven by the recipe's Windup tells
            world.AddComponent(boss, new ArenaBrainStateComponent(shielded: true));
            // Around the body, not the arena: they hold their orbit slots from the first frame.
            ArenaBossFactory.SpawnBrainCreepers(world, boss, ArenaWorld.GetCenter(world, boss, world.GetComponent<PositionComponent>(boss).Value));
            if (hard) world.AddComponent(boss, new PeriodicBossActionComponent(ArenaBossRecipes.MindConfuse, HardConfuseInterval, 4.5f, 2f));
        }

        /// <summary>THE CHORUS: a white core (shielded by its fragments) driven by ArenaBossRecipes.Chorus, starting mid-arena.</summary>
        private static void SpawnChorus(World world, Rectangle arena, bool hard)
        {
            var definition = ArenaBossArchetypes.Boss(ArenaBossKind.Chorus);
            var boss = CreateBossBody(world, arena, ArenaBossKind.Chorus, definition, 0f, 1f);
            var position = world.GetComponent<PositionComponent>(boss);
            position.Value = new Vector2(arena.Center.X, arena.Center.Y) - definition.Size / 2f;
            world.AddComponent(boss, position);
            world.AddComponent(boss, new AttackWindupComponent(.5f));
            world.AddComponent(boss, new LinkedShieldComponent());
            world.AddComponent(boss, new ArenaChorusStateComponent(hard));
            world.AddComponent(boss, new BossPatternRunnerComponent(ArenaBossRecipes.Chorus(hard), arena, 1.4f));
            world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .05f, pulseFrequency: 1.6f));
        }

        /// <summary>An invisible controller owns the Divider's name, bar and defeat; its body is 30 equal segments.</summary>
        private static void SpawnDivider(World world, Rectangle arena, bool hard)
        {
            var definition = ArenaBossArchetypes.Boss(ArenaBossKind.Worm);
            var controller = world.CreateEntity();
            world.AddComponent(controller, new PositionComponent(arena.Center.X - definition.Size.X / 2f, arena.Top + 36));
            world.AddComponent(controller, new StatsComponent(definition.Health, 1f, 0f, 1f));
            world.AddComponent(controller, new ArenaBossComponent(ArenaBossKind.Worm));
            world.AddComponent(controller, new BossPresentationComponent(definition.Name));
            world.AddComponent(controller, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(controller, new HealthPoolComponent());
            world.AddComponent(controller, CodexSubject(world, ArenaBossKind.Worm, hard));
            ArenaBossFactory.SpawnWormSegments(world, controller, new Vector2(arena.Center.X, arena.Center.Y));
            if (hard) world.AddComponent(controller, new PeriodicBossActionComponent(ArenaBossRecipes.WormBrood, HardBroodInterval, 5f, 4f));
        }

        private static void SpawnPatternBoss(World world, Rectangle arena, ArenaBossKind kind, bool hard)
        {
            var definition = ArenaBossArchetypes.Boss(kind);
            var boss = CreateBossBody(world, arena, kind, definition, 0f, 1f);
            world.AddComponent(boss, new AttackWindupComponent(.5f));
            var recipe = kind == ArenaBossKind.King ? ArenaBossRecipes.King(hard) : ArenaBossRecipes.Insect(hard);
            world.AddComponent(boss, new BossPatternRunnerComponent(recipe, arena, 1.2f));
            if (kind == ArenaBossKind.King)
            {
                world.AddComponent(boss, new ScaleWithHealthComponent(definition.Size, .42f));
                world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .03f, pulseFrequency: 1.1f));
            }
            else
                world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank | ArenaVisualMotionMode.Pulse, bankAngle: .22f, pulseAmount: .06f, pulseFrequency: 7f));
        }

        private static Entity CreateBossBody(World world, Rectangle arena, ArenaBossKind kind, ArenaBossDefinition definition, float offsetX, float healthScale)
        {
            var boss = world.CreateEntity();
            Vector2 size = definition.Size;
            float health = definition.Health * healthScale;
            world.AddComponent(boss, new PositionComponent(arena.Center.X - size.X / 2f + offsetX, arena.Top + 36));
            world.AddComponent(boss, new VelocityComponent());
            world.AddComponent(boss, new ColliderComponent(new Rectangle(0, 0, (int)size.X, (int)size.Y), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(boss, new StatsComponent(health, 1f, 0f, 1f));
            world.AddComponent(boss, new EnemyComponent());
            world.AddComponent(boss, new FactionComponent(Faction.Enemy));
            world.AddComponent(boss, new SeekTargetComponent(Faction.Player));
            world.AddComponent(boss, new DeathDespawnComponent(1f));
            world.AddComponent(boss, new ArenaEnemyComponent(ArenaEnemyRole.Tank, definition.Speed));
            world.AddComponent(boss, new ArenaBossComponent(kind));
            world.AddComponent(boss, new BossPresentationComponent(definition.Name));
            world.AddComponent(boss, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(boss, new ArenaVisualComponent(size, definition.Color, Color.Black, 3f, definition.Glyph));
            world.AddComponent(boss, CodexSubject(world, kind, false));
            return boss;
        }

        /// <summary>Codex tracking for a boss body: logged when it appears ("first fought"), fastest kill timed. HARD MODE
        /// kills outside Story also count as "hard" (Story bosses built with hard numbers do not).</summary>
        internal static CodexSubjectComponent CodexSubject(World world, ArenaBossKind kind, bool hard) =>
            new CodexSubjectComponent(VectorCodexIds.Boss(VectorCodexIds.BossFor(kind)), countsKill: true, tracksTime: true, discoverOnSpawn: true,
                variant: hard && ArenaHardMode.CreditsHardKills(world) ? VectorCodexHooks.HardVariant : null);

        internal static bool HasBoss(World world)
        {
            foreach (var e in world.Query<ArenaBossComponent>())
                if (!world.TryGetComponent<StatsComponent>(e, out var stats) || !stats.IsDead) return true;
            return false;
        }
    }
}
