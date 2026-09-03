using System;
using System.Linq;
using ECS_Base.Mechanics.Collision3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement3D.Components;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class PuzzleObstacleSystem
    {
        public void Update(World world, float deltaTime)
        {
            // 1. PUSHABLE BOULDERS
            foreach (var boulderEntity in world.Query<PushableBoulderComponent, Transform3DComponent>())
            {
                var boulder = world.GetComponent<PushableBoulderComponent>(boulderEntity);
                var boulderTrans = world.GetComponent<Transform3DComponent>(boulderEntity);

                if (boulder.IsComplete) continue;

                boulder.AttachedPusherIds?.RemoveAll(id =>
                {
                    var mEnt = world.GetEntities().FirstOrDefault(e => e.Id == id);
                    if (mEnt == null) return true;
                    if (!world.TryGetComponent<MinionComponent>(mEnt, out var mComp)) return true;
                    return mComp.State != MinionState.Pushing || mComp.TargetEntityId != boulderEntity.Id;
                });

                int pusherCount = boulder.AttachedPusherIds?.Count ?? 0;

                if (pusherCount >= boulder.RequiredPushers)
                {
                    float moveStep = 2.0f * deltaTime;
                    boulderTrans.Position += boulder.PushDirection * moveStep;
                    boulder.MovedDistance += moveStep;

                    for (int i = 0; i < pusherCount; i++)
                    {
                        int mId = boulder.AttachedPusherIds[i];
                        var mEnt = world.GetEntities().FirstOrDefault(e => e.Id == mId);
                        if (mEnt != null && world.TryGetComponent<Transform3DComponent>(mEnt, out var mTrans))
                        {
                            mTrans.Position += boulder.PushDirection * moveStep;
                            world.AddComponent(mEnt, mTrans);
                        }
                    }

                    if (boulder.IsComplete)
                    {
                        foreach (int mId in boulder.AttachedPusherIds)
                        {
                            var mEnt = world.GetEntities().FirstOrDefault(e => e.Id == mId);
                            if (mEnt != null && world.TryGetComponent<MinionComponent>(mEnt, out var mComp))
                            {
                                mComp.State = MinionState.Idle;
                                mComp.TargetEntityId = -1;
                                world.AddComponent(mEnt, mComp);
                            }
                        }
                    }
                }

                world.AddComponent(boulderEntity, boulder);
                world.AddComponent(boulderEntity, boulderTrans);
            }

            // 2. MUSHROOM BOUNCE PADS
            foreach (var padEntity in world.Query<MushroomBouncePadComponent, Transform3DComponent>())
            {
                var pad = world.GetComponent<MushroomBouncePadComponent>(padEntity);
                var padTrans = world.GetComponent<Transform3DComponent>(padEntity);

                foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>())
                {
                    var minion = world.GetComponent<MinionComponent>(minionEntity);
                    var minionTrans = world.GetComponent<Transform3DComponent>(minionEntity);

                    if (minion.Type == MinionType.Yellow && (minion.State == MinionState.Idle || minion.State == MinionState.Thrown))
                    {
                        if (Vector3.Distance(minionTrans.Position, padTrans.Position) <= 1.8f)
                        {
                            float flightTime = 0.8f;
                            Vector3 delta = pad.TargetLandingPos - minionTrans.Position;
                            Vector3 horizontalVelocity = new Vector3(delta.X, 0f, delta.Z) / flightTime;
                            float verticalVelocity = (delta.Y / flightTime) + (0.5f * 18f * flightTime) + pad.LaunchForce;

                            minion.State = MinionState.Thrown;
                            minion.Velocity = horizontalVelocity + new Vector3(0f, verticalVelocity, 0f);

                            world.AddComponent(minionEntity, minion);
                        }
                    }
                }
            }

            // 3. (24) STEAM GEYSERS & UPDRAFT VENTS (LAUNCHES PLAYER & ALL PIKMIN TYPES!)
            foreach (var ventEntity in world.Query<AirUpdraftVentComponent, Transform3DComponent>())
            {
                var vent = world.GetComponent<AirUpdraftVentComponent>(ventEntity);
                var ventTrans = world.GetComponent<Transform3DComponent>(ventEntity);

                // Launch Leader (Player)
                foreach (var pEnt in world.Query<PlayerComponent, Transform3DComponent, CharacterController3DComponent>())
                {
                    var pTrans = world.GetComponent<Transform3DComponent>(pEnt);
                    var pChar = world.GetComponent<CharacterController3DComponent>(pEnt);
                    if (Vector3.Distance(pTrans.Position, ventTrans.Position) <= 1.8f && pChar.VerticalVelocity <= 0.5f)
                    {
                        pChar.VerticalVelocity = vent.LaunchForce;
                        pChar.IsGrounded = false;
                        world.AddComponent(pEnt, pChar);
                    }
                }

                // Launch ALL Pikmin types (if not whistled)!
                foreach (var mEnt in world.Query<MinionComponent, Transform3DComponent>())
                {
                    var minion = world.GetComponent<MinionComponent>(mEnt);
                    var mTrans = world.GetComponent<Transform3DComponent>(mEnt);

                    if (Vector3.Distance(mTrans.Position, ventTrans.Position) <= 1.8f &&
                        minion.State != MinionState.Thrown && minion.State != MinionState.Following && minion.State != MinionState.NoticeReaction)
                    {
                        float flightTime = 0.85f;
                        Vector3 delta = vent.TargetLandingPos - mTrans.Position;
                        Vector3 horizontalVelocity = new Vector3(delta.X, 0f, delta.Z) / flightTime;
                        float verticalVelocity = (delta.Y / flightTime) + (0.5f * 18f * flightTime);

                        minion.State = MinionState.Thrown;
                        minion.Velocity = horizontalVelocity + new Vector3(0f, verticalVelocity, 0f);
                        world.AddComponent(mEnt, minion);
                    }
                }
            }

            // 4. (23) COUNTERWEIGHT SEESAW SCALE BALANCE PUZZLE
            foreach (var seesawEntity in world.Query<CounterweightSeesawComponent, Transform3DComponent>())
            {
                var seesaw = world.GetComponent<CounterweightSeesawComponent>(seesawEntity);
                var sTrans = world.GetComponent<Transform3DComponent>(seesawEntity);

                Vector3 leftPlatformPos = sTrans.Position + new Vector3(-2.2f, seesaw.LeftHeight, 0f);
                Vector3 rightPlatformPos = sTrans.Position + new Vector3(2.2f, seesaw.RightHeight, 0f);

                int leftCount = 0, rightCount = 0;

                foreach (var mEnt in world.Query<MinionComponent, Transform3DComponent>())
                {
                    var mTrans = world.GetComponent<Transform3DComponent>(mEnt);
                    if (Vector3.Distance(mTrans.Position, leftPlatformPos) <= 1.6f) leftCount++;
                    if (Vector3.Distance(mTrans.Position, rightPlatformPos) <= 1.6f) rightCount++;
                }

                seesaw.LeftMinionCount = leftCount;
                seesaw.RightMinionCount = rightCount;

                // Adjust balance heights dynamically
                if (leftCount > rightCount)
                {
                    seesaw.LeftHeight = MathF.Max(0.5f, seesaw.LeftHeight - 2.5f * deltaTime);
                    seesaw.RightHeight = MathF.Min(5.0f, seesaw.RightHeight + 2.5f * deltaTime);
                }
                else if (rightCount > leftCount)
                {
                    seesaw.RightHeight = MathF.Max(0.5f, seesaw.RightHeight - 2.5f * deltaTime);
                    seesaw.LeftHeight = MathF.Min(5.0f, seesaw.LeftHeight + 2.5f * deltaTime);
                }

                world.AddComponent(seesawEntity, seesaw);
            }

            // 5. (25) ELECTRIC CIRCUIT WIRE PUZZLE
            foreach (var circuitEntity in world.Query<ElectricCircuitComponent, Transform3DComponent>())
            {
                var circuit = world.GetComponent<ElectricCircuitComponent>(circuitEntity);
                var cTrans = world.GetComponent<Transform3DComponent>(circuitEntity);

                int yellowCount = 0;
                foreach (var mEnt in world.Query<MinionComponent, Transform3DComponent>())
                {
                    var minion = world.GetComponent<MinionComponent>(mEnt);
                    var mTrans = world.GetComponent<Transform3DComponent>(mEnt);

                    if (minion.Type == MinionType.Yellow && Vector3.Distance(mTrans.Position, cTrans.Position) <= 3.2f)
                    {
                        yellowCount++;
                    }
                }

                circuit.ConnectedYellowPikmin = yellowCount;
                circuit.IsPowered = yellowCount >= circuit.RequiredYellowPikmin;

                world.AddComponent(circuitEntity, circuit);
            }

            // 6. (26) BURIED DIRT MOUNDS
            foreach (var moundEntity in world.Query<BuriedMoundComponent, Transform3DComponent>())
            {
                var mound = world.GetComponent<BuriedMoundComponent>(moundEntity);
                var mTrans = world.GetComponent<Transform3DComponent>(moundEntity);

                if (!mound.IsFullyDug && mound.CurrentDigProgress >= mound.MaxDigProgress)
                {
                    mound.IsFullyDug = true;

                    // Unearth buried treasure payload!
                    var treasure = world.CreateEntity();
                    world.AddComponent(treasure, new Transform3DComponent(mTrans.Position + new Vector3(0f, 0.6f, 0f)));
                    world.AddComponent(treasure, new CarryableComponent("Unburied Acorn Treasure", 6, 12, 10, new Vector3(1.4f, 0.8f, 1.4f), Color.Gold, isTreasure: true, capacityReward: 25));
                    world.AddComponent(treasure, new Primitive3DComponent(Primitive3DType.Cube, Color.Gold, new Vector3(1.4f, 0.8f, 1.4f)));

                    world.AddComponent(moundEntity, mound);
                }
            }

            // 7. (29) CANDYPOP TRANSMUTATION FLOWERS
            foreach (var flowerEntity in world.Query<CandypopFlowerComponent, Transform3DComponent>())
            {
                var flower = world.GetComponent<CandypopFlowerComponent>(flowerEntity);
                var fTrans = world.GetComponent<Transform3DComponent>(flowerEntity);

                if (flower.RemainingTransmutations <= 0) continue;

                foreach (var mEnt in world.Query<MinionComponent, Transform3DComponent>())
                {
                    var minion = world.GetComponent<MinionComponent>(mEnt);
                    var mTrans = world.GetComponent<Transform3DComponent>(mEnt);

                    if (minion.Type != flower.TargetType && Vector3.Distance(mTrans.Position, fTrans.Position) <= 1.8f)
                    {
                        // Transmute minion type!
                        minion.Type = flower.TargetType;
                        world.AddComponent(mEnt, minion);

                        // Update visual primitive color
                        if (world.TryGetComponent<Primitive3DComponent>(mEnt, out var prim))
                        {
                            prim.Color = MinionComponent.GetColor(flower.TargetType);
                            world.AddComponent(mEnt, prim);
                        }

                        flower.RemainingTransmutations--;
                        world.AddComponent(flowerEntity, flower);
                        break;
                    }
                }
            }
        }
    }
}
