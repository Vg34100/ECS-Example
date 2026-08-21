using System;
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
            var deadCreatures = new System.Collections.Generic.List<(Entity Entity, Vector3 Position, int YieldValue)>();

            foreach (var entity in world.Query<HostileCreatureComponent, Transform3DComponent>())
            {
                var creature = world.GetComponent<HostileCreatureComponent>(entity);
                var transform = world.GetComponent<Transform3DComponent>(entity);

                if (creature.IsDead)
                {
                    deadCreatures.Add((entity, transform.Position, creature.PelletYieldValue));
                    continue;
                }

                // AI State & Target Detection
                var leaderEntity = world.Query<SquadLeaderComponent, Transform3DComponent>().FirstOrDefault();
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
                    // Pursue target
                    Vector3 delta = targetPos - transform.Position;
                    delta.Y = 0f;
                    if (delta.Length() > 0.8f)
                    {
                        Vector3 moveDir = Vector3.Normalize(delta);
                        transform.Position += moveDir * creature.MoveSpeed * deltaTime;
                        transform.Rotation.Y = (float)Math.Atan2(-moveDir.X, -moveDir.Z);
                    }

                    // Attack timer
                    creature.AttackTimer += deltaTime;
                    if (creature.AttackTimer >= creature.AttackCooldown)
                    {
                        creature.AttackTimer = 0f;
                        // Bite / damage nearby attacking minions
                        foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>())
                        {
                            var minion = world.GetComponent<MinionComponent>(minionEntity);
                            if (minion.State == MinionState.Attacking && minion.TargetEntityId == entity.Id)
                            {
                                // Knockback / defeat minion
                                minion.State = MinionState.Idle;
                                minion.TargetEntityId = -1;
                                world.AddComponent(minionEntity, minion);
                                break;
                            }
                        }
                    }
                }
                else
                {
                    // Random 3D Wander
                    creature.WanderTimer -= deltaTime;
                    if (creature.WanderTimer <= 0f)
                    {
                        creature.WanderTimer = 3f + (float)_random.NextDouble() * 3f;
                        Vector2 randomCircle = new Vector2((float)_random.NextDouble() * 2f - 1f, (float)_random.NextDouble() * 2f - 1f);
                        if (randomCircle != Vector2.Zero) randomCircle.Normalize();
                        creature.WanderTarget = creature.WanderCenter + new Vector3(randomCircle.X * 5f, 0f, randomCircle.Y * 5f);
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

                transform.Position.Y = 0.6f; // Creature ground height
                world.AddComponent(entity, creature);
                world.AddComponent(entity, transform);
            }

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
    }
}
