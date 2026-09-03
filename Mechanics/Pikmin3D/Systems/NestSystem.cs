using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class NestSystem
    {
        private readonly Random _random = new Random();

        public void Update(World world, float deltaTime)
        {
            var leaderEntity = world.Query<SquadLeaderComponent>().FirstOrDefault();
            int leaderId = leaderEntity?.Id ?? -1;

            // 1. MAIN NEST SHIP INCUBATION
            foreach (var entity in world.Query<MinionNestComponent, Transform3DComponent>())
            {
                var nest = world.GetComponent<MinionNestComponent>(entity);
                var transform = world.GetComponent<Transform3DComponent>(entity);

                if (nest.IncubatingMinions > 0)
                {
                    nest.SpawnTimer -= deltaTime;
                    if (nest.SpawnTimer <= 0f)
                    {
                        nest.SpawnTimer = nest.SpawnCooldown;
                        nest.IncubatingMinions--;

                        float angle = (float)_random.NextDouble() * MathHelper.TwoPi;
                        float dist = 1.8f + (float)_random.NextDouble() * 1.5f;
                        Vector3 spawnPos = transform.Position + nest.LandingZoneOffset + new Vector3(MathF.Cos(angle) * dist, 0f, MathF.Sin(angle) * dist);
                        spawnPos.Y = 0.35f;

                        var minion = world.CreateEntity();
                        Vector3 offset = new Vector3((float)_random.NextDouble() * 2f - 1f, 0f, (float)_random.NextDouble() * 2f - 1f);
                        var minionComp = new MinionComponent(leaderId, offset, MinionType.Red)
                        {
                            State = MinionState.Idle
                        };

                        world.AddComponent(minion, minionComp);
                        world.AddComponent(minion, new Transform3DComponent(spawnPos));
                        world.AddComponent(minion, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(MinionType.Red), new Vector3(0.45f, 0.45f, 0.45f)));
                    }
                }

                world.AddComponent(entity, nest);
            }

            // 2. INDIVIDUAL ONION POD INCUBATION (RED, BLUE, YELLOW, WINGED)
            foreach (var podEntity in world.Query<IndividualOnionPodComponent, Transform3DComponent>())
            {
                var pod = world.GetComponent<IndividualOnionPodComponent>(podEntity);
                var transform = world.GetComponent<Transform3DComponent>(podEntity);

                if (pod.IncubatingMinions > 0)
                {
                    pod.SpawnTimer -= deltaTime;
                    if (pod.SpawnTimer <= 0f)
                    {
                        pod.SpawnTimer = pod.SpawnCooldown;
                        pod.IncubatingMinions--;

                        float angle = (float)_random.NextDouble() * MathHelper.TwoPi;
                        float dist = 2.0f + (float)_random.NextDouble() * 1.5f;
                        Vector3 spawnPos = transform.Position + pod.LandingZoneOffset + new Vector3(MathF.Cos(angle) * dist, 0f, MathF.Sin(angle) * dist);
                        float heightY = pod.Type == MinionType.Winged ? 1.55f : 0.35f;
                        spawnPos.Y = heightY;

                        var minion = world.CreateEntity();
                        Vector3 offset = new Vector3((float)_random.NextDouble() * 2f - 1f, 0f, (float)_random.NextDouble() * 2f - 1f);
                        var minionComp = new MinionComponent(leaderId, offset, pod.Type)
                        {
                            State = MinionState.Idle
                        };

                        world.AddComponent(minion, minionComp);
                        world.AddComponent(minion, new Transform3DComponent(spawnPos));
                        world.AddComponent(minion, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(pod.Type), new Vector3(0.45f, 0.45f, 0.45f)));
                    }
                }

                world.AddComponent(podEntity, pod);
            }
        }
    }
}
