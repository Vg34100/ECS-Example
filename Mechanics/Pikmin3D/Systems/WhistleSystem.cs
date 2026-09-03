using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class WhistleSystem
    {
        private readonly Audio3DSystem _audioSystem = new Audio3DSystem();

        public void Update(World world, float deltaTime)
        {
            _audioSystem.Update(world);

            var leaderEntity = world.Query<SquadLeaderComponent, Transform3DComponent>().FirstOrDefault();
            Vector3 playerPos = Vector3.Zero;
            Vector3 forwardDir = Vector3.Forward;

            if (leaderEntity != null)
            {
                var pTrans = world.GetComponent<Transform3DComponent>(leaderEntity);
                playerPos = pTrans.Position;
                forwardDir = Vector3.Transform(Vector3.Forward, Matrix.CreateRotationY(pTrans.Rotation.Y));
                forwardDir.Y = 0f;
                if (forwardDir.LengthSquared() > 0.001f) forwardDir.Normalize();
            }

            foreach (var entity in world.Query<SquadWhistleComponent>())
            {
                var whistle = world.GetComponent<SquadWhistleComponent>(entity);

                if (whistle.IsBlowing)
                {
                    if (whistle.HoldTimer == 0f)
                    {
                        _audioSystem.PlaySoundCue(playerPos, playerPos, SoundCueType.WhistleBlow);
                    }

                    whistle.HoldTimer += deltaTime;
                    float t = MathHelper.Clamp(whistle.HoldTimer / 1.0f, 0f, 1f);

                    whistle.CurrentPosition = Vector3.Lerp(playerPos, playerPos + forwardDir * 7.5f, t);
                    whistle.CurrentRadius = MathHelper.Lerp(1.2f, 7.5f, t);

                    Vector3 center = whistle.CurrentPosition;

                    foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>())
                    {
                        var minion = world.GetComponent<MinionComponent>(minionEntity);
                        var transform = world.GetComponent<Transform3DComponent>(minionEntity);

                        Vector3 delta = transform.Position - center;
                        delta.Y = 0f;
                        float dist = delta.Length();
                        float distToPlayer = Vector3.Distance(transform.Position, playerPos);

                        if (dist <= whistle.CurrentRadius || distToPlayer <= 2.5f)
                        {
                            // Trigger Notice Reaction ONCE upon initial whistle contact
                            if (minion.State != MinionState.NoticeReaction && minion.State != MinionState.Following)
                            {
                                if (minion.State == MinionState.Carrying && minion.TargetEntityId != -1)
                                {
                                    var carryEntity = world.GetEntities().FirstOrDefault(e => e.Id == minion.TargetEntityId);
                                    if (carryEntity != null && world.TryGetComponent<CarryableComponent>(carryEntity, out var carryable))
                                    {
                                        carryable.AttachedMinionIds?.Remove(minionEntity.Id);
                                        world.AddComponent(carryEntity, carryable);
                                    }
                                }

                                minion.State = MinionState.NoticeReaction;
                                minion.ReactionTimer = 0.15f;
                                minion.TargetEntityId = -1;
                                minion.PanicTimer = 0f;
                                minion.WhistleRescueTimer = 2.5f;
                                minion.Velocity = Vector3.Zero;
                            }

                            world.AddComponent(minionEntity, minion);
                        }
                    }
                }
                else
                {
                    whistle.HoldTimer = 0f;
                    whistle.CurrentRadius = 0f;
                    whistle.CurrentPosition = playerPos;
                }

                world.AddComponent(entity, whistle);
            }
        }
    }
}
