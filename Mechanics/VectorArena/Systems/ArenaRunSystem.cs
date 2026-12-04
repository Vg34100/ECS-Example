using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public class ArenaRunSystem
    {
        private readonly Random _random = new(42042);
        private readonly Rectangle _arena;

        public ArenaRunSystem(Rectangle arena)
        {
            _arena = arena;
        }

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (ArenaStorySystem.IsActive(world)) return;
            foreach (var debug in world.Query<ArenaDebugSandboxComponent>()) if (world.GetComponent<ArenaDebugSandboxComponent>(debug).Active) return;
            ResolvePendingSpawns(world, deltaTime);
            // Spawning enemies adds entities, so snapshot the run state before mutating the World's live entity list.
            foreach (var entity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                if (run.IsGameOver)
                    continue;
                run.ElapsedTime += deltaTime;
                if (run.SpawnRemaining <= 0 && CountEnemies(world) == 0)
                {
                    run.Intermission -= deltaTime;
                    if (run.Intermission <= 0f)
                    {
                        run.Wave++;
                        run.SpawnRemaining = 4 + run.Wave * 2;
                        if (ArenaHardMode.IsActive(world)) run.SpawnRemaining = (int)MathF.Ceiling(run.SpawnRemaining * ArenaHardMode.WaveSizeMultiplier);
                        run.SpawnTimer = 0f;
                        run.Intermission = 1.25f;
                    }
                }
                else if (run.SpawnRemaining > 0)
                {
                    run.SpawnTimer -= deltaTime;
                    if (run.SpawnTimer <= 0f)
                    {
                        ScheduleEnemySpawn(world, _arena, ArenaRules.PickEnemyRole(run.ElapsedTime + run.Wave * 8f, (float)_random.NextDouble()), FindPlayerPosition(world));
                        run.SpawnRemaining--;
                        run.SpawnTimer = MathHelper.Clamp(0.52f - run.Wave * 0.012f, 0.18f, 0.52f);
                    }
                }
                float styleBonus = world.TryGetComponent<ArenaStyleChainComponent>(entity, out var chain) ? chain.BonusScore : 0f;
                float scoreMultiplier = 1f;
                foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
                    if ((world.GetComponent<ArenaMetaProgressionComponent>(metaEntity).EquippedMetaMask & 128) != 0) scoreMultiplier = 1.2f;
                if (ArenaHardMode.IsActive(world)) scoreMultiplier *= ArenaHardMode.ScoreMultiplier;
                run.Score = (int)(ArenaRules.CalculateScore(run.Kills, run.ElapsedTime, styleBonus) * scoreMultiplier);
                world.AddComponent(entity, run);
            }
        }

        public static bool IsGameOver(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
                return world.GetComponent<ArenaRunComponent>(entity).IsGameOver;
            return false;
        }

        private Vector2 FindPlayerPosition(World world)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
                return world.GetComponent<PositionComponent>(entity).Value;
            return new Vector2(_arena.Center.X, _arena.Center.Y);
        }

        private static int CountEnemies(World world)
        {
            int count = 0;
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                // Spikes are persistent hazards. They may remain from a prior wave, but never hold
                // the director hostage; every combat enemy and boss continues to gate progression.
                if (enemy.Role != ArenaEnemyRole.Spikes && !world.GetComponent<StatsComponent>(entity).IsDead) count++;
            }
            foreach (var pending in world.Query<ArenaPendingSpawnComponent>())
                if (world.GetComponent<ArenaPendingSpawnComponent>(pending).Role != ArenaEnemyRole.Spikes) count++;
            return count;
        }

        private static void ResolvePendingSpawns(World world, float deltaTime)
        {
            var resolve = new List<Entity>();
            foreach (var entity in world.Query<ArenaPendingSpawnComponent>())
            {
                var pending = world.GetComponent<ArenaPendingSpawnComponent>(entity);
                pending.Remaining -= deltaTime;
                if (pending.Remaining <= 0f) resolve.Add(entity); else world.AddComponent(entity, pending);
            }
            foreach (var entity in resolve)
            {
                var pending = world.GetComponent<ArenaPendingSpawnComponent>(entity);
                SpawnEnemyAt(world, pending.Role, pending.Position);
                world.RemoveEntity(entity);
            }
        }

        internal static Entity SpawnEnemy(World world, Rectangle arena, ArenaEnemyRole role, Vector2 playerPosition)
        {
            return SpawnEnemyAt(world, role, FindSafeSpawn(arena, playerPosition));
        }

        private static void ScheduleEnemySpawn(World world, Rectangle arena, ArenaEnemyRole role, Vector2 playerPosition)
        {
            Vector2 spawn = FindSafeSpawn(arena, playerPosition);
            var pending = world.CreateEntity();
            world.AddComponent(pending, new ArenaPendingSpawnComponent(role, spawn));
            world.AddComponent(pending, new PositionComponent(spawn.X, spawn.Y));

            // The feedback system owns and expires telegraph entities. Keep that visual entity
            // separate from the queued spawn so expiry cannot delete the pending enemy first.
            var telegraph = world.CreateEntity();
            world.AddComponent(telegraph, new PositionComponent(spawn.X, spawn.Y));
            world.AddComponent(telegraph, new ArenaSpawnTelegraphComponent(.62f, ArenaArchetypes.Enemy(role).Size.Length() * .55f));
        }

        private static Vector2 FindSafeSpawn(Rectangle arena, Vector2 playerPosition)
        {
            const float safeDistance = 160f;
            int marginX = Math.Min(62, arena.Width / 4);
            int marginY = Math.Min(62, arena.Height / 4);
            int minX = arena.Left + marginX;
            int maxX = arena.Right - marginX;
            int minY = arena.Top + marginY;
            int maxY = arena.Bottom - marginY;
            if (minX >= maxX) { minX = arena.Left; maxX = arena.Right; }
            if (minY >= maxY) { minY = arena.Top; maxY = arena.Bottom; }
            if (minX >= maxX) maxX = minX + 1;
            if (minY >= maxY) maxY = minY + 1;
            Vector2 spawn = Vector2.Zero;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                spawn = new Vector2(Random.Shared.Next(minX, maxX), Random.Shared.Next(minY, maxY));
                if (Vector2.DistanceSquared(spawn, playerPosition) >= safeDistance * safeDistance) break;
            }
            return spawn;
        }

        internal static Entity SpawnEnemyAt(World world, ArenaEnemyRole role, Vector2 spawn)
        {
            var definition = ArenaArchetypes.Enemy(role);
            var enemy = world.CreateEntity();
            Vector2 size = definition.Size;
            world.AddComponent(enemy, new PositionComponent(spawn.X - size.X / 2f, spawn.Y - size.Y / 2f));
            world.AddComponent(enemy, new VelocityComponent());
            world.AddComponent(enemy, new ColliderComponent(new Rectangle(0, 0, (int)size.X, (int)size.Y), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(enemy, new StatsComponent(definition.Health, 1f, 0f, 1f));
            world.AddComponent(enemy, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(enemy, new EnemyComponent());
            world.AddComponent(enemy, new FactionComponent(Faction.Enemy));
            world.AddComponent(enemy, new SeekTargetComponent(Faction.Player));
            world.AddComponent(enemy, new DeathDespawnComponent(1f));
            world.AddComponent(enemy, new ArenaEnemyComponent(role, definition.Speed, definition.PreferredRange));
            ArenaEnemyRecipes.AddBehaviour(world, enemy, role, definition);
            world.AddComponent(enemy, new ArenaVisualComponent(size, definition.Color, Color.Black, 2f, definition.Glyph));
            AddVisualMotion(world, enemy, role);
            return enemy;
        }

        private static void AddVisualMotion(World world, Entity enemy, ArenaEnemyRole role)
        {
            var motion = role switch
            {
                ArenaEnemyRole.Chaser => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin, .75f),
                ArenaEnemyRole.Shooter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .065f, pulseFrequency: 2.0f),
                ArenaEnemyRole.Sprayer => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .055f, pulseFrequency: 2.45f),
                ArenaEnemyRole.Tank => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Wave, bankAngle: .14f, pulseFrequency: 1.25f),
                ArenaEnemyRole.Turret => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget),
                ArenaEnemyRole.Walls => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .045f, pulseFrequency: 1.2f),
                ArenaEnemyRole.Rayer => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .085f, pulseFrequency: 2.0f),
                ArenaEnemyRole.Hunter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .26f),
                ArenaEnemyRole.Seeker => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .18f),
                ArenaEnemyRole.Orbiter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin | ArenaVisualMotionMode.Wave, 1.1f, bankAngle: .12f, pulseFrequency: 3.4f),
                ArenaEnemyRole.Spikes => new ArenaVisualMotionComponent(ArenaVisualMotionMode.KnockbackSpin | ArenaVisualMotionMode.Pulse, spinRate: 5.2f, pulseAmount: .04f, pulseFrequency: 1.4f),
                ArenaEnemyRole.Charger => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ChargeAnticipation | ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .04f, pulseFrequency: 1.4f),
                ArenaEnemyRole.Bomber => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .07f, pulseFrequency: 2.6f),
                ArenaEnemyRole.Warder => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank | ArenaVisualMotionMode.Pulse, bankAngle: .14f, pulseAmount: .10f, pulseFrequency: 1.5f),
                ArenaEnemyRole.Shielder => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank | ArenaVisualMotionMode.Pulse, bankAngle: .16f, pulseAmount: .09f, pulseFrequency: 1.9f),
                ArenaEnemyRole.Splitter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .11f, pulseFrequency: 2.1f),
                _ => new ArenaVisualMotionComponent(ArenaVisualMotionMode.None)
            };
            if (motion.Mode != ArenaVisualMotionMode.None) world.AddComponent(enemy, motion);
        }
    }
}
