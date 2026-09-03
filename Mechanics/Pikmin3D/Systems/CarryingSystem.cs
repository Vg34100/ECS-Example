using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class CarryingSystem
    {
        public void Update(World world, float deltaTime)
        {
            var absorbedCarryables = new List<(Entity ItemEntity, int MinionValue, bool IsTreasure, int CapacityReward, bool IsPlank, int TargetBridgeId)>();

            var nestEntity = world.Query<MinionNestComponent, Transform3DComponent>().FirstOrDefault();
            Vector3 nestPos = Vector3.Zero;
            bool hasNest = false;

            if (nestEntity != null)
            {
                var nestTrans = world.GetComponent<Transform3DComponent>(nestEntity);
                var nestComp = world.GetComponent<MinionNestComponent>(nestEntity);
                nestPos = nestTrans.Position + nestComp.LandingZoneOffset;
                hasNest = true;
            }

            foreach (var itemEntity in world.Query<CarryableComponent, Transform3DComponent>())
            {
                var carryable = world.GetComponent<CarryableComponent>(itemEntity);
                var itemTrans = world.GetComponent<Transform3DComponent>(itemEntity);

                // Clean attached minion list
                carryable.AttachedMinionIds?.RemoveAll(id =>
                {
                    var mEntity = world.GetEntities().FirstOrDefault(e => e.Id == id);
                    if (mEntity == null) return true;
                    if (!world.TryGetComponent<MinionComponent>(mEntity, out var mComp)) return true;
                    return mComp.State != MinionState.Carrying || mComp.TargetEntityId != itemEntity.Id;
                });

                // Attach nearby targeting minions
                foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>())
                {
                    var minion = world.GetComponent<MinionComponent>(minionEntity);
                    if (minion.State == MinionState.Carrying && minion.TargetEntityId == itemEntity.Id)
                    {
                        if (carryable.AttachedMinionIds != null && !carryable.AttachedMinionIds.Contains(minionEntity.Id) && carryable.AttachedMinionIds.Count < carryable.MaxMinions)
                        {
                            carryable.AttachedMinionIds.Add(minionEntity.Id);
                        }
                    }
                }

                // Check if carried primarily by Winged flyers
                bool isFlyingCarry = false;
                int wingedCount = 0;
                int count = carryable.AttachedMinionIds?.Count ?? 0;

                if (count > 0)
                {
                    foreach (int mId in carryable.AttachedMinionIds)
                    {
                        var mEnt = world.GetEntities().FirstOrDefault(e => e.Id == mId);
                        if (mEnt != null && world.TryGetComponent<MinionComponent>(mEnt, out var mComp) && mComp.Type == MinionType.Winged)
                        {
                            wingedCount++;
                        }
                    }
                    isFlyingCarry = wingedCount >= (count / 2 + 1);
                }

                // Find actual ground/surface elevation directly beneath the item
                float surfaceY = 0.35f;
                foreach (var wallEnt in world.Query<Collider3DComponent, Transform3DComponent>())
                {
                    var collider = world.GetComponent<Collider3DComponent>(wallEnt);
                    var wallTrans = world.GetComponent<Transform3DComponent>(wallEnt);

                    // Check horizontal overlap with static box/cliff
                    if (MathF.Abs(itemTrans.Position.X - wallTrans.Position.X) <= collider.HalfExtents.X + 0.5f &&
                        MathF.Abs(itemTrans.Position.Z - wallTrans.Position.Z) <= collider.HalfExtents.Z + 0.5f)
                    {
                        float boxTopY = wallTrans.Position.Y + collider.HalfExtents.Y + (carryable.Size.Y * 0.5f);
                        if (boxTopY > surfaceY)
                        {
                            surfaceY = boxTopY;
                        }
                    }
                }

                // Arrange attached minions around payload perimeter
                float radius = MathF.Max(carryable.Size.X, carryable.Size.Z) * 0.65f;
                float heightY = isFlyingCarry ? itemTrans.Position.Y : surfaceY;

                for (int i = 0; i < count; i++)
                {
                    int minionId = carryable.AttachedMinionIds[i];
                    var mEntity = world.GetEntities().FirstOrDefault(e => e.Id == minionId);
                    if (mEntity != null && world.TryGetComponent<Transform3DComponent>(mEntity, out var mTrans))
                    {
                        float angle = (i / (float)MathF.Max(1, count)) * MathHelper.TwoPi;
                        Vector3 offset = new Vector3(MathF.Cos(angle) * radius, 0f, MathF.Sin(angle) * radius);
                        mTrans.Position = itemTrans.Position + offset;
                        mTrans.Position.Y = heightY;
                        world.AddComponent(mEntity, mTrans);
                    }
                }

                // Move payload to destination (Bridge vs Nest)
                if (carryable.IsLifted)
                {
                    Vector3 destPos = nestPos;

                    if (carryable.IsBridgePlank && carryable.TargetBridgeEntityId != -1)
                    {
                        var bridgeEnt = world.GetEntities().FirstOrDefault(e => e.Id == carryable.TargetBridgeEntityId);
                        if (bridgeEnt != null && world.TryGetComponent<Transform3DComponent>(bridgeEnt, out var bTrans))
                        {
                            destPos = bTrans.Position;
                        }
                    }

                    Vector3 delta = destPos - itemTrans.Position;
                    if (!isFlyingCarry) delta.Y = 0f;

                    float distToDest = delta.Length();

                    if (distToDest <= 2.2f)
                    {
                        absorbedCarryables.Add((itemEntity, carryable.MinionValue, carryable.IsTreasure, carryable.CapacityReward, carryable.IsBridgePlank, carryable.TargetBridgeEntityId));
                    }
                    else
                    {
                        Vector3 moveDir = Vector3.Normalize(delta);
                        float baseSpeed = carryable.CarrySpeed * (1f + 0.15f * (count - carryable.RequiredMinions));
                        itemTrans.Position += moveDir * baseSpeed * deltaTime;
                        if (isFlyingCarry) itemTrans.Position.Y = 1.4f;
                    }
                }
                else
                {
                    // Drop floating airborne payload back down to nearest surface Y (not 0.35f floor!)
                    if (itemTrans.Position.Y > surfaceY)
                    {
                        itemTrans.Position.Y = MathF.Max(surfaceY, itemTrans.Position.Y - 9.8f * deltaTime);
                    }
                }

                world.AddComponent(itemEntity, carryable);
                world.AddComponent(itemEntity, itemTrans);
            }

            // Process payload absorptions
            foreach (var (itemEntity, yieldValue, isTreasure, rewardCap, isPlank, targetBridgeId) in absorbedCarryables)
            {
                var carryable = world.GetComponent<CarryableComponent>(itemEntity);

                if (carryable.AttachedMinionIds != null)
                {
                    foreach (int minionId in carryable.AttachedMinionIds)
                    {
                        var mEntity = world.GetEntities().FirstOrDefault(e => e.Id == minionId);
                        if (mEntity != null && world.TryGetComponent<MinionComponent>(mEntity, out var mComp))
                        {
                            mComp.State = MinionState.Idle;
                            mComp.TargetEntityId = -1;
                            world.AddComponent(mEntity, mComp);
                        }
                    }
                }

                if (isPlank && targetBridgeId != -1)
                {
                    var bridgeEnt = world.GetEntities().FirstOrDefault(e => e.Id == targetBridgeId);
                    if (bridgeEnt != null && world.TryGetComponent<BridgeConstructionComponent>(bridgeEnt, out var bridgeComp))
                    {
                        bridgeComp.DeliveredPlanks++;
                        world.AddComponent(bridgeEnt, bridgeComp);
                    }
                }
                else if (nestEntity != null)
                {
                    var nestComp = world.GetComponent<MinionNestComponent>(nestEntity);
                    nestComp.IncubatingMinions += yieldValue;
                    if (isTreasure)
                    {
                        nestComp.MaxSquadCapacity += rewardCap;
                    }
                    world.AddComponent(nestEntity, nestComp);
                }

                world.RemoveEntity(itemEntity);
            }
        }
    }
}
