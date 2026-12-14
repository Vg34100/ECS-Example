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

            // --- 2. HOSTILE CREATURE STATE MACHINE & ATTACK TELEGRAPHING ---
            foreach (var entity in world.Query<HostileCreatureComponent, Transform3DComponent>().ToList())
            {
                var creature = world.GetComponent<HostileCreatureComponent>(entity);
                var transform = world.GetComponent<Transform3DComponent>(entity);

                if (creature.IsDead)
                {
                    deadCreatures.Add((entity, transform.Position, creature.PelletYieldValue));
                    continue;
                }

                // Query latched minions attached to this creature
                var latchedMinions = world.Query<MinionComponent>()
                    .Where(m => world.GetComponent<MinionComponent>(m).State == MinionState.Attacking && world.GetComponent<MinionComponent>(m).TargetEntityId == entity.Id)
                    .ToList();

                switch (creature.State)
                {
                    case CreatureState.Wandering:
                    case CreatureState.Chasing:
                        // If creature has 3+ latched minions for 2.5s, trigger Shake Off telegraph
                        if (latchedMinions.Count >= 2)
                        {
                            creature.StateTimer += deltaTime;
                            if (creature.StateTimer >= 2.5f)
                            {
                                creature.State = CreatureState.TelegraphingShake;
                                creature.StateTimer = 0.8f; // 0.8s warning telegraph
                            }
                        }
                        else
                        {
                            creature.StateTimer = 0f;
                        }

                        // Chase target if detected
                        if (leaderEntity != null)
                        {
                            var leaderTrans = world.GetComponent<Transform3DComponent>(leaderEntity);
                            float leaderDist = Vector3.Distance(transform.Position, leaderTrans.Position);
                            if (leaderDist <= creature.DetectionRadius)
                            {
                                Vector3 delta = leaderTrans.Position - transform.Position;
                                delta.Y = 0f;
                                if (delta.Length() > 0.8f)
                                {
                                    Vector3 moveDir = Vector3.Normalize(delta);
                                    transform.Position += moveDir * creature.MoveSpeed * deltaTime;
                                    transform.Rotation.Y = (float)Math.Atan2(-moveDir.X, -moveDir.Z);
                                }

                                if (leaderDist <= creature.AttackRadius && creature.StateTimer <= 0f)
                                {
                                    creature.State = CreatureState.TelegraphingBite;
                                    creature.StateTimer = 0.7f;
                                }
                            }
                        }
                        break;

                    case CreatureState.TelegraphingShake:
                        creature.StateTimer -= deltaTime;
                        // Flash warning color via Primitive3DComponent
                        if (world.TryGetComponent<Primitive3DComponent>(entity, out var primShake))
                        {
                            primShake.Color = new Color(255, 160, 40); // Flash Orange warning
                            world.AddComponent(entity, primShake);
                        }

                        if (creature.StateTimer <= 0f)
                        {
                            creature.State = CreatureState.ShakingOff;
                            creature.StateTimer = 0.4f;
                        }
                        break;

                    case CreatureState.ShakingOff:
                        creature.StateTimer -= deltaTime;
                        // Shake off latched minions onto the ground around creature
                        foreach (var mEnt in latchedMinions)
                        {
                            var mComp = world.GetComponent<MinionComponent>(mEnt);
                            if (world.TryGetComponent<Transform3DComponent>(mEnt, out var mTrans))
                            {
                                float rndAngle = (float)_random.NextDouble() * MathHelper.TwoPi;
                                Vector3 offset = new Vector3(MathF.Cos(rndAngle) * 2.2f, 0f, MathF.Sin(rndAngle) * 2.2f);
                                mTrans.Position = transform.Position + offset;
                                mTrans.Position.Y = mComp.Type == MinionType.Winged ? 1.55f : 0.35f;

                                mComp.State = MinionState.Idle;
                                mComp.TargetEntityId = -1;

                                world.AddComponent(mEnt, mComp);
                                world.AddComponent(mEnt, mTrans);
                            }
                        }

                        if (world.TryGetComponent<Primitive3DComponent>(entity, out var primNormal))
                        {
                            primNormal.Color = new Color(210, 50, 60);
                            world.AddComponent(entity, primNormal);
                        }

                        if (creature.StateTimer <= 0f)
                        {
                            creature.State = CreatureState.Wandering;
                            creature.StateTimer = 0f;
                        }
                        break;

                    case CreatureState.TelegraphingBite:
                        creature.StateTimer -= deltaTime;
                        if (world.TryGetComponent<Primitive3DComponent>(entity, out var primBite))
                        {
                            primBite.Color = new Color(255, 30, 30); // Flash Red warning
                            world.AddComponent(entity, primBite);
                        }

                        if (creature.StateTimer <= 0f)
                        {
                            creature.State = CreatureState.Biting;
                            creature.StateTimer = 0.3f;
                        }
                        break;

                    case CreatureState.Biting:
                        creature.StateTimer -= deltaTime;

                        // Bite player leader if in range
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

                        // Bite and eat 1 grounded minion in front of creature mouth
                        foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>().ToList())
                        {
                            var minion = world.GetComponent<MinionComponent>(minionEntity);
                            var minionTrans = world.GetComponent<Transform3DComponent>(minionEntity);

                            if (minion.State == MinionState.Idle || minion.State == MinionState.Following)
                            {
                                if (Vector3.Distance(transform.Position, minionTrans.Position) <= creature.AttackRadius)
                                {
                                    SpawnSoulEffect(world, minionTrans.Position, MinionComponent.GetColor(minion.Type));
                                    world.RemoveEntity(minionEntity);
                                    break;
                                }
                            }
                        }

                        if (world.TryGetComponent<Primitive3DComponent>(entity, out var primRest))
                        {
                            primRest.Color = new Color(210, 50, 60);
                            world.AddComponent(entity, primRest);
                        }

                        if (creature.StateTimer <= 0f)
                        {
                            creature.State = CreatureState.Wandering;
                            creature.StateTimer = 0f;
                        }
                        break;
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
