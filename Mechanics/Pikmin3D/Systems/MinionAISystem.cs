using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class MinionAISystem
    {
        private const float Gravity = 18f;
        private const float GroundLevel = 0.35f;

        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<MinionComponent, Transform3DComponent>())
            {
                var minion = world.GetComponent<MinionComponent>(entity);
                var transform = world.GetComponent<Transform3DComponent>(entity);

                switch (minion.State)
                {
                    case MinionState.Following:
                        UpdateFollowingState(world, entity, ref minion, ref transform, deltaTime);
                        break;

                    case MinionState.Thrown:
                        UpdateThrownState(world, entity, ref minion, ref transform, deltaTime);
                        break;

                    case MinionState.Attacking:
                        UpdateAttackingState(world, entity, ref minion, ref transform, deltaTime);
                        break;

                    case MinionState.Carrying:
                        // Position managed by CarryingSystem when attached to payload
                        break;

                    case MinionState.Idle:
                        // Stand by ground
                        if (transform.Position.Y > GroundLevel)
                        {
                            transform.Position.Y = MathF.Max(GroundLevel, transform.Position.Y - Gravity * deltaTime);
                        }
                        break;
                }

                world.AddComponent(entity, minion);
                world.AddComponent(entity, transform);
            }
        }

        private static void UpdateFollowingState(World world, Entity minionEntity, ref MinionComponent minion, ref Transform3DComponent transform, float deltaTime)
        {
            int leaderId = minion.LeaderEntityId;
            var leaderEntity = world.GetEntities().FirstOrDefault(e => e.Id == leaderId);
            if (leaderEntity == null || !world.TryGetComponent<Transform3DComponent>(leaderEntity, out var leaderTransform))
                return;

            Vector3 targetPos = leaderTransform.Position + minion.FormationOffset;
            targetPos.Y = GroundLevel;

            Vector3 delta = targetPos - transform.Position;
            delta.Y = 0f;
            float dist = delta.Length();

            if (dist > 0.15f)
            {
                Vector3 moveDir = Vector3.Normalize(delta);
                float speed = MathHelper.Clamp(dist * 6f, 2.5f, 9f);
                transform.Position += moveDir * speed * deltaTime;
                transform.Rotation.Y = (float)Math.Atan2(-moveDir.X, -moveDir.Z);
            }

            transform.Position.Y = GroundLevel;
        }

        private static void UpdateThrownState(World world, Entity minionEntity, ref MinionComponent minion, ref Transform3DComponent transform, float deltaTime)
        {
            // Apply air velocity and gravity
            minion.Velocity.Y -= Gravity * deltaTime;
            transform.Position += minion.Velocity * deltaTime;

            // Check collision with Hostile Creatures
            foreach (var creatureEntity in world.Query<HostileCreatureComponent, Transform3DComponent>())
            {
                var creature = world.GetComponent<HostileCreatureComponent>(creatureEntity);
                var creatureTrans = world.GetComponent<Transform3DComponent>(creatureEntity);

                if (creature.IsDead) continue;

                float dist = Vector3.Distance(transform.Position, creatureTrans.Position);
                if (dist < 1.4f)
                {
                    minion.State = MinionState.Attacking;
                    minion.TargetEntityId = creatureEntity.Id;
                    minion.Velocity = Vector3.Zero;
                    return;
                }
            }

            // Check collision with Carryables
            foreach (var carryableEntity in world.Query<CarryableComponent, Transform3DComponent>())
            {
                var carryableTrans = world.GetComponent<Transform3DComponent>(carryableEntity);
                float dist = Vector3.Distance(transform.Position, carryableTrans.Position);
                if (dist < 1.6f)
                {
                    minion.State = MinionState.Carrying;
                    minion.TargetEntityId = carryableEntity.Id;
                    minion.Velocity = Vector3.Zero;
                    return;
                }
            }

            // Check landing on ground
            if (transform.Position.Y <= GroundLevel)
            {
                transform.Position.Y = GroundLevel;
                minion.Velocity = Vector3.Zero;
                minion.State = MinionState.Idle;
            }
        }

        private static void UpdateAttackingState(World world, Entity minionEntity, ref MinionComponent minion, ref Transform3DComponent transform, float deltaTime)
        {
            int targetId = minion.TargetEntityId;
            var targetEntity = world.GetEntities().FirstOrDefault(e => e.Id == targetId);
            if (targetEntity == null || !world.TryGetComponent<HostileCreatureComponent>(targetEntity, out var creature) || creature.IsDead)
            {
                minion.State = MinionState.Idle;
                minion.TargetEntityId = -1;
                return;
            }

            if (world.TryGetComponent<Transform3DComponent>(targetEntity, out var creatureTrans))
            {
                // Latch onto creature surface
                Vector3 offsetDir = Vector3.Normalize(transform.Position - creatureTrans.Position);
                if (offsetDir == Vector3.Zero) offsetDir = Vector3.Forward;
                transform.Position = creatureTrans.Position + offsetDir * 0.9f + new Vector3(0f, 0.4f, 0f);

                // Periodic attack damage
                minion.AttackTimer += deltaTime;
                if (minion.AttackTimer >= 0.75f)
                {
                    minion.AttackTimer = 0f;
                    creature.CurrentHealth -= minion.AttackDamage;
                    world.AddComponent(targetEntity, creature);
                }
            }
        }
    }
}
