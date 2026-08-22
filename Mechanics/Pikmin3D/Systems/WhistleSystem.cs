using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class WhistleSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<SquadWhistleComponent>())
            {
                var whistle = world.GetComponent<SquadWhistleComponent>(entity);

                if (whistle.IsBlowing)
                {
                    whistle.CurrentRadius = MathHelper.Clamp(
                        whistle.CurrentRadius + whistle.ExpansionSpeed * deltaTime,
                        0.5f, whistle.MaxRadius);

                    Vector3 center = whistle.TargetPosition;

                    foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>())
                    {
                        var minion = world.GetComponent<MinionComponent>(minionEntity);
                        var transform = world.GetComponent<Transform3DComponent>(minionEntity);

                        Vector3 delta = transform.Position - center;
                        delta.Y = 0f;
                        float dist = delta.Length();

                        if (dist <= whistle.CurrentRadius)
                        {
                            // Detach from carrying items if carrying
                            if (minion.State == MinionState.Carrying && minion.TargetEntityId != -1)
                            {
                                var carryEntity = world.GetEntities().FirstOrDefault(e => e.Id == minion.TargetEntityId);
                                if (carryEntity != null && world.TryGetComponent<CarryableComponent>(carryEntity, out var carryable))
                                {
                                    carryable.AttachedMinionIds?.Remove(minionEntity.Id);
                                    world.AddComponent(carryEntity, carryable);
                                }
                            }

                            // Recall to Following & Cure Panic / Burning / Drowning!
                            minion.State = MinionState.Following;
                            minion.TargetEntityId = -1;
                            minion.Velocity = Vector3.Zero;
                            minion.PanicTimer = 0f;

                            world.AddComponent(minionEntity, minion);
                        }
                    }
                }
                else
                {
                    whistle.CurrentRadius = 0.5f;
                }

                world.AddComponent(entity, whistle);
            }
        }
    }
}
