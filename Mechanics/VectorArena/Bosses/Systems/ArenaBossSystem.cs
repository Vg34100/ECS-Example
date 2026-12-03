using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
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
            UpdateWormControllers(world);
            foreach (var runEntity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(runEntity);
                if (run.Wave < 5 || run.Wave % 5 != 0 || run.SpawnRemaining > 0 || run.BossSpawnedWave == run.Wave || HasBoss(world)) continue;
                ArenaBossKind kind = (run.Wave / 5) % 3 == 1 ? ArenaBossKind.Eye : (run.Wave / 5) % 3 == 2 ? ArenaBossKind.Worm : ArenaBossKind.Brain;
                var definition = ArenaBossArchetypes.Boss(kind);
                var boss = world.CreateEntity();
                Vector2 size = definition.Size;
                world.AddComponent(boss, new PositionComponent(_arena.Center.X - size.X / 2f, _arena.Top + 36));
                world.AddComponent(boss, new VelocityComponent());
                world.AddComponent(boss, new ColliderComponent(new Rectangle(0, 0, (int)size.X, (int)size.Y), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(boss, new StatsComponent(definition.Health, 1f, 0f, 1f));
                world.AddComponent(boss, new EnemyComponent());
                world.AddComponent(boss, new FactionComponent(Faction.Enemy));
                world.AddComponent(boss, new SeekTargetComponent(Faction.Player));
                world.AddComponent(boss, new DeathDespawnComponent(1f));
                world.AddComponent(boss, new ArenaEnemyComponent(ArenaEnemyRole.Tank, definition.Speed));
                world.AddComponent(boss, new ArenaBossComponent(kind));
                world.AddComponent(boss, new NavigationAssistComponent());
                world.AddComponent(boss, new BossPhaseComponent(0, 1.4f));
                world.AddComponent(boss, new BossPresentationComponent(definition.Name));
                world.AddComponent(boss, new DamageFlashOnHitComponent(Color.White, .12f));
                world.AddComponent(boss, new ArenaVisualComponent(size, definition.Color, Color.Black, 3f, ArenaGlyphType.Octagon));
                if (kind == ArenaBossKind.Eye)
                    world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .18f));
                else if (kind == ArenaBossKind.Brain)
                    world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .055f, pulseFrequency: 1.35f));
                Vector2 arenaCenter = new Vector2(_arena.Center.X, _arena.Center.Y);
                if (kind == ArenaBossKind.Worm)
                {
                    world.RemoveComponent<ColliderComponent>(boss);
                    world.RemoveComponent<EnemyComponent>(boss);
                    world.RemoveComponent<FactionComponent>(boss);
                    world.RemoveComponent<SeekTargetComponent>(boss);
                    world.RemoveComponent<DeathDespawnComponent>(boss);
                    world.RemoveComponent<ArenaEnemyComponent>(boss);
                    world.RemoveComponent<ArenaVisualComponent>(boss);
                    world.RemoveComponent<VelocityComponent>(boss);
                    world.AddComponent(boss, new ArenaWormControllerComponent());
                    ArenaBossFactory.SpawnWormSegments(world, boss, arenaCenter);
                }
                if (kind == ArenaBossKind.Eye)
                    world.AddComponent(boss, new BossPhaseSequenceComponent(
                        new[] { "eye-tell", "eye-dash", "eye-tell", "eye-dash", "eye-tell", "eye-dash", "eye-recover" },
                        new[] { .28f, .42f, .20f, .42f, .20f, .42f, 1.25f }));
                else if (kind == ArenaBossKind.Brain)
                {
                    world.AddComponent(boss, new ArenaBrainStateComponent());
                    ArenaBossFactory.SpawnBrainCreepers(world, boss, arenaCenter);
                }
                else if (kind != ArenaBossKind.Worm)
                    world.AddComponent(boss, new ChaseTargetComponent(52f));
                run.BossSpawnedWave = run.Wave;
                world.AddComponent(runEntity, run);
            }
        }

        private static bool HasBoss(World world)
        {
            foreach (var e in world.Query<ArenaBossComponent>())
                if (!world.TryGetComponent<StatsComponent>(e, out var stats) || !stats.IsDead) return true;
            return false;
        }

        private static void UpdateWormControllers(World world)
        {
            foreach (var controller in world.Query<ArenaWormControllerComponent, StatsComponent>())
            {
                float total = 0f, maximum = 0f;
                foreach (var segment in world.Query<ArenaWormSegmentComponent, StatsComponent>())
                {
                    var stats = world.GetComponent<StatsComponent>(segment);
                    if (!stats.IsDead) total += Math.Max(0f, stats.Health);
                    maximum += stats.MaxHealth;
                }
                var controllerStats = world.GetComponent<StatsComponent>(controller);
                controllerStats.MaxHealth = Math.Max(1f, maximum);
                controllerStats.Health = total;
                controllerStats.IsDead = total <= 0f;
                world.AddComponent(controller, controllerStats);
            }
        }
    }
}
