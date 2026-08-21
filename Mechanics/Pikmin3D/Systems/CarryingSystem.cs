using System;
using System.Collections.Generic;
using System.Linq;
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
            var absorbedCarryables = new List<(Entity ItemEntity, int MinionValue)>();

            // Find Nest location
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

                // Clean up attached minion list (remove dead / unattached minions)
                carryable.AttachedMinionIds.RemoveAll(id =>
                {
                    var mEntity = world.GetEntities().FirstOrDefault(e => e.Id == id);
                    if (mEntity == null) return true;
                    if (!world.TryGetComponent<MinionComponent>(mEntity, out var mComp)) return true;
                    return mComp.State != MinionState.Carrying || mComp.TargetEntityId != itemEntity.Id;
                });

                // Attach nearby minions that are targeting this item
                foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>())
                {
                    var minion = world.GetComponent<MinionComponent>(minionEntity);
                    if (minion.State == MinionState.Carrying && minion.TargetEntityId == itemEntity.Id)
                    {
                        if (!carryable.AttachedMinionIds.Contains(minionEntity.Id) && carryable.AttachedMinionIds.Count < carryable.MaxMinions)
                        {
                            carryable.AttachedMinionIds.Add(minionEntity.Id);
                        }
                    }
                }

                // Arrange attached minions around payload perimeter
                int count = carryable.AttachedMinionIds.Count;
                float radius = MathF.Max(carryable.Size.X, carryable.Size.Z) * 0.65f;

                for (int i = 0; i < count; i++)
                {
                    int minionId = carryable.AttachedMinionIds[i];
                    var mEntity = world.GetEntities().FirstOrDefault(e => e.Id == minionId);
                    if (mEntity != null && world.TryGetComponent<Transform3DComponent>(mEntity, out var mTrans))
                    {
                        float angle = (i / (float)MathF.Max(1, count)) * MathHelper.TwoPi;
                        Vector3 offset = new Vector3(MathF.Cos(angle) * radius, 0f, MathF.Sin(angle) * radius);
                        mTrans.Position = itemTrans.Position + offset;
                        mTrans.Position.Y = 0.35f;
                        world.AddComponent(mEntity, mTrans);
                    }
                }

                // If payload is lifted (enough minions attached), move toward Nest
                if (carryable.IsLifted && hasNest)
                {
                    Vector3 delta = nestPos - itemTrans.Position;
                    delta.Y = 0f;
                    float distToNest = delta.Length();

                    if (distToNest <= 1.8f)
                    {
                        // Payload arrived at Nest -> mark for absorption
                        absorbedCarryables.Add((itemEntity, carryable.MinionValue));
                    }
                    else
                    {
                        Vector3 moveDir = Vector3.Normalize(delta);
                        float moveSpeed = carryable.CarrySpeed * (1f + 0.15f * (count - carryable.RequiredMinions));
                        itemTrans.Position += moveDir * moveSpeed * deltaTime;
                        itemTrans.Position.Y = 0.4f;
                    }
                }

                world.AddComponent(itemEntity, carryable);
                world.AddComponent(itemEntity, itemTrans);
            }

            // Process payload absorptions
            foreach (var (itemEntity, yieldValue) in absorbedCarryables)
            {
                var carryable = world.GetComponent<CarryableComponent>(itemEntity);

                // Release attached minions back to Idle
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

                // Add incubating seeds to Nest
                if (nestEntity != null)
                {
                    var nestComp = world.GetComponent<MinionNestComponent>(nestEntity);
                    nestComp.IncubatingMinions += yieldValue;
                    world.AddComponent(nestEntity, nestComp);
                }

                world.RemoveEntity(itemEntity);
            }
        }
    }
}
