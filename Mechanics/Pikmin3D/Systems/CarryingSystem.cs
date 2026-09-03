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
            var absorbedCarryables = new List<(Entity ItemEntity, int MinionValue, bool IsTreasure, int CapacityReward, bool IsPlank, int TargetBridgeId, MinionType MajorityType)>();

            // Find Onion Pods & Main Ship Pod
            var onionPods = world.Query<IndividualOnionPodComponent, Transform3DComponent>()
                .Select(e => (Entity: e, Pod: world.GetComponent<IndividualOnionPodComponent>(e), Trans: world.GetComponent<Transform3DComponent>(e)))
                .ToList();

            var mainShipPod = onionPods.FirstOrDefault(o => o.Pod.IsMainShip);
            Vector3 mainShipPos = mainShipPod.Entity != null ? mainShipPod.Trans.Position + mainShipPod.Pod.LandingZoneOffset : new Vector3(-4f, 1.2f, -4f);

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

                // Determine majority Pikmin type carrying payload
                MinionType majorityType = MinionType.Red;
                bool isFlyingCarry = false;
                bool isSwimmingCarry = false;
                int count = carryable.AttachedMinionIds?.Count ?? 0;

                if (count > 0)
                {
                    int redC = 0, blueC = 0, yellowC = 0, wingedC = 0;
                    foreach (int mId in carryable.AttachedMinionIds)
                    {
                        var mEnt = world.GetEntities().FirstOrDefault(e => e.Id == mId);
                        if (mEnt != null && world.TryGetComponent<MinionComponent>(mEnt, out var mComp))
                        {
                            switch (mComp.Type)
                            {
                                case MinionType.Red: redC++; break;
                                case MinionType.Blue: blueC++; break;
                                case MinionType.Yellow: yellowC++; break;
                                case MinionType.Winged: wingedC++; break;
                            }
                        }
                    }

                    if (blueC >= count / 2) isSwimmingCarry = true;
                    if (wingedC >= count / 2 + 1) isFlyingCarry = true;

                    if (blueC >= redC && blueC >= yellowC && blueC >= wingedC) majorityType = MinionType.Blue;
                    else if (yellowC >= redC && yellowC >= blueC && yellowC >= wingedC) majorityType = MinionType.Yellow;
                    else if (wingedC >= redC && wingedC >= blueC && wingedC >= yellowC) majorityType = MinionType.Winged;
                }

                // Find surface elevation
                float surfaceY = 0.35f;
                foreach (var wallEnt in world.Query<Collider3DComponent, Transform3DComponent>())
                {
                    var collider = world.GetComponent<Collider3DComponent>(wallEnt);
                    var wallTrans = world.GetComponent<Transform3DComponent>(wallEnt);

                    if (MathF.Abs(itemTrans.Position.X - wallTrans.Position.X) <= collider.HalfExtents.X + 0.5f &&
                        MathF.Abs(itemTrans.Position.Z - wallTrans.Position.Z) <= collider.HalfExtents.Z + 0.5f)
                    {
                        float boxTopY = wallTrans.Position.Y + collider.HalfExtents.Y + (carryable.Size.Y * 0.5f);
                        if (boxTopY > surfaceY) surfaceY = boxTopY;
                    }
                }

                // Arrange attached minions around perimeter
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

                // Move payload to destination
                if (carryable.IsLifted)
                {
                    Vector3 destPos = mainShipPos;

                    // (28) Non-treasure payloads route to specific Onion Pod of majority Pikmin type!
                    if (!carryable.IsTreasure)
                    {
                        var targetPod = onionPods.FirstOrDefault(o => o.Pod.Type == majorityType);
                        if (targetPod.Entity != null)
                        {
                            destPos = targetPod.Trans.Position + targetPod.Pod.LandingZoneOffset;
                        }
                    }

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

                    // (18) SMART PATHFINDING: WATER AVOIDANCE & WALL WAITING
                    bool isPathBlockedByWall = false;
                    bool isPathBlockedByWater = false;

                    if (!isFlyingCarry)
                    {
                        Vector3 moveDir = Vector3.Normalize(delta);

                        // Check water hazard pools ahead
                        if (!isSwimmingCarry)
                        {
                            foreach (var hEnt in world.Query<HazardZoneComponent>())
                            {
                                var hazard = world.GetComponent<HazardZoneComponent>(hEnt);
                                if (hazard.Type == HazardType.Water && Vector3.Distance(itemTrans.Position + moveDir * 1.5f, hazard.Center) <= hazard.Radius)
                                {
                                    isPathBlockedByWater = true;
                                    break;
                                }
                            }
                        }

                        // Check solid wall blocking path ahead
                        foreach (var wallEnt in world.Query<Collider3DComponent, Transform3DComponent>())
                        {
                            var collider = world.GetComponent<Collider3DComponent>(wallEnt);
                            if (collider.IsStatic)
                            {
                                var wallTrans = world.GetComponent<Transform3DComponent>(wallEnt);
                                if (Vector3.Distance(itemTrans.Position + moveDir * 1.8f, wallTrans.Position) <= collider.HalfExtents.X + 1.0f)
                                {
                                    isPathBlockedByWall = true;
                                    break;
                                }
                            }
                        }
                    }

                    float distToDest = delta.Length();

                    if (distToDest <= 2.2f)
                    {
                        absorbedCarryables.Add((itemEntity, carryable.MinionValue, carryable.IsTreasure, carryable.CapacityReward, carryable.IsBridgePlank, carryable.TargetBridgeEntityId, majorityType));
                    }
                    else if (isPathBlockedByWall || isPathBlockedByWater)
                    {
                        // (18) Pikmin wait in front of obstacle, walking in small circles waiting for path!
                        carryable.IsWaitingForPath = true;
                        float waitCircle = (float)MathF.Sin(itemTrans.Position.X * 5f) * 0.05f;
                        itemTrans.Position += new Vector3(waitCircle, 0f, -waitCircle);
                    }
                    else
                    {
                        carryable.IsWaitingForPath = false;
                        Vector3 moveDir = Vector3.Normalize(delta);
                        float baseSpeed = carryable.CarrySpeed * (1f + 0.15f * (count - carryable.RequiredMinions));
                        itemTrans.Position += moveDir * baseSpeed * deltaTime;
                        if (isFlyingCarry) itemTrans.Position.Y = 1.4f;
                    }
                }
                else
                {
                    if (itemTrans.Position.Y > surfaceY)
                    {
                        itemTrans.Position.Y = MathF.Max(surfaceY, itemTrans.Position.Y - 9.8f * deltaTime);
                    }
                }

                world.AddComponent(itemEntity, carryable);
                world.AddComponent(itemEntity, itemTrans);
            }

            // Process payload absorptions
            foreach (var (itemEntity, yieldValue, isTreasure, rewardCap, isPlank, targetBridgeId, majType) in absorbedCarryables)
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

                        // (15) Delivery Banner Effect
                        SpawnBannerEffect(world, "BRIDGE PLANK DELIVERED!", $"Progress: [{bridgeComp.DeliveredPlanks}/{bridgeComp.RequiredPlanks}] Planks", Color.BurlyWood);
                    }
                }
                else
                {
                    // Route incubation to matching Onion Pod or Main Nest
                    var matchingPod = onionPods.FirstOrDefault(o => o.Pod.Type == majType);
                    if (matchingPod.Entity != null)
                    {
                        var podComp = matchingPod.Pod;
                        podComp.IncubatingMinions += yieldValue;
                        world.AddComponent(matchingPod.Entity, podComp);
                    }

                    if (isTreasure)
                    {
                        foreach (var nestEntity in world.Query<MinionNestComponent>())
                        {
                            var nestComp = world.GetComponent<MinionNestComponent>(nestEntity);
                            nestComp.MaxSquadCapacity += rewardCap;
                            world.AddComponent(nestEntity, nestComp);
                            break;
                        }

                        // (15) Delivery Banner Effect
                        SpawnBannerEffect(world, "TREASURE DELIVERED TO SHIP!", $"{carryable.Name} (+{rewardCap} SQUAD CAPACITY)", Color.Gold);
                    }
                    else
                    {
                        SpawnBannerEffect(world, "PELLET DELIVERED!", $"{yieldValue} {majType} SEEDS INCUBATED AT ONION", MinionComponent.GetColor(majType));
                    }
                }

                world.RemoveEntity(itemEntity);
            }
        }

        private static void SpawnBannerEffect(World world, string title, string subtitle, Color color)
        {
            var banner = world.CreateEntity();
            world.AddComponent(banner, new DeliveryBannerEffectComponent(title, subtitle, color, 3.8f));
        }
    }
}
