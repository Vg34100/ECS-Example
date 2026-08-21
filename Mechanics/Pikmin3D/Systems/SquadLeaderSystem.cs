using System;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    public class SquadLeaderSystem
    {
        private KeyboardState _prevKeyboard;
        private MouseState _prevMouse;

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            var mouse = Mouse.GetState();

            foreach (var entity in world.Query<SquadLeaderComponent, Transform3DComponent>())
            {
                var leader = world.GetComponent<SquadLeaderComponent>(entity);
                var transform = world.GetComponent<Transform3DComponent>(entity);

                if (leader.ThrowTimer > 0f)
                    leader.ThrowTimer -= deltaTime;

                // Cycle active Minion Type using Q and E
                if (keyboard.IsKeyDown(Keys.Q) && !_prevKeyboard.IsKeyDown(Keys.Q))
                {
                    leader.SelectedType = (MinionType)(((int)leader.SelectedType + 2) % 3);
                }
                if (keyboard.IsKeyDown(Keys.E) && !_prevKeyboard.IsKeyDown(Keys.E))
                {
                    leader.SelectedType = (MinionType)(((int)leader.SelectedType + 1) % 3);
                }

                // Adjust aim reticle distance with O / P
                if (keyboard.IsKeyDown(Keys.O)) leader.AimDistance = MathHelper.Clamp(leader.AimDistance - 4f * deltaTime, 2f, 15f);
                if (keyboard.IsKeyDown(Keys.P)) leader.AimDistance = MathHelper.Clamp(leader.AimDistance + 4f * deltaTime, 2f, 15f);

                // Aim target calculation
                Vector3 forwardDir = Vector3.Transform(Vector3.Forward, Matrix.CreateRotationY(transform.Rotation.Y));
                leader.AimTargetPosition = transform.Position + forwardDir * leader.AimDistance;
                leader.AimTargetPosition.Y = 0.25f;

                // Update aim reticle position
                foreach (var reticleEntity in world.Query<AimReticle3DComponent, Transform3DComponent>())
                {
                    var reticleTrans = world.GetComponent<Transform3DComponent>(reticleEntity);
                    reticleTrans.Position = leader.AimTargetPosition;
                    world.AddComponent(reticleEntity, reticleTrans);
                }

                // --- THROW MECHANIC ---
                bool throwPressed = (keyboard.IsKeyDown(Keys.J) && !_prevKeyboard.IsKeyDown(Keys.J)) ||
                                    (mouse.LeftButton == ButtonState.Pressed && _prevMouse.LeftButton == ButtonState.Released);

                if (throwPressed && leader.ThrowTimer <= 0f)
                {
                    // Query available squad minions
                    var squadMinions = world.Query<MinionComponent, Transform3DComponent>()
                        .Select(m => (Entity: m, Minion: world.GetComponent<MinionComponent>(m)))
                        .Where(m => m.Minion.State == MinionState.Following && m.Minion.LeaderEntityId == entity.Id)
                        .ToList();

                    if (squadMinions.Count > 0)
                    {
                        // Prioritize selected minion type
                        var match = squadMinions.FirstOrDefault(m => m.Minion.Type == leader.SelectedType);
                        var minionToThrow = match.Entity != null ? match : squadMinions.First();

                        var minionComp = minionToThrow.Minion;
                        var minionTrans = world.GetComponent<Transform3DComponent>(minionToThrow.Entity);

                        minionTrans.Position = transform.Position + new Vector3(0f, 0.8f, 0f);

                        // Ballistic velocity (Yellow minions get higher arc flight)
                        float flightTime = 0.65f;
                        Vector3 delta = leader.AimTargetPosition - minionTrans.Position;
                        Vector3 horizontalVelocity = new Vector3(delta.X, 0f, delta.Z) / flightTime;
                        float gravity = 18f;
                        float heightBoost = minionComp.Type == MinionType.Yellow ? 4.5f : 0f;
                        float verticalVelocity = (delta.Y / flightTime) + (0.5f * gravity * flightTime) + heightBoost;

                        minionComp.State = MinionState.Thrown;
                        minionComp.Velocity = horizontalVelocity + new Vector3(0f, verticalVelocity, 0f);
                        minionComp.TargetEntityId = -1;

                        world.AddComponent(minionToThrow.Entity, minionComp);
                        world.AddComponent(minionToThrow.Entity, minionTrans);

                        leader.ThrowTimer = leader.ThrowCooldown;
                    }
                }

                // --- WHISTLE MECHANIC ---
                bool whistleHeld = keyboard.IsKeyDown(Keys.K) || keyboard.IsKeyDown(Keys.LeftShift) || mouse.RightButton == ButtonState.Pressed;
                foreach (var whistleEntity in world.Query<SquadWhistleComponent>())
                {
                    var whistle = world.GetComponent<SquadWhistleComponent>(whistleEntity);
                    whistle.IsBlowing = whistleHeld;
                    whistle.TargetPosition = leader.AimTargetPosition;
                    world.AddComponent(whistleEntity, whistle);
                }

                // --- NEST INTERACTION (Withdraw Minion from Nest with F) ---
                if (keyboard.IsKeyDown(Keys.F) && !_prevKeyboard.IsKeyDown(Keys.F))
                {
                    foreach (var nestEntity in world.Query<MinionNestComponent, Transform3DComponent>())
                    {
                        var nestTrans = world.GetComponent<Transform3DComponent>(nestEntity);
                        var nestComp = world.GetComponent<MinionNestComponent>(nestEntity);

                        if (Vector3.Distance(transform.Position, nestTrans.Position) <= 4.5f && nestComp.StoredMinions > 0)
                        {
                            nestComp.StoredMinions--;
                            world.AddComponent(nestEntity, nestComp);

                            // Spawn minion directly into Squad
                            Random rnd = new Random();
                            MinionType randomType = (MinionType)rnd.Next(3);
                            Vector3 offset = new Vector3((float)rnd.NextDouble() * 2f - 1f, 0f, (float)rnd.NextDouble() * 2f - 1f);

                            var newMinion = world.CreateEntity();
                            world.AddComponent(newMinion, new Transform3DComponent(transform.Position + offset));
                            world.AddComponent(newMinion, new MinionComponent(entity.Id, offset, randomType));
                            world.AddComponent(newMinion, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(randomType), new Vector3(0.45f, 0.45f, 0.45f)));
                            break;
                        }
                    }
                }

                world.AddComponent(entity, leader);
            }

            _prevKeyboard = keyboard;
            _prevMouse = mouse;
        }
    }
}
