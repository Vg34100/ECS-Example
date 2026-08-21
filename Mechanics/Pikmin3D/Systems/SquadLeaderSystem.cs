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

            // Find active camera yaw for aim direction calculations
            float cameraYaw = 0f;
            foreach (var camEntity in world.Query<Camera3DComponent>())
            {
                var camera = world.GetComponent<Camera3DComponent>(camEntity);
                if (camera.IsActive)
                {
                    cameraYaw = camera.Yaw;
                    break;
                }
            }

            foreach (var entity in world.Query<SquadLeaderComponent, Transform3DComponent>())
            {
                var leader = world.GetComponent<SquadLeaderComponent>(entity);
                var transform = world.GetComponent<Transform3DComponent>(entity);

                if (leader.ThrowTimer > 0f)
                    leader.ThrowTimer -= deltaTime;

                // Adjust aim distance with Arrow Keys (Up/Down) or mouse wheel
                if (keyboard.IsKeyDown(Keys.O)) leader.AimDistance = MathHelper.Clamp(leader.AimDistance - 4f * deltaTime, 2f, 15f);
                if (keyboard.IsKeyDown(Keys.P)) leader.AimDistance = MathHelper.Clamp(leader.AimDistance + 4f * deltaTime, 2f, 15f);

                // Aim target is calculated in front of squad leader facing direction
                Vector3 forwardDir = Vector3.Transform(Vector3.Forward, Matrix.CreateRotationY(transform.Rotation.Y));
                leader.AimTargetPosition = transform.Position + forwardDir * leader.AimDistance;
                leader.AimTargetPosition.Y = 0.25f; // Project onto ground level

                // Update aim reticle position if it exists
                foreach (var reticleEntity in world.Query<AimReticle3DComponent, Transform3DComponent>())
                {
                    var reticleTrans = world.GetComponent<Transform3DComponent>(reticleEntity);
                    reticleTrans.Position = leader.AimTargetPosition;
                    world.AddComponent(reticleEntity, reticleTrans);
                }

                // --- THROW MECHANIC ---
                // Triggered by J key or Left Mouse Button click
                bool throwPressed = (keyboard.IsKeyDown(Keys.J) && !_prevKeyboard.IsKeyDown(Keys.J)) ||
                                    (mouse.LeftButton == ButtonState.Pressed && _prevMouse.LeftButton == ButtonState.Released);

                if (throwPressed && leader.ThrowTimer <= 0f)
                {
                    // Find a following minion
                    var squadMinions = world.Query<MinionComponent, Transform3DComponent>()
                        .Select(m => (Entity: m, Minion: world.GetComponent<MinionComponent>(m)))
                        .Where(m => m.Minion.State == MinionState.Following && m.Minion.LeaderEntityId == entity.Id)
                        .ToList();

                    if (squadMinions.Count > 0)
                    {
                        var minionToThrow = squadMinions.First();
                        var minionComp = minionToThrow.Minion;
                        var minionTrans = world.GetComponent<Transform3DComponent>(minionToThrow.Entity);

                        // Start throw from leader position
                        minionTrans.Position = transform.Position + new Vector3(0f, 0.8f, 0f);

                        // Calculate ballistic velocity to reach AimTargetPosition in ~0.65 seconds
                        float flightTime = 0.65f;
                        Vector3 delta = leader.AimTargetPosition - minionTrans.Position;
                        Vector3 horizontalVelocity = new Vector3(delta.X, 0f, delta.Z) / flightTime;
                        float gravity = 18f;
                        float verticalVelocity = (delta.Y / flightTime) + (0.5f * gravity * flightTime);

                        minionComp.State = MinionState.Thrown;
                        minionComp.Velocity = horizontalVelocity + new Vector3(0f, verticalVelocity, 0f);
                        minionComp.TargetEntityId = -1;

                        world.AddComponent(minionToThrow.Entity, minionComp);
                        world.AddComponent(minionToThrow.Entity, minionTrans);

                        leader.ThrowTimer = leader.ThrowCooldown;
                    }
                }

                // --- WHISTLE MECHANIC ---
                // Triggered by holding K key, E key, or Right Mouse Button
                bool whistleHeld = keyboard.IsKeyDown(Keys.K) || keyboard.IsKeyDown(Keys.E) || mouse.RightButton == ButtonState.Pressed;
                foreach (var whistleEntity in world.Query<SquadWhistleComponent>())
                {
                    var whistle = world.GetComponent<SquadWhistleComponent>(whistleEntity);
                    whistle.IsBlowing = whistleHeld;
                    whistle.TargetPosition = leader.AimTargetPosition;
                    world.AddComponent(whistleEntity, whistle);
                }

                world.AddComponent(entity, leader);
            }

            _prevKeyboard = keyboard;
            _prevMouse = mouse;
        }
    }
}
