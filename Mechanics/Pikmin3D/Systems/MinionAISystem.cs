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

                switch (minion.State)
                {
                    case MinionState.NoticeReaction:
                        // (7) Whistle Anticipation & Notice Hop Reaction
                        minion.ReactionTimer -= deltaTime;
                        transform.Position.Y += MathF.Sin(minion.ReactionTimer * 30f) * 0.05f;

                        if (minion.ReactionTimer <= 0f)
                        {
                            minion.State = MinionState.Following;
                        }
                        break;

                    case MinionState.Following:
                        if (hasLeader)
                        {
                            Vector3 targetPos = leaderPos + minion.FormationOffset;
                            targetPos.Y = minion.Type == MinionType.Winged ? 1.55f : 0.35f;

                            Vector3 delta = targetPos - transform.Position;
                            float distance = delta.Length();

                            // (8) Minion Spatial Boids Separation (soft repulsion force to prevent stacking)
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

                            if (distance > 0.5f)
                            {
                                Vector3 moveDir = Vector3.Normalize(delta + separationForce * 0.4f);
                                float maxSpeed = (minion.Type == MinionType.Blue ? 7.2f : 5.0f) * minion.SpeedMultiplier;
                                Vector3 targetVel = moveDir * maxSpeed;

                                minion.Velocity = Vector3.Lerp(minion.Velocity, targetVel, 10.0f * deltaTime);
                                transform.Position += minion.Velocity * deltaTime;
                            }
                            else
                            {
                                minion.Velocity = Vector3.Lerp(minion.Velocity, Vector3.Zero, 12.0f * deltaTime);
                                transform.Position += separationForce * 1.5f * deltaTime;
                            }
                        }
                        break;

                    case MinionState.Thrown:
                        // Perform Full 3D Thrown Parabolic Flight Arc
                        transform.Position += minion.Velocity * deltaTime;
                        minion.Velocity.Y -= 18f * deltaTime; // Gravity

                        // Wall Collision Check (Bounce off static walls)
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

                        // Landing check ONLY when descending (Velocity.Y <= 0) and reaching ground surface Y
                        float groundY = minion.Type == MinionType.Winged ? 1.55f : 0.35f;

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
                                foreach (var boulderEntity in world.Query<PushableBoulderComponent, Transform3DComponent>())
                                {
                                    var boulderTrans = world.GetComponent<Transform3DComponent>(boulderEntity);
                                    var boulder = world.GetComponent<PushableBoulderComponent>(boulderEntity);

                                    if (!boulder.IsComplete && Vector3.Distance(transform.Position, boulderTrans.Position) <= 2.8f)
                                    {
                                        minion.State = MinionState.Pushing;
                                        minion.TargetEntityId = boulderEntity.Id;
                                        if (boulder.AttachedPusherIds != null && !boulder.AttachedPusherIds.Contains(entity.Id))
                                        {
                                            boulder.AttachedPusherIds.Add(entity.Id);
                                        }
                                        world.AddComponent(boulderEntity, boulder);
                                        snappedTarget = true;
                                        break;
                                    }
                                }
                            }

                            if (!snappedTarget)
                            {
                                foreach (var creatureEntity in world.Query<HostileCreatureComponent, Transform3DComponent>())
                                {
                                    var cTrans = world.GetComponent<Transform3DComponent>(creatureEntity);
                                    var creature = world.GetComponent<HostileCreatureComponent>(creatureEntity);

                                    if (!creature.IsDead && Vector3.Distance(transform.Position, cTrans.Position) <= creature.DetectionRadius * 0.45f)
                                    {
                                        minion.State = MinionState.Attacking;
                                        minion.TargetEntityId = creatureEntity.Id;
                                        snappedTarget = true;
                                        break;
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

                                    // Digging hop motion
                                    transform.Position.Y = 0.35f + MathF.Sin(mound.CurrentDigProgress * 15f) * 0.12f;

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
                                        creature.HitFlashTimer = 0.15f; // (10) Enemy hit flash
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
                        if (minion.DisbandTargetPos != Vector3.Zero)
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

                // Environmental Hazard Checks
                if (minion.State != MinionState.Thrown && minion.State != MinionState.Panicking)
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
