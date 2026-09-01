using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class MinionLevelingSystem
    {
        public void Update(World world, float deltaTime)
        {
            var depletedPools = new List<Entity>();

            foreach (var poolEntity in world.Query<NectarPoolComponent, Transform3DComponent>())
            {
                var pool = world.GetComponent<NectarPoolComponent>(poolEntity);
                var poolTrans = world.GetComponent<Transform3DComponent>(poolEntity);

                if (pool.IsEmpty)
                {
                    depletedPools.Add(poolEntity);
                    continue;
                }

                foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>())
                {
                    var minion = world.GetComponent<MinionComponent>(minionEntity);
                    var minionTrans = world.GetComponent<Transform3DComponent>(minionEntity);

                    if (minion.Growth < MinionGrowth.Flower)
                    {
                        float dist = Vector3.Distance(new Vector3(minionTrans.Position.X, 0f, minionTrans.Position.Z), new Vector3(poolTrans.Position.X, 0f, poolTrans.Position.Z));

                        if (dist <= pool.Radius)
                        {
                            // Level up minion!
                            minion.Growth = MinionGrowth.Flower;
                            minion.AttackDamage *= 1.2f;

                            pool.RemainingUses--;

                            world.AddComponent(minionEntity, minion);
                            world.AddComponent(poolEntity, pool);

                            if (pool.IsEmpty)
                                break;
                        }
                    }
                }
            }

            foreach (var pEnt in depletedPools)
            {
                world.RemoveEntity(pEnt);
            }
        }
    }
}
