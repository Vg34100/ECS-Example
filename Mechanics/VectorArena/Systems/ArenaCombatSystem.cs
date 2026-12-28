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
    public class ArenaCombatSystem
    {
        private readonly StatsSystem _stats;
        private readonly Rectangle _arena;

        public ArenaCombatSystem(StatsSystem stats, Rectangle arena)
        {
            _stats = stats;
            _arena = arena;
        }

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (ArenaRunSystem.IsGameOver(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerBounds)) return;
            var removals = new List<Entity>();
            var removing = new HashSet<Entity>();
            Rectangle activeArena = _arena;
            foreach (var cam in world.Query<SectorCameraComponent>()) { activeArena = world.GetComponent<SectorCameraComponent>(cam).SectorBounds; break; }
            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent, ColliderComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                if (!Bounds(world, entity).Intersects(activeArena))
                {
                    removals.Add(entity); removing.Add(entity);
                    continue;
                }
                Rectangle bounds = SweptBounds(world, entity, projectile.PreviousPosition);
                if (!projectile.IsPlayerOwned && bounds.Intersects(playerBounds))
                {
                    bool phasing = world.TryGetComponent<StatsComponent>(player, out var playerDamageStats) && playerDamageStats.IsInvulnerable;
                    if (phasing && world.TryGetComponent<ArenaDashComponent>(player, out var phaseDash) && phaseDash.IsDashing && !world.HasComponent<ArenaPerfectPhaseComponent>(entity))
                    {
                        if (Vector2.DistanceSquared(playerBounds.Center.ToVector2(), Bounds(world, entity).Center.ToVector2()) <= 20f * 20f)
                        {
                            phaseDash.Cooldown = Math.Max(0f, phaseDash.Cooldown - .18f);
                            world.AddComponent(player, phaseDash);
                            world.AddComponent(entity, new ArenaPerfectPhaseComponent());
                        }
                    }
                    if (!phasing && _stats.ApplyDamage(world, player, projectile.Damage, entity) > 0f)
                    {
                        VectorAudioService.PlayHit();
                        ArenaImpactFeedback.PlayerHurt(world, player, projectile.Direction);
                        RecordDefeatThreat(world, entity, "HOSTILE SHOT", UIPreviewShape.Circle, new Color(235, 90, 105));
                    }
                    // A dash is a true phase: bullets remain in play and pass through the player rather than
                    // being silently consumed at the collision point.
                    if (!phasing) { removals.Add(entity); removing.Add(entity); }
                }
                if (!removing.Contains(entity)) world.AddComponent(entity, projectile);
            }

            foreach (var entity in world.Query<ArenaEnemyComponent, PositionComponent, ColliderComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                    continue;
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (enemy.ContactCooldown > 0f || !playerBounds.Intersects(Bounds(world, entity))) continue;
                Vector2 nudge = playerBounds.Center.ToVector2() - Bounds(world, entity).Center.ToVector2();
                bool isBoss = world.HasComponent<ArenaBossComponent>(entity);
                float contactDamage = ContactDamage(enemy.Role, isBoss);
                if (_stats.ApplyDamage(world, player, contactDamage, entity) > 0f)
                {
                    VectorAudioService.PlayHit();
                    ArenaImpactFeedback.PlayerHurt(world, player, nudge);
                    var definition = ArenaArchetypes.Enemy(enemy.Role);
                    RecordDefeatThreat(world, entity, enemy.Role.ToString().ToUpper(), ToPreviewShape(definition.Glyph), definition.Color);
                    if (enemy.Role == ArenaEnemyRole.Spikes || isBoss)
                    {
                        Vector2 direction = nudge.LengthSquared() > .001f ? Vector2.Normalize(nudge) : Vector2.UnitX;
                        float shove = isBoss ? ArenaPlayerKnockback.BossContact(world.GetComponent<ArenaBossComponent>(entity).Kind) : ArenaPlayerKnockback.SpikesContact;
                        world.AddComponent(player, new KnockbackComponent(direction * shove, 8f));
                    }
                }
                enemy.ContactCooldown = 0.7f;
                world.AddComponent(entity, enemy);
            }
            foreach (var ghostEntity in world.Query<ArenaBrainGhostComponent, PositionComponent, ColliderComponent>())
            {
                var ghost = world.GetComponent<ArenaBrainGhostComponent>(ghostEntity);
                if (world.HasComponent<ECS_Base.Mechanics.Conversion.Components.RewrittenObjectComponent>(ghostEntity)) continue; // yours now (M11)
                if (ghost.ContactCooldown > 0f || !playerBounds.Intersects(Bounds(world, ghostEntity))) continue;
                Vector2 nudge = playerBounds.Center.ToVector2() - Bounds(world, ghostEntity).Center.ToVector2();
                if (_stats.ApplyDamage(world, player, 1f, ghostEntity) > 0f)
                {
                    VectorAudioService.PlayHit();
                    ArenaImpactFeedback.PlayerHurt(world, player, nudge);
                    RecordDefeatThreat(world, ghostEntity, "FALSE MIND ECHO", UIPreviewShape.Octagon, new Color(164, 92, 220));
                }
                ghost.ContactCooldown = .75f;
                world.AddComponent(ghostEntity, ghost);
            }
            // Mirrors are intentionally not damageable enemies.  A player shot reveals a
            // wrong choice by provoking one committed, telegraphed lunge (ArenaBrainSystem.StartGhostLunge),
            // rather than silently passing through and making the feint inconsequential.
            var lunges = new List<Entity>();
            var glances = new List<(Vector2 center, Vector2 direction, float radius)>(); // vr3-bossfeel: a decoy takes no damage: show it
            // Ghosts are gathered once (most frames have none): the old loop scanned every entity once per projectile.
            var ghosts = new List<(Entity entity, Rectangle bounds)>();
            foreach (var ghostEntity in world.Query<ArenaBrainGhostComponent, PositionComponent, ColliderComponent>())
                if (!world.HasComponent<ECS_Base.Mechanics.Conversion.Components.RewrittenObjectComponent>(ghostEntity)) ghosts.Add((ghostEntity, Bounds(world, ghostEntity)));
            if (ghosts.Count > 0)
            foreach (var projectileEntity in world.Query<ArenaProjectileComponent, PositionComponent, ColliderComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(projectileEntity);
                if (!projectile.IsPlayerOwned || removing.Contains(projectileEntity)) continue;
                Rectangle projectileBounds = SweptBounds(world, projectileEntity, projectile.PreviousPosition);
                foreach (var (ghostEntity, ghostBounds) in ghosts)
                {
                    if (!projectileBounds.Intersects(ghostBounds)) continue;
                    lunges.Add(ghostEntity);
                    removals.Add(projectileEntity);
                    glances.Add((ghostBounds.Center.ToVector2(), projectile.Direction, System.Math.Min(ghostBounds.Width, ghostBounds.Height) * .5f));
                    break;
                }
            }
            // StartGhostLunge creates a telegraph entity: never inside the live queries above.
            foreach (var ghostEntity in lunges.Distinct())
                ArenaBrainSystem.StartGhostLunge(world, ghostEntity, playerBounds.Center.ToVector2());
            foreach (var (center, direction, radius) in glances)
                ArenaImpactFeedback.Blocked(world, center, direction, radius);
            foreach (var creeperEntity in world.Query<ArenaBrainCreeperComponent, PositionComponent, ColliderComponent>())
            {
                var creeper = world.GetComponent<ArenaBrainCreeperComponent>(creeperEntity);
                if (creeper.ContactCooldown > 0f || !playerBounds.Intersects(Bounds(world, creeperEntity))) continue;
                Vector2 nudge = playerBounds.Center.ToVector2() - Bounds(world, creeperEntity).Center.ToVector2();
                if (_stats.ApplyDamage(world, player, 1f, creeperEntity) > 0f)
                {
                    ArenaImpactFeedback.PlayerHurt(world, player, nudge);
                    RecordDefeatThreat(world, creeperEntity, "FALSE MIND CREEPER", UIPreviewShape.Circle, new Color(164, 92, 220));
                }
                creeper.ContactCooldown = .65f;
                world.AddComponent(creeperEntity, creeper);
            }

            if (world.TryGetComponent<StatsComponent>(player, out var playerStats) && (playerStats.IsDead || playerStats.Health <= 0f))
                SetGameOver(world);
            foreach (var entity in removals)
                if (world.TryGetEntity(entity.Id, out _)) world.RemoveEntity(entity);
        }

        internal static void SpawnPickup(World world, Vector2 position, ArenaEnemyRole role)
        {
            var pickup = world.CreateEntity();
            ArenaEnergyType type = ArenaEnergyType.Chaser;
            Color color = new Color(104, 220, 238);
            world.AddComponent(pickup, new PositionComponent(position.X - 4, position.Y - 4));
            world.AddComponent(pickup, new ColliderComponent(new Rectangle(0, 0, 8, 8), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(pickup, new ArenaPickupComponent(type));
            world.AddComponent(pickup, new ArenaVisualComponent(new Vector2(8, 8), color, Color.Black, 1f, ArenaGlyphType.Pickup));
        }

        internal static void IncrementKills(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                run.Kills++;
                world.AddComponent(entity, run);
                ArenaStyleChainSystem.RegisterKill(world);
                return;
            }
        }

        private static void SetGameOver(World world)
        {
            VectorAudioService.PlayExplosion();
            // Round-1 juice: the ship breaks apart in slow motion before the game over card (ArenaJuice.GameOverScreen).
            if (ArenaWorld.TryGetPlayer(world, out var deadPlayer, out var deadAt))
                ArenaJuice.PlayerDied(world, deadAt, world.TryGetComponent<ArenaVisualComponent>(deadPlayer, out var deadVisual) ? deadVisual.FillColor : Color.White);
            foreach (var entity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                run.IsGameOver = true;
                world.AddComponent(entity, run);
            }
            foreach (var entity in world.Query<UIModalStateComponent>())
            {
                var modal = world.GetComponent<UIModalStateComponent>(entity);
                modal.IsOpen = true;
                world.AddComponent(entity, modal);
            }
        }

        private static void RecordDefeatThreat(World world, Entity source, string fallbackName, UIPreviewShape fallbackShape, Color fallbackColor)
        {
            string name = fallbackName;
            UIPreviewShape shape = fallbackShape;
            Color color = fallbackColor;
            if (source != null && world.TryGetComponent<ArenaBossComponent>(source, out var boss))
            {
                var definition = ArenaBossArchetypes.Boss(boss.Kind);
                name = definition.Name;
                shape = UIPreviewShape.Octagon;
                color = definition.Color;
            }
            foreach (var run in world.Query<ArenaRunComponent>())
                world.AddComponent(run, new ArenaDefeatRecordComponent(name, shape, color));
        }

        /// <summary>Damage an enemy deals by touching the player (bosses and Tanks hit harder). The Codex shows it too.</summary>
        internal static float ContactDamage(ArenaEnemyRole role, bool isBoss) => isBoss || role == ArenaEnemyRole.Tank ? 2f : 1f;

        internal static UIPreviewShape ToPreviewShape(ArenaGlyphType glyph) => glyph switch
        {
            ArenaGlyphType.Triangle => UIPreviewShape.Triangle,
            ArenaGlyphType.Diamond => UIPreviewShape.Diamond,
            ArenaGlyphType.Octagon => UIPreviewShape.Octagon,
            ArenaGlyphType.Circle => UIPreviewShape.Circle,
            ArenaGlyphType.Pentagon => UIPreviewShape.Pentagon,
            ArenaGlyphType.Hexagon => UIPreviewShape.Hexagon,
            ArenaGlyphType.Plus => UIPreviewShape.Plus,
            _ => UIPreviewShape.RoundedSquare
        };

        private static bool TryGetPlayer(World world, out Entity player, out Rectangle bounds)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent, ColliderComponent>())
            {
                player = entity;
                bounds = Bounds(world, entity);
                return true;
            }
            player = null;
            bounds = Rectangle.Empty;
            return false;
        }

        private static Rectangle Bounds(World world, Entity entity)
        {
            var pos = world.GetComponent<PositionComponent>(entity);
            var collider = world.GetComponent<ColliderComponent>(entity);
            return new Rectangle((int)pos.Value.X + collider.Bounds.X, (int)pos.Value.Y + collider.Bounds.Y, collider.Bounds.Width, collider.Bounds.Height);
        }

        private static Rectangle SweptBounds(World world, Entity entity, Vector2 previousPosition)
        {
            var current = Bounds(world, entity);
            if (previousPosition == Vector2.Zero) return current;
            var collider = world.GetComponent<ColliderComponent>(entity);
            var previous = new Rectangle((int)previousPosition.X + collider.Bounds.X, (int)previousPosition.Y + collider.Bounds.Y, collider.Bounds.Width, collider.Bounds.Height);
            return Rectangle.Union(previous, current);
        }
    }
}
