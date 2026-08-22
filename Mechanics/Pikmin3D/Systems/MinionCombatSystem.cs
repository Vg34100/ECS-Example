using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class MinionCombatSystem
    {
        private readonly Random _random = new Random();

        public void Update(World world, float deltaTime)
        {
            var deadCreatures = new List<(Entity Entity, Vector3 Position, int YieldValue)>();
            var destroyedWalls = new List<Entity>();
            var despawnedSouls = new List<Entity>();

            // --- 1. PLAYER HEALTH & INVULNERABILITY ---
            var leaderEntity = world.Query<SquadLeaderComponent, PlayerHealthComponent, Transform3DComponent>().FirstOrDefault();
            if (leaderEntity != null)
            {
                var leaderHealth = world.GetComponent<PlayerHealthComponent>(leaderEntity);
                var leaderTrans = world.GetComponent<Transform3DComponent>(leaderEntity);

                if (leaderHealth.InvulnerabilityTimer > 0f)
                    leaderHealth.InvulnerabilityTimer -= deltaTime;

                if (leaderHealth.IsDead)
                {
                    // Respawn at Nest
                    var nestEntity = world.Query<MinionNestComponent, Transform3DComponent>().FirstOrDefault();
                    if (nestEntity != null)
                    {
                        var nestTrans = world.GetComponent<Transform3DComponent>(nestEntity);
                        leaderTrans.Position = nestTrans.Position + new Vector3(0f, 0.5f, 3f);
                    }
                    else
                    {
                        leaderTrans.Position = Vector3.Up * 0.5f;
                    }

                    leaderHealth.CurrentHealth = leaderHealth.MaxHealth;
                    leaderHealth.InvulnerabilityTimer = 2.5f;

                    world.AddComponent(leaderEntity, leaderTrans);
                }

                world.AddComponent(leaderEntity, leaderHealth);
            }

            // --- 2. HOSTILE CREATURE AI & ATTACKS ---
            foreach (var entity in world.Query<HostileCreatureComponent, Transform3DComponent>())
            {
                var creature = world.GetComponent<HostileCreatureComponent>(entity);
                var transform = world.GetComponent<Transform3DComponent>(entity);

                if (creature.IsDead)
                {
                    deadCreatures.Add((entity, transform.Position, creature.PelletYieldValue));
                    continue;
                }

                Vector3 targetPos = transform.Position;
                bool hasTarget = false;

                if (leaderEntity != null)
                {
                    var leaderTrans = world.GetComponent<Transform3DComponent>(leaderEntity);
                    float leaderDist = Vector3.Distance(transform.Position, leaderTrans.Position);
                    if (leaderDist <= creature.DetectionRadius)
                    {
                        targetPos = leaderTrans.Position;
                        hasTarget = true;
                    }
                }

                if (hasTarget)
                {
                    Vector3 delta = targetPos - transform.Position;
                    delta.Y = 0f;
                    if (delta.Length() > 0.8f)
                    {
                        Vector3 moveDir = Vector3.Normalize(delta);
                        transform.Position += moveDir * creature.MoveSpeed * deltaTime;
                        transform.Rotation.Y = (float)Math.Atan2(-moveDir.X, -moveDir.Z);
                    }

                    creature.AttackTimer += deltaTime;
                    if (creature.AttackTimer >= creature.AttackCooldown)
                    {
                        creature.AttackTimer = 0f;

                        // Bite nearby player leader if in attack radius
                        if (leaderEntity != null)
                        {
                            var leaderTrans = world.GetComponent<Transform3DComponent>(leaderEntity);
                            var leaderHealth = world.GetComponent<PlayerHealthComponent>(leaderEntity);

                            if (Vector3.Distance(transform.Position, leaderTrans.Position) <= creature.AttackRadius)
                            {
                                if (leaderHealth.InvulnerabilityTimer <= 0f)
                                {
                                    leaderHealth.CurrentHealth -= creature.Damage;
                                    leaderHealth.InvulnerabilityTimer = 1.2f;
                                    world.AddComponent(leaderEntity, leaderHealth);
                                }
                            }
                        }

                        // Bite and eat 1 attached minion
                        foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>())
                        {
                            var minion = world.GetComponent<MinionComponent>(minionEntity);
                            var minionTrans = world.GetComponent<Transform3DComponent>(minionEntity);

                            if (minion.State == MinionState.Attacking && minion.TargetEntityId == entity.Id)
                            {
                                // Spawn Floating Soul Effect
                                SpawnSoulEffect(world, minionTrans.Position, MinionComponent.GetColor(minion.Type));
                                world.RemoveEntity(minionEntity);
                                break;
                            }
                        }
                    }
                }
                else
                {
                    // Wander AI
                    creature.WanderTimer -= deltaTime;
                    if (creature.WanderTimer <= 0f)
                    {
                        creature.WanderTimer = 3f + (float)_random.NextDouble() * 3f;
                        Vector2 rndCircle = new Vector2((float)_random.NextDouble() * 2f - 1f, (float)_random.NextDouble() * 2f - 1f);
                        if (rndCircle != Vector2.Zero) rndCircle.Normalize();
                        creature.WanderTarget = creature.WanderCenter + new Vector3(rndCircle.X * 5f, 0f, rndCircle.Y * 5f);
                    }

                    Vector3 wanderDelta = creature.WanderTarget - transform.Position;
                    wanderDelta.Y = 0f;
                    if (wanderDelta.Length() > 0.5f)
                    {
                        Vector3 moveDir = Vector3.Normalize(wanderDelta);
                        transform.Position += moveDir * (creature.MoveSpeed * 0.5f) * deltaTime;
                        transform.Rotation.Y = (float)Math.Atan2(-moveDir.X, -moveDir.Z);
                    }
                }

                transform.Position.Y = 0.6f;
                world.AddComponent(entity, creature);
                world.AddComponent(entity, transform);
            }

            // --- 3. BREAKABLE WALL CHECK ---
            foreach (var wallEntity in world.Query<BreakableWallComponent>())
            {
                var wall = world.GetComponent<BreakableWallComponent>(wallEntity);
                if (wall.IsDestroyed)
                {
                    destroyedWalls.Add(wallEntity);
                }
            }

            // --- 4. PROCESS FAINTING MINION SOULS ---
            foreach (var soulEntity in world.Query<MinionSoulEffectComponent, Transform3DComponent>())
            {
                var soul = world.GetComponent<MinionSoulEffectComponent>(soulEntity);
                var soulTrans = world.GetComponent<Transform3DComponent>(soulEntity);

                soul.Lifetime -= deltaTime;
                soulTrans.Position += soul.Velocity * deltaTime;

                if (soul.Lifetime <= 0f)
                {
                    despawnedSouls.Add(soulEntity);
                }
                else
                {
                    world.AddComponent(soulEntity, soul);
                    world.AddComponent(soulEntity, soulTrans);
                }
            }

            foreach (var sEnt in despawnedSouls) world.RemoveEntity(sEnt);
            foreach (var wEnt in destroyedWalls) world.RemoveEntity(wEnt);

            // Process creature deaths: Despawn & Spawn Corpse / Pellet
            foreach (var (creatureEntity, pos, yieldVal) in deadCreatures)
            {
                world.RemoveEntity(creatureEntity);

                var pellet = world.CreateEntity();
                world.AddComponent(pellet, new Transform3DComponent(pos + new Vector3(0f, 0.2f, 0f)));
                world.AddComponent(pellet, new CarryableComponent("Creature Corpse", 3, 6, yieldVal, new Vector3(1.2f, 0.8f, 1.2f), new Color(220, 70, 70)));
                world.AddComponent(pellet, new Primitive3DComponent(Primitive3DType.Cube, new Color(220, 70, 70), new Vector3(1.2f, 0.8f, 1.2f)));
            }
        }

        private static void SpawnSoulEffect(World world, Vector3 pos, Color color)
        {
            var soul = world.CreateEntity();
            world.AddComponent(soul, new Transform3DComponent(pos + new Vector3(0f, 0.4f, 0f)));
            world.AddComponent(soul, new MinionSoulEffectComponent(color));
            world.AddComponent(soul, new Primitive3DComponent(Primitive3DType.Cube, new Color(color.R, color.G, color.B, (byte)180), new Vector3(0.25f, 0.25f, 0.25f)));
        }
    }
}
