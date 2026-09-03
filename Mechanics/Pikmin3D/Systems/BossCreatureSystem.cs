using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class BossCreatureSystem
    {
        private readonly Random _random = new Random();

        public void Update(World world, float deltaTime)
        {
            var leaderEntity = world.Query<SquadLeaderComponent, Transform3DComponent>().FirstOrDefault();

            foreach (var entity in world.Query<HostileCreatureComponent, Transform3DComponent>())
            {
                var creature = world.GetComponent<HostileCreatureComponent>(entity);
                var transform = world.GetComponent<Transform3DComponent>(entity);

                if (creature.IsDead) continue;

                // 1. WOLLYWOG STOMPER BEAST (Smooth Air Leap & Hover Apex Telegraph)
                if (creature.IsStomper)
                {
                    switch (creature.State)
                    {
                        case CreatureState.Wandering:
                        case CreatureState.Chasing:
                            float distToPlayer = leaderEntity != null ? Vector3.Distance(transform.Position, world.GetComponent<Transform3DComponent>(leaderEntity).Position) : 999f;
                            if (distToPlayer <= 10.0f)
                            {
                                creature.AttackTimer += deltaTime;
                                if (creature.AttackTimer >= 4.5f)
                                {
                                    creature.AttackTimer = 0f;
                                    creature.State = CreatureState.Jumping;
                                    creature.StateTimer = 2.2f;
                                    creature.JumpStartPos = transform.Position;

                                    Vector3 targetPos = transform.Position;
                                    if (leaderEntity != null && world.TryGetComponent<Transform3DComponent>(leaderEntity, out var leaderTrans))
                                    {
                                        targetPos = leaderTrans.Position;
                                    }
                                    creature.StompTargetPos = targetPos;
                                }
                            }
                            else
                            {
                                creature.AttackTimer = 0f;
                            }
                            break;

                        case CreatureState.Jumping:
                            creature.StateTimer -= deltaTime;
                            float totalDuration = 2.2f;
                            float t = MathHelper.Clamp(1.0f - (creature.StateTimer / totalDuration), 0f, 1f);

                            // Smooth 3D Trajectory with Hovering Apex at top of leap
                            Vector3 horizPos = Vector3.Lerp(creature.JumpStartPos, creature.StompTargetPos, t);
                            float arcHeight;

                            if (t < 0.4f)
                            {
                                // Ascend phase
                                float subT = t / 0.4f;
                                arcHeight = MathF.Sin(subT * MathF.PI * 0.5f) * 5.5f;
                            }
                            else if (t < 0.75f)
                            {
                                // Hover Apex Phase (gives player clear warning to run!)
                                float hoverJitter = (float)MathF.Sin(t * 30f) * 0.2f;
                                arcHeight = 5.5f + hoverJitter;
                            }
                            else
                            {
                                // Fast Slam Down phase
                                float subT = (t - 0.75f) / 0.25f;
                                arcHeight = (1.0f - subT) * 5.5f;
                            }

                            transform.Position = new Vector3(horizPos.X, 0.6f + arcHeight, horizPos.Z);

                            if (creature.StateTimer <= 0f)
                            {
                                creature.State = CreatureState.Stomping;
                                creature.StateTimer = 0.4f;
                                transform.Position = creature.StompTargetPos + new Vector3(0f, 0.6f, 0f);

                                // Impact crush on grounded non-whistled minions
                                float stompRadius = 3.5f;
                                foreach (var mEnt in world.Query<MinionComponent, Transform3DComponent>().ToList())
                                {
                                    var mComp = world.GetComponent<MinionComponent>(mEnt);
                                    var mTrans = world.GetComponent<Transform3DComponent>(mEnt);

                                    if (mComp.State == MinionState.Idle || mComp.State == MinionState.Following)
                                    {
                                        if (Vector3.Distance(transform.Position, mTrans.Position) <= stompRadius)
                                        {
                                            SpawnSoulEffect(world, mTrans.Position, MinionComponent.GetColor(mComp.Type));
                                            world.RemoveEntity(mEnt);
                                        }
                                    }
                                }
                            }
                            break;

                        case CreatureState.Stomping:
                            creature.StateTimer -= deltaTime;
                            if (creature.StateTimer <= 0f)
                            {
                                creature.State = CreatureState.Wandering;
                                creature.StateTimer = 0f;
                                transform.Position.Y = 0.6f;
                            }
                            break;
                    }
                }

                // 2. BURROWING SNAGRET SNAKE BEAST
                if (creature.IsBurrower)
                {
                    switch (creature.State)
                    {
                        case CreatureState.Burrowed:
                            transform.Position.Y = -2.0f; // Underground
                            if (leaderEntity != null && world.TryGetComponent<Transform3DComponent>(leaderEntity, out var lTrans))
                            {
                                if (Vector3.Distance(transform.Position, lTrans.Position) <= creature.DetectionRadius)
                                {
                                    creature.State = CreatureState.Erupting;
                                    creature.StateTimer = 0.8f;
                                    transform.Position = lTrans.Position + new Vector3(0f, -2.0f, 0f);
                                }
                            }
                            break;

                        case CreatureState.Erupting:
                            creature.StateTimer -= deltaTime;
                            transform.Position.Y = MathF.Min(0.6f, transform.Position.Y + 6.0f * deltaTime);

                            if (creature.StateTimer <= 0f)
                            {
                                creature.State = CreatureState.Chasing;
                                creature.StateTimer = 0f;
                                transform.Position.Y = 0.6f;
                            }
                            break;

                        case CreatureState.Chasing:
                            creature.StateTimer += deltaTime;
                            if (creature.StateTimer >= 6.0f)
                            {
                                creature.State = CreatureState.Burrowed;
                                creature.StateTimer = 0f;
                            }
                            break;
                    }
                }

                world.AddComponent(entity, creature);
                world.AddComponent(entity, transform);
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
