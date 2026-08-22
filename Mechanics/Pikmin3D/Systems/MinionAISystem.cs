using System;
using System.Collections.Generic;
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
            var random = new Random();
            var faintedMinions = new List<Entity>();

            foreach (var entity in world.Query<MinionComponent, Transform3DComponent>())
            {
                var minion = world.GetComponent<MinionComponent>(entity);
                var transform = world.GetComponent<Transform3DComponent>(entity);

                // --- HAZARD DETECTION (Ignored while Thrown in air) ---
                if (minion.State != MinionState.Thrown)
                {
                    CheckHazards(world, entity, ref minion, ref transform, deltaTime);
                }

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

                    case MinionState.Panicking:
                        if (UpdatePanickingState(ref minion, ref transform, deltaTime, random))
                        {
                            faintedMinions.Add(entity);
                        }
                        break;

                    case MinionState.Carrying:
                        // Managed by CarryingSystem
                        break;

                    case MinionState.Idle:
                        float targetY = minion.Type == MinionType.Winged ? GroundLevel + 1.2f : GroundLevel;
                        if (transform.Position.Y > targetY)
                        {
                            transform.Position.Y = MathF.Max(targetY, transform.Position.Y - Gravity * deltaTime);
                        }
                        break;
                }

                world.AddComponent(entity, minion);
                world.AddComponent(entity, transform);
            }

            // Process fainted minions that expired in fire/water without being whistled
            foreach (var fEnt in faintedMinions)
            {
                if (world.TryGetComponent<Transform3DComponent>(fEnt, out var fTrans) && world.TryGetComponent<MinionComponent>(fEnt, out var fComp))
                {
                    SpawnSoulEffect(world, fTrans.Position, MinionComponent.GetColor(fComp.Type));
                }
                world.RemoveEntity(fEnt);
            }
        }

        private static void CheckHazards(World world, Entity minionEntity, ref MinionComponent minion, ref Transform3DComponent transform, float deltaTime)
        {
            if (minion.State == MinionState.Panicking) return;

            foreach (var hzEntity in world.Query<HazardZoneComponent>())
            {
                var hazard = world.GetComponent<HazardZoneComponent>(hzEntity);
                float dist = Vector3.Distance(new Vector3(transform.Position.X, 0f, transform.Position.Z), new Vector3(hazard.Center.X, 0f, hazard.Center.Z));

                if (dist <= hazard.Radius)
                {
                    if (hazard.Type == HazardType.Fire && minion.Type != MinionType.Red)
                    {
                        minion.State = MinionState.Panicking;
                        minion.PanicHazard = HazardType.Fire;
                        minion.PanicTimer = 5.0f; // 5 seconds to whistle before fainting
                        return;
                    }

                    if (hazard.Type == HazardType.Water && minion.Type != MinionType.Blue && minion.Type != MinionType.Winged)
                    {
                        minion.State = MinionState.Panicking;
                        minion.PanicHazard = HazardType.Water;
                        minion.PanicTimer = 5.0f; // 5 seconds to whistle before drowning
                        return;
                    }
                }
            }
        }

        private static bool UpdatePanickingState(ref MinionComponent minion, ref Transform3DComponent transform, float deltaTime, Random random)
        {
            minion.PanicTimer -= deltaTime;
            if (minion.PanicTimer <= 0f)
            {
                return true; // Fainted!
            }

            // Run erratically
            Vector3 panicDir = new Vector3((float)random.NextDouble() * 2f - 1f, 0f, (float)random.NextDouble() * 2f - 1f);
            if (panicDir != Vector3.Zero) panicDir.Normalize();
            transform.Position += panicDir * 4.5f * deltaTime;
            return false;
        }

        private static void UpdateFollowingState(World world, Entity minionEntity, ref MinionComponent minion, ref Transform3DComponent transform, float deltaTime)
        {
            int leaderId = minion.LeaderEntityId;
            var leaderEntity = world.GetEntities().FirstOrDefault(e => e.Id == leaderId);
            if (leaderEntity == null || !world.TryGetComponent<Transform3DComponent>(leaderEntity, out var leaderTransform))
                return;

            Vector3 targetPos = leaderTransform.Position + minion.FormationOffset;
            targetPos.Y = minion.Type == MinionType.Winged ? GroundLevel + 1.2f : GroundLevel;

            Vector3 delta = targetPos - transform.Position;
            delta.Y = 0f;
            float dist = delta.Length();

            if (dist > 0.15f)
            {
                Vector3 moveDir = Vector3.Normalize(delta);
                float speedMultiplier = minion.Type == MinionType.Blue ? 1.5f : 1.0f;
                float speed = MathHelper.Clamp(dist * 6f, 2.5f, 9f) * speedMultiplier;
                transform.Position += moveDir * speed * deltaTime;
                transform.Rotation.Y = (float)Math.Atan2(-moveDir.X, -moveDir.Z);
            }

            transform.Position.Y = targetPos.Y;
        }

        private static void UpdateThrownState(World world, Entity minionEntity, ref MinionComponent minion, ref Transform3DComponent transform, float deltaTime)
        {
            minion.Velocity.Y -= Gravity * deltaTime;
            transform.Position += minion.Velocity * deltaTime;

            float landingY = minion.Type == MinionType.Winged ? GroundLevel + 1.2f : GroundLevel;

            // --- MAGNETIC AUTO-SEEKING TARGET SNAP ---
            float magneticRadius = 2.5f;

            // 1. Check Creatures
            foreach (var creatureEntity in world.Query<HostileCreatureComponent, Transform3DComponent>())
            {
                var creature = world.GetComponent<HostileCreatureComponent>(creatureEntity);
                var creatureTrans = world.GetComponent<Transform3DComponent>(creatureEntity);

                if (creature.IsDead) continue;

                if (Vector3.Distance(transform.Position, creatureTrans.Position) <= magneticRadius)
                {
                    minion.State = MinionState.Attacking;
                    minion.TargetEntityId = creatureEntity.Id;
                    minion.Velocity = Vector3.Zero;
                    return;
                }
            }

            // 2. Check Breakable Walls
            foreach (var wallEntity in world.Query<BreakableWallComponent, Transform3DComponent>())
            {
                var wall = world.GetComponent<BreakableWallComponent>(wallEntity);
                var wallTrans = world.GetComponent<Transform3DComponent>(wallEntity);

                if (wall.IsDestroyed) continue;

                if (Vector3.Distance(transform.Position, wallTrans.Position) <= magneticRadius)
                {
                    minion.State = MinionState.Attacking;
                    minion.TargetEntityId = wallEntity.Id;
                    minion.Velocity = Vector3.Zero;
                    return;
                }
            }

            // 3. Check Carryables
            foreach (var carryableEntity in world.Query<CarryableComponent, Transform3DComponent>())
            {
                var carryableTrans = world.GetComponent<Transform3DComponent>(carryableEntity);
                if (Vector3.Distance(transform.Position, carryableTrans.Position) <= magneticRadius)
                {
                    minion.State = MinionState.Carrying;
                    minion.TargetEntityId = carryableEntity.Id;
                    minion.Velocity = Vector3.Zero;
                    return;
                }
            }

            // Ground landing
            if (minion.Velocity.Y <= 0f && transform.Position.Y <= landingY)
            {
                transform.Position.Y = landingY;
                minion.Velocity = Vector3.Zero;
                minion.State = MinionState.Idle;
            }
        }

        private static void UpdateAttackingState(World world, Entity minionEntity, ref MinionComponent minion, ref Transform3DComponent transform, float deltaTime)
        {
            int targetId = minion.TargetEntityId;
            var targetEntity = world.GetEntities().FirstOrDefault(e => e.Id == targetId);

            if (targetEntity == null)
            {
                minion.State = MinionState.Idle;
                minion.TargetEntityId = -1;
                return;
            }

            // Attack Hostile Creature
            if (world.TryGetComponent<HostileCreatureComponent>(targetEntity, out var creature))
            {
                if (creature.IsDead)
                {
                    minion.State = MinionState.Idle;
                    minion.TargetEntityId = -1;
                    return;
                }

                if (world.TryGetComponent<Transform3DComponent>(targetEntity, out var creatureTrans))
                {
                    Vector3 offsetDir = Vector3.Normalize(transform.Position - creatureTrans.Position);
                    if (offsetDir == Vector3.Zero) offsetDir = Vector3.Forward;
                    float heightOffset = minion.Type == MinionType.Winged ? 1.2f : 0.4f;
                    transform.Position = creatureTrans.Position + offsetDir * 0.9f + new Vector3(0f, heightOffset, 0f);

                    minion.AttackTimer += deltaTime;
                    if (minion.AttackTimer >= 0.75f)
                    {
                        minion.AttackTimer = 0f;
                        creature.CurrentHealth -= minion.AttackDamage;
                        world.AddComponent(targetEntity, creature);
                    }
                }
            }

            // Attack Breakable Wall
            if (world.TryGetComponent<BreakableWallComponent>(targetEntity, out var wall))
            {
                if (wall.IsDestroyed)
                {
                    minion.State = MinionState.Idle;
                    minion.TargetEntityId = -1;
                    return;
                }

                if (world.TryGetComponent<Transform3DComponent>(targetEntity, out var wallTrans))
                {
                    Vector3 offsetDir = Vector3.Normalize(transform.Position - wallTrans.Position);
                    if (offsetDir == Vector3.Zero) offsetDir = Vector3.Forward;
                    transform.Position = wallTrans.Position + offsetDir * 1.2f + new Vector3(0f, 0.4f, 0f);

                    minion.AttackTimer += deltaTime;
                    if (minion.AttackTimer >= 0.65f)
                    {
                        minion.AttackTimer = 0f;
                        wall.CurrentHealth -= minion.AttackDamage;
                        world.AddComponent(targetEntity, wall);
                    }
                }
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
