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

                    // Query all minions within current ring radius
                    foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>())
                    {
                        var minion = world.GetComponent<MinionComponent>(minionEntity);
                        var transform = world.GetComponent<Transform3DComponent>(minionEntity);

                        // Check horizontal ground distance to whistle center
                        Vector3 delta = transform.Position - center;
                        delta.Y = 0f;
                        float dist = delta.Length();

                        if (dist <= whistle.CurrentRadius)
                        {
                            // If minion was carrying an item, detach from carryable item list
                            if (minion.State == MinionState.Carrying && minion.TargetEntityId != -1)
                            {
                                var carryEntity = world.GetEntities().FirstOrDefault(e => e.Id == minion.TargetEntityId);
                                if (carryEntity != null && world.TryGetComponent<CarryableComponent>(carryEntity, out var carryable))
                                {
                                    carryable.AttachedMinionIds.Remove(minionEntity.Id);
                                    world.AddComponent(carryEntity, carryable);
                                }
                            }

                            // Recall minion back to Following state
                            minion.State = MinionState.Following;
                            minion.TargetEntityId = -1;
                            minion.Velocity = Vector3.Zero;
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
