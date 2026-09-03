using System;
using System.Linq;
using ECS_Base.Mechanics.Collision3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class MinionAISystem
    {
        public void Update(World world, float deltaTime)
        {
            var leaderEntity = world.Query<SquadLeaderComponent, Transform3DComponent>().FirstOrDefault();
            Vector3 leaderPos = Vector3.Zero;
            bool hasLeader = false;

            if (leaderEntity != null)
            {
                leaderPos = world.GetComponent<Transform3DComponent>(leaderEntity).Position;
                hasLeader = true;
            }

            var allMinions = world.Query<MinionComponent, Transform3DComponent>()
                .Select(e => (Entity: e, Comp: world.GetComponent<MinionComponent>(e), Trans: world.GetComponent<Transform3DComponent>(e)))
                .ToList();

            foreach (var item in allMinions)
            {
                var minion = item.Comp;
                var transform = item.Trans;
                var entity = item.Entity;

                float groundY = minion.Type == MinionType.Winged ? 1.55f : 0.35f;

                // Continuous Gravity for non-winged minions
                if (minion.Type != MinionType.Winged && minion.State != MinionState.Thrown)
                {
                    if (transform.Position.Y > groundY)
                    {
                        minion.Velocity.Y -= 18f * deltaTime;
                        transform.Position.Y = MathF.Max(groundY, transform.Position.Y + minion.Velocity.Y * deltaTime);
                    }
                    else
                    {
                        transform.Position.Y = groundY;
                        minion.Velocity.Y = 0f;
                    }
                }

                switch (minion.State)
                {
                    case MinionState.NoticeReaction:
                        minion.ReactionTimer -= deltaTime;
                        transform.Position.Y += MathF.Sin(minion.ReactionTimer * 30f) * 0.04f;

                        if (minion.ReactionTimer <= 0f)
                        {
                            minion.State = MinionState.Following;
                        }
                        break;

                    case MinionState.Following:
                        if (hasLeader)
                        {
                            Vector3 targetPos = leaderPos + minion.FormationOffset;
                            targetPos.Y = groundY;

                            Vector3 delta = targetPos - transform.Position;
                            float distance = delta.Length();

                            Vector3 separationForce = Vector3.Zero;
                            foreach (var other in allMinions)
                            {
                                if (other.Entity.Id != entity.Id)
                                {
                                    Vector3 sepDelta = transform.Position - other.Trans.Position;
                                    sepDelta.Y = 0f;
                                    float sepDist = sepDelta.Length();
                                    if (sepDist > 0.001f && sepDist < 0.65f)
                                    {
                                        separationForce += Vector3.Normalize(sepDelta) * ((0.65f - sepDist) / 0.65f);
                                    }
                                }
                            }

                            if (distance > 0.4f)
                            {
                                Vector3 moveDir = Vector3.Normalize(delta + separationForce * 0.4f);

                                // (4) NECTAR / FLOWER PIKMIN SPEED CLAMP: Max follow speed = 5.2m/s (NEVER exceeds player 5.5m/s!)
                                float desiredSpeed = MathF.Min(5.2f, distance * 3.5f * minion.SpeedMultiplier);
                                Vector3 targetVel = moveDir * desiredSpeed;

                                // Smooth acceleration dampening to eliminate jittering
                                minion.Velocity = Vector3.Lerp(minion.Velocity, targetVel, 8.0f * deltaTime);
                                transform.Position += minion.Velocity * deltaTime;
                            }
                            else
                            {
                                minion.Velocity = Vector3.Lerp(minion.Velocity, Vector3.Zero, 12.0f * deltaTime);
                                transform.Position += separationForce * 1.2f * deltaTime;
                            }
                        }
                        break;

                    case MinionState.Thrown:
                        transform.Position += minion.Velocity * deltaTime;
                        minion.Velocity.Y -= 18f * deltaTime;

                        foreach (var wallEnt in world.Query<Collider3DComponent, Transform3DComponent>())
                        {
                            var collider = world.GetComponent<Collider3DComponent>(wallEnt);
                            if (collider.IsStatic)
                            {
                                var wallTrans = world.GetComponent<Transform3DComponent>(wallEnt);
                                BoundingBox wallBox = new BoundingBox(
                                    wallTrans.Position - collider.HalfExtents,
                                    wallTrans.Position + collider.HalfExtents
                                );
                                BoundingSphere minionSphere = new BoundingSphere(transform.Position, 0.4f);

                                if (wallBox.Intersects(minionSphere))
                                {
                                    minion.Velocity.X = -minion.Velocity.X * 0.4f;
                                    minion.Velocity.Z = -minion.Velocity.Z * 0.4f;
                                    break;
                                }
                            }
                        }

                        if (minion.Velocity.Y <= 0f && transform.Position.Y <= groundY)
                        {
                            transform.Position.Y = groundY;
                            minion.Velocity = Vector3.Zero;

                            bool snappedTarget = false;

                            if (minion.TargetEntityId != -1)
                            {
                                var tEnt = world.GetEntities().FirstOrDefault(e => e.Id == minion.TargetEntityId);
                                if (tEnt != null && world.TryGetComponent<Transform3DComponent>(tEnt, out var tTrans))
                                {
                                    float distToLock = Vector3.Distance(transform.Position, tTrans.Position);
                                    if (distToLock <= 4.5f)
                                    {
                                        if (world.HasComponent<HostileCreatureComponent>(tEnt))
                                            minion.State = MinionState.Attacking;
                                        else if (world.HasComponent<CarryableComponent>(tEnt))
                                            minion.State = MinionState.Carrying;
                                        else if (world.HasComponent<PushableBoulderComponent>(tEnt))
                                            minion.State = MinionState.Pushing;
                                        else if (world.HasComponent<BuriedMoundComponent>(tEnt))
                                            minion.State = MinionState.Digging;

                                        snappedTarget = true;
                                    }
                                }
                            }

                            if (!snappedTarget)
                            {
                                foreach (var carryEntity in world.Query<CarryableComponent, Transform3DComponent>())
                                {
                                    var cTrans = world.GetComponent<Transform3DComponent>(carryEntity);
                                    if (Vector3.Distance(transform.Position, cTrans.Position) <= 2.2f)
                                    {
                                        minion.State = MinionState.Carrying;
                                        minion.TargetEntityId = carryEntity.Id;
                                        snappedTarget = true;
                                        break;
                                    }
                                }
                            }

                            if (!snappedTarget)
                            {
                                foreach (var moundEntity in world.Query<BuriedMoundComponent, Transform3DComponent>())
                                {
                                    var moundTrans = world.GetComponent<Transform3DComponent>(moundEntity);
                                    var mound = world.GetComponent<BuriedMoundComponent>(moundEntity);
                                    if (!mound.IsFullyDug && Vector3.Distance(transform.Position, moundTrans.Position) <= 2.8f)
                                    {
                                        minion.State = MinionState.Digging;
                                        minion.TargetEntityId = moundEntity.Id;
                                        snappedTarget = true;
                                        break;
                                    }
                                }
                            }

                            if (!snappedTarget)
                            {
                                minion.State = MinionState.Idle;
                            }
                        }
                        break;

                    case MinionState.Digging:
                        if (minion.TargetEntityId != -1)
                        {
                            var mEnt = world.GetEntities().FirstOrDefault(e => e.Id == minion.TargetEntityId);
                            if (mEnt != null && world.TryGetComponent<BuriedMoundComponent>(mEnt, out var mound) && world.TryGetComponent<Transform3DComponent>(mEnt, out var moundTrans))
                            {
                                Vector3 digTarget = moundTrans.Position;
                                Vector3 dDelta = digTarget - transform.Position;
                                if (dDelta.Length() > 0.5f)
                                {
                                    transform.Position += Vector3.Normalize(dDelta) * 5f * deltaTime;
                                }
                                else
                                {
                                    mound.CurrentDigProgress += deltaTime * 1.5f;
                                    world.AddComponent(mEnt, mound);

                                    transform.Position.Y = groundY + MathF.Sin(mound.CurrentDigProgress * 15f) * 0.12f;

                                    if (mound.IsFullyDug)
                                    {
                                        minion.State = MinionState.Idle;
                                        minion.TargetEntityId = -1;
                                    }
                                }
                            }
                            else
                            {
                                minion.State = MinionState.Idle;
                                minion.TargetEntityId = -1;
                            }
                        }
                        break;

                    case MinionState.Attacking:
                        if (minion.TargetEntityId != -1)
                        {
                            var targetEnt = world.GetEntities().FirstOrDefault(e => e.Id == minion.TargetEntityId);
                            if (targetEnt != null && world.TryGetComponent<HostileCreatureComponent>(targetEnt, out var creature) && world.TryGetComponent<Transform3DComponent>(targetEnt, out var cTrans))
                            {
                                Vector3 mouthOffset = cTrans.Position + new Vector3(0f, 0.4f, 0f);
                                Vector3 delta = mouthOffset - transform.Position;

                                if (delta.Length() > 0.8f)
                                {
                                    transform.Position += Vector3.Normalize(delta) * 7f * minion.SpeedMultiplier * deltaTime;
                                }
                                else
                                {
                                    minion.AttackTimer += deltaTime;
                                    if (minion.AttackTimer >= 0.5f)
                                    {
                                        minion.AttackTimer = 0f;
                                        creature.CurrentHealth -= minion.AttackDamage;
                                        creature.HitFlashTimer = 0.15f;
                                        world.AddComponent(targetEnt, creature);
                                    }
                                }
                            }
                            else
                            {
                                minion.State = MinionState.Idle;
                                minion.TargetEntityId = -1;
                            }
                        }
                        break;

                    case MinionState.Pushing:
                        if (minion.TargetEntityId != -1)
                        {
                            var bEnt = world.GetEntities().FirstOrDefault(e => e.Id == minion.TargetEntityId);
                            if (bEnt == null || !world.TryGetComponent<PushableBoulderComponent>(bEnt, out var boulder) || boulder.IsComplete)
                            {
                                minion.State = MinionState.Idle;
                                minion.TargetEntityId = -1;
                            }
                        }
                        break;

                    case MinionState.Panicking:
                        minion.PanicTimer -= deltaTime;
                        Vector3 jitter = new Vector3((float)MathF.Sin(minion.PanicTimer * 20f) * 0.08f, 0f, (float)MathF.Cos(minion.PanicTimer * 20f) * 0.08f);
                        transform.Position += jitter;

                        if (minion.PanicTimer <= 0f)
                        {
                            world.RemoveEntity(entity);
                            continue;
                        }
                        break;

                    case MinionState.Idle:
                        foreach (var carryEnt in world.Query<CarryableComponent, Transform3DComponent>())
                        {
                            var cComp = world.GetComponent<CarryableComponent>(carryEnt);
                            var cTrans = world.GetComponent<Transform3DComponent>(carryEnt);

                            if (!cComp.IsLifted && Vector3.Distance(transform.Position, cTrans.Position) <= 3.0f)
                            {
                                minion.State = MinionState.Carrying;
                                minion.TargetEntityId = carryEnt.Id;
                                break;
                            }
                        }

                        if (minion.State == MinionState.Idle && minion.DisbandTargetPos != Vector3.Zero)
                        {
                            Vector3 dDelta = minion.DisbandTargetPos - transform.Position;
                            dDelta.Y = 0f;
                            if (dDelta.Length() > 0.3f)
                            {
                                transform.Position += Vector3.Normalize(dDelta) * 4.5f * minion.SpeedMultiplier * deltaTime;
                            }
                            else
                            {
                                minion.DisbandTargetPos = Vector3.Zero;
                            }
                        }
                        break;
                }

                if (minion.WhistleRescueTimer > 0f)
                {
                    minion.WhistleRescueTimer -= deltaTime;
                }

                // ENVIRONMENTAL HAZARD CHECKS (Pikmin panic when touching non-immune hazards unless whistled rescue is active)
                if (minion.State != MinionState.Thrown && minion.State != MinionState.Panicking && minion.WhistleRescueTimer <= 0f)
                {
                    foreach (var hazardEntity in world.Query<HazardZoneComponent>())
                    {
                        var hazard = world.GetComponent<HazardZoneComponent>(hazardEntity);

                        if ((hazard.Type == HazardType.Fire && minion.Type == MinionType.Red) ||
                            (hazard.Type == HazardType.Water && minion.Type == MinionType.Blue))
                        {
                            continue;
                        }

                        if (Vector3.Distance(transform.Position, hazard.Center) <= hazard.Radius)
                        {
                            minion.State = MinionState.Panicking;
                            minion.PanicTimer = 5.0f;
                            minion.PanicHazard = hazard.Type;
                            minion.TargetEntityId = -1;
                            break;
                        }
                    }
                }

                world.AddComponent(entity, minion);
                world.AddComponent(entity, transform);
            }
        }
    }
}
