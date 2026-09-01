using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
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

                // Clean attached pushers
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

                    // Move attached pushers along with boulder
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
                        // Release pushers back to idle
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
                            // Launch Yellow Minion onto Target Ledge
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

            // 3. BRIDGE CONSTRUCTION
            foreach (var bridgeEntity in world.Query<BridgeConstructionComponent, Transform3DComponent>())
            {
                var bridge = world.GetComponent<BridgeConstructionComponent>(bridgeEntity);

                if (bridge.IsComplete) continue;

                foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>())
                {
                    var minion = world.GetComponent<MinionComponent>(minionEntity);
                    var minionTrans = world.GetComponent<Transform3DComponent>(minionEntity);

                    if (minion.State == MinionState.BuildingBridge && minion.TargetEntityId == bridgeEntity.Id)
                    {
                        Vector3 delta = bridge.StartPos - minionTrans.Position;
                        delta.Y = 0f;
                        if (delta.Length() <= 1.5f)
                        {
                            bridge.DeliveredPlanks++;
                            minion.State = MinionState.Idle;
                            minion.TargetEntityId = -1;

                            world.AddComponent(minionEntity, minion);
                            world.AddComponent(bridgeEntity, bridge);
                            break;
                        }
                    }
                }
            }
        }
    }
}
