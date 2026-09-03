using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement3D.Components;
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
        private GamePadState _prevGamePad;

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            var mouse = Mouse.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);

            // Camera Yaw for 3D direction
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

                // Cycle Minion Type (Q/E or LB/RB or DPad Left/Right)
                bool prevType = (keyboard.IsKeyDown(Keys.Q) && !_prevKeyboard.IsKeyDown(Keys.Q)) ||
                               (gamePad.Buttons.LeftShoulder == ButtonState.Pressed && _prevGamePad.Buttons.LeftShoulder == ButtonState.Released) ||
                               (gamePad.DPad.Left == ButtonState.Pressed && _prevGamePad.DPad.Left == ButtonState.Released);

                bool nextType = (keyboard.IsKeyDown(Keys.E) && !_prevKeyboard.IsKeyDown(Keys.E)) ||
                               (gamePad.Buttons.RightShoulder == ButtonState.Pressed && _prevGamePad.Buttons.RightShoulder == ButtonState.Released) ||
                               (gamePad.DPad.Right == ButtonState.Pressed && _prevGamePad.DPad.Right == ButtonState.Released);

                if (prevType) leader.SelectedType = (MinionType)(((int)leader.SelectedType + 3) % 4);
                if (nextType) leader.SelectedType = (MinionType)(((int)leader.SelectedType + 1) % 4);

                // --- TOGGLE LOCK-ON TARGETING (Middle Click / L Key / LT) ---
                bool lockOnPressed = (mouse.MiddleButton == ButtonState.Pressed && _prevMouse.MiddleButton == ButtonState.Released) ||
                                     (keyboard.IsKeyDown(Keys.L) && !_prevKeyboard.IsKeyDown(Keys.L)) ||
                                     (gamePad.Triggers.Left > 0.5f && _prevGamePad.Triggers.Left <= 0.5f);

                if (lockOnPressed)
                {
                    if (leader.LockedTargetEntityId != -1)
                    {
                        // Toggle Lock-On OFF
                        leader.LockedTargetEntityId = -1;
                    }
                    else
                    {
                        // Find nearest interactable entity within max 14m range
                        var candidates = new List<(Entity Ent, Vector3 Pos)>();

                        foreach (var cEnt in world.Query<HostileCreatureComponent, Transform3DComponent>())
                        {
                            var cComp = world.GetComponent<HostileCreatureComponent>(cEnt);
                            if (!cComp.IsDead) candidates.Add((cEnt, world.GetComponent<Transform3DComponent>(cEnt).Position));
                        }
                        foreach (var cEnt in world.Query<CarryableComponent, Transform3DComponent>())
                        {
                            candidates.Add((cEnt, world.GetComponent<Transform3DComponent>(cEnt).Position));
                        }
                        foreach (var bEnt in world.Query<PushableBoulderComponent, Transform3DComponent>())
                        {
                            candidates.Add((bEnt, world.GetComponent<Transform3DComponent>(bEnt).Position));
                        }
                        foreach (var pEnt in world.Query<MushroomBouncePadComponent, Transform3DComponent>())
                        {
                            candidates.Add((pEnt, world.GetComponent<Transform3DComponent>(pEnt).Position));
                        }

                        var match = candidates.OrderBy(c => Vector3.Distance(transform.Position, c.Pos)).FirstOrDefault();
                        if (match.Ent != null && Vector3.Distance(transform.Position, match.Pos) <= 14f)
                        {
                            leader.LockedTargetEntityId = match.Ent.Id;
                        }
                    }
                }

                // Check Lock-On Target Max Distance Limit (14.0m max)
                if (leader.LockedTargetEntityId != -1)
                {
                    var lockedEnt = world.GetEntities().FirstOrDefault(e => e.Id == leader.LockedTargetEntityId);
                    if (lockedEnt != null && world.TryGetComponent<Transform3DComponent>(lockedEnt, out var lockedTrans))
                    {
                        float targetDist = Vector3.Distance(transform.Position, lockedTrans.Position);

                        if (targetDist <= 14.0f)
                        {
                            // Clamp aim to selected minion's max throw distance
                            float maxThrowDist = leader.SelectedType == MinionType.Yellow ? 14.0f : 9.5f;
                            Vector3 dir = lockedTrans.Position - transform.Position;
                            if (dir.Length() > maxThrowDist)
                            {
                                leader.AimTargetPosition = transform.Position + Vector3.Normalize(dir) * maxThrowDist;
                            }
                            else
                            {
                                leader.AimTargetPosition = lockedTrans.Position;
                            }
                        }
                        else
                        {
                            // Automatically disengage Lock-On if player walked out of max range!
                            leader.LockedTargetEntityId = -1;
                        }
                    }
                    else
                    {
                        leader.LockedTargetEntityId = -1;
                    }
                }

                if (leader.LockedTargetEntityId == -1)
                {
                    float maxThrowDist = leader.SelectedType == MinionType.Yellow ? 14.0f : 9.5f;
                    Vector2 rightStick = gamePad.ThumbSticks.Right;

                    if (rightStick.LengthSquared() > 0.04f)
                    {
                        Vector3 stickAim = new Vector3(rightStick.X, 0f, -rightStick.Y);
                        stickAim = Vector3.Transform(stickAim, Matrix.CreateRotationY(cameraYaw));
                        leader.AimTargetPosition = transform.Position + stickAim * maxThrowDist;
                    }
                    else
                    {
                        Vector3 forwardDir = Vector3.Transform(Vector3.Forward, Matrix.CreateRotationY(transform.Rotation.Y));
                        leader.AimTargetPosition = transform.Position + forwardDir * MathF.Min(leader.AimDistance, maxThrowDist);
                    }
                }
                leader.AimTargetPosition.Y = 0.25f;

                // Update Reticle Entity Position
                foreach (var reticleEntity in world.Query<AimReticle3DComponent, Transform3DComponent>())
                {
                    var reticleTrans = world.GetComponent<Transform3DComponent>(reticleEntity);
                    reticleTrans.Position = leader.AimTargetPosition;
                    world.AddComponent(reticleEntity, reticleTrans);
                }

                // Check Nest Menu State
                bool isNestMenuOpen = false;
                Entity activeNestEntity = null;
                foreach (var nestEntity in world.Query<MinionNestComponent>())
                {
                    var nest = world.GetComponent<MinionNestComponent>(nestEntity);
                    if (nest.MenuOpen)
                    {
                        isNestMenuOpen = true;
                        activeNestEntity = nestEntity;
                        break;
                    }
                }

                if (isNestMenuOpen && activeNestEntity != null)
                {
                    var nestComp = world.GetComponent<MinionNestComponent>(activeNestEntity);

                    // Deposit All Squad Minions: 1 Key / Button Y / DPad Up
                    bool depositPressed = (keyboard.IsKeyDown(Keys.D1) && !_prevKeyboard.IsKeyDown(Keys.D1)) ||
                                          (gamePad.Buttons.Y == ButtonState.Pressed && _prevGamePad.Buttons.Y == ButtonState.Released) ||
                                          (gamePad.DPad.Up == ButtonState.Pressed && _prevGamePad.DPad.Up == ButtonState.Released);

                    if (depositPressed)
                    {
                        var squadMinions = world.Query<MinionComponent>().Where(m => world.GetComponent<MinionComponent>(m).State == MinionState.Following).ToList();
                        foreach (var mEnt in squadMinions)
                        {
                            var mComp = world.GetComponent<MinionComponent>(mEnt);
                            switch (mComp.Type)
                            {
                                case MinionType.Red: nestComp.RedStored++; break;
                                case MinionType.Blue: nestComp.BlueStored++; break;
                                case MinionType.Yellow: nestComp.YellowStored++; break;
                                case MinionType.Winged: nestComp.WingedStored++; break;
                            }
                            world.RemoveEntity(mEnt);
                        }
                        world.AddComponent(activeNestEntity, nestComp);
                    }

                    // Withdraw Selected Minion Type: 2 Key / Button A / DPad Down
                    bool withdrawPressed = (keyboard.IsKeyDown(Keys.D2) && !_prevKeyboard.IsKeyDown(Keys.D2)) ||
                                           (gamePad.Buttons.A == ButtonState.Pressed && _prevGamePad.Buttons.A == ButtonState.Released) ||
                                           (gamePad.DPad.Down == ButtonState.Pressed && _prevGamePad.DPad.Down == ButtonState.Released);

                    if (withdrawPressed)
                    {
                        bool canWithdraw = leader.SelectedType switch
                        {
                            MinionType.Red => nestComp.RedStored > 0,
                            MinionType.Blue => nestComp.BlueStored > 0,
                            MinionType.Yellow => nestComp.YellowStored > 0,
                            MinionType.Winged => nestComp.WingedStored > 0,
                            _ => false
                        };

                        if (canWithdraw)
                        {
                            switch (leader.SelectedType)
                            {
                                case MinionType.Red: nestComp.RedStored--; break;
                                case MinionType.Blue: nestComp.BlueStored--; break;
                                case MinionType.Yellow: nestComp.YellowStored--; break;
                                case MinionType.Winged: nestComp.WingedStored--; break;
                            }
                            world.AddComponent(activeNestEntity, nestComp);

                            Random rnd = new Random();
                            Vector3 offset = new Vector3((float)rnd.NextDouble() * 2f - 1f, 0f, (float)rnd.NextDouble() * 2f - 1f);

                            var newMinion = world.CreateEntity();
                            float heightY = leader.SelectedType == MinionType.Winged ? 1.55f : 0.35f;
                            world.AddComponent(newMinion, new Transform3DComponent(transform.Position + offset + new Vector3(0f, heightY, 0f)));
                            world.AddComponent(newMinion, new MinionComponent(entity.Id, offset, leader.SelectedType));
                            world.AddComponent(newMinion, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(leader.SelectedType), new Vector3(0.45f, 0.45f, 0.45f)));
                        }
                    }

                    // Close Storage Menu: F / X / B / Esc
                    bool closePressed = (keyboard.IsKeyDown(Keys.F) && !_prevKeyboard.IsKeyDown(Keys.F)) ||
                                        (keyboard.IsKeyDown(Keys.Escape) && !_prevKeyboard.IsKeyDown(Keys.Escape)) ||
                                        (gamePad.Buttons.X == ButtonState.Pressed && _prevGamePad.Buttons.X == ButtonState.Released) ||
                                        (gamePad.Buttons.B == ButtonState.Pressed && _prevGamePad.Buttons.B == ButtonState.Released);

                    if (closePressed)
                    {
                        nestComp.MenuOpen = false;
                        world.AddComponent(activeNestEntity, nestComp);
                    }
                }
                else
                {
                    // Field Controls

                    // --- DISBAND SQUAD COMMAND (Tab / DPad Down) - Smooth Walking Transition ---
                    bool disbandPressed = (keyboard.IsKeyDown(Keys.Tab) && !_prevKeyboard.IsKeyDown(Keys.Tab)) ||
                                          (gamePad.DPad.Down == ButtonState.Pressed && _prevGamePad.DPad.Down == ButtonState.Released);

                    if (disbandPressed)
                    {
                        var squadMinions = world.Query<MinionComponent, Transform3DComponent>()
                            .Select(m => (Entity: m, Comp: world.GetComponent<MinionComponent>(m), Trans: world.GetComponent<Transform3DComponent>(m)))
                            .Where(m => m.Comp.State == MinionState.Following)
                            .ToList();

                        for (int i = 0; i < squadMinions.Count; i++)
                        {
                            var item = squadMinions[i];
                            var mComp = item.Comp;

                            // Assign smooth target cluster walking destination
                            float clusterAngle = ((int)mComp.Type / 4f) * MathHelper.TwoPi;
                            Vector3 clusterCenter = transform.Position + new Vector3(MathF.Cos(clusterAngle) * 4.0f, 0f, MathF.Sin(clusterAngle) * 4.0f);

                            Random rnd = new Random(i * 17);
                            Vector3 offset = new Vector3((float)rnd.NextDouble() * 1.6f - 0.8f, 0f, (float)rnd.NextDouble() * 1.6f - 0.8f);
                            mComp.DisbandTargetPos = clusterCenter + offset;

                            mComp.State = MinionState.Idle;
                            mComp.TargetEntityId = -1;

                            world.AddComponent(item.Entity, mComp);
                        }
                    }

                    // --- THROW MECHANIC ---
                    bool throwPressed = (keyboard.IsKeyDown(Keys.J) && !_prevKeyboard.IsKeyDown(Keys.J)) ||
                                        (mouse.LeftButton == ButtonState.Pressed && _prevMouse.LeftButton == ButtonState.Released) ||
                                        (gamePad.Triggers.Right > 0.3f && _prevGamePad.Triggers.Right <= 0.3f) ||
                                        (gamePad.Buttons.A == ButtonState.Pressed && _prevGamePad.Buttons.A == ButtonState.Released);

                    if (throwPressed && leader.ThrowTimer <= 0f)
                    {
                        var squadMinions = world.Query<MinionComponent, Transform3DComponent>()
                            .Select(m => (Entity: m, Minion: world.GetComponent<MinionComponent>(m)))
                            .Where(m => m.Minion.State == MinionState.Following && m.Minion.LeaderEntityId == entity.Id)
                            .ToList();

                        if (squadMinions.Count > 0)
                        {
                            var match = squadMinions.FirstOrDefault(m => m.Minion.Type == leader.SelectedType);
                            var minionToThrow = match.Entity != null ? match : squadMinions.First();

                            var minionComp = minionToThrow.Minion;
                            var minionTrans = world.GetComponent<Transform3DComponent>(minionToThrow.Entity);

                            minionTrans.Position = transform.Position + new Vector3(0f, 0.8f, 0f);

                            float flightTime = 0.65f;
                            Vector3 delta = leader.AimTargetPosition - minionTrans.Position;
                            Vector3 horizontalVelocity = new Vector3(delta.X, 0f, delta.Z) / flightTime;
                            float gravity = 18f;
                            float heightBoost = minionComp.Type == MinionType.Yellow ? 5.5f : (minionComp.Type == MinionType.Winged ? 3.0f : 0f);
                            float verticalVelocity = (delta.Y / flightTime) + (0.5f * gravity * flightTime) + heightBoost;

                            minionComp.State = MinionState.Thrown;
                            minionComp.Velocity = horizontalVelocity + new Vector3(0f, verticalVelocity, 0f);
                            minionComp.TargetEntityId = leader.LockedTargetEntityId;

                            world.AddComponent(minionToThrow.Entity, minionComp);
                            world.AddComponent(minionToThrow.Entity, minionTrans);

                            leader.ThrowTimer = leader.ThrowCooldown;
                        }
                    }

                    // --- WHISTLE MECHANIC ---
                    bool whistleHeld = keyboard.IsKeyDown(Keys.K) || keyboard.IsKeyDown(Keys.LeftShift) ||
                                       mouse.RightButton == ButtonState.Pressed ||
                                       gamePad.Buttons.B == ButtonState.Pressed;

                    foreach (var whistleEntity in world.Query<SquadWhistleComponent>())
                    {
                        var whistle = world.GetComponent<SquadWhistleComponent>(whistleEntity);
                        whistle.IsBlowing = whistleHeld;
                        whistle.TargetPosition = leader.AimTargetPosition;
                        world.AddComponent(whistleEntity, whistle);
                    }

                    // --- SWARM CHARGE COMMAND ---
                    leader.IsSwarming = keyboard.IsKeyDown(Keys.C) || gamePad.Buttons.RightStick == ButtonState.Pressed;

                    if (leader.IsSwarming)
                    {
                        Vector3 chargeDir = Vector3.Normalize(leader.AimTargetPosition - transform.Position);
                        chargeDir.Y = 0f;

                        foreach (var minionEntity in world.Query<MinionComponent, Transform3DComponent>())
                        {
                            var minion = world.GetComponent<MinionComponent>(minionEntity);
                            if (minion.State == MinionState.Following)
                            {
                                var minionTrans = world.GetComponent<Transform3DComponent>(minionEntity);
                                minionTrans.Position += chargeDir * 8.5f * deltaTime;

                                float swarmAggroRadius = 2.5f;

                                foreach (var bEnt in world.Query<PushableBoulderComponent, Transform3DComponent>())
                                {
                                    var bTrans = world.GetComponent<Transform3DComponent>(bEnt);
                                    if (Vector3.Distance(minionTrans.Position, bTrans.Position) <= swarmAggroRadius)
                                    {
                                        minion.State = MinionState.Pushing;
                                        minion.TargetEntityId = bEnt.Id;
                                        var boulder = world.GetComponent<PushableBoulderComponent>(bEnt);
                                        if (boulder.AttachedPusherIds != null && !boulder.AttachedPusherIds.Contains(minionEntity.Id))
                                        {
                                            boulder.AttachedPusherIds.Add(minionEntity.Id);
                                        }
                                        world.AddComponent(bEnt, boulder);
                                        break;
                                    }
                                }

                                foreach (var creatureEntity in world.Query<HostileCreatureComponent, Transform3DComponent>())
                                {
                                    var cTrans = world.GetComponent<Transform3DComponent>(creatureEntity);
                                    if (Vector3.Distance(minionTrans.Position, cTrans.Position) <= swarmAggroRadius)
                                    {
                                        minion.State = MinionState.Attacking;
                                        minion.TargetEntityId = creatureEntity.Id;
                                        break;
                                    }
                                }

                                foreach (var carryEntity in world.Query<CarryableComponent, Transform3DComponent>())
                                {
                                    var cTrans = world.GetComponent<Transform3DComponent>(carryEntity);
                                    if (Vector3.Distance(minionTrans.Position, cTrans.Position) <= swarmAggroRadius)
                                    {
                                        minion.State = MinionState.Carrying;
                                        minion.TargetEntityId = carryEntity.Id;
                                        break;
                                    }
                                }

                                world.AddComponent(minionEntity, minionTrans);
                                world.AddComponent(minionEntity, minion);
                            }
                        }
                    }

                    // --- INTERACT / PLUCK SPROUTS / OPEN NEST MENU ---
                    bool interactPressed = (keyboard.IsKeyDown(Keys.F) && !_prevKeyboard.IsKeyDown(Keys.F)) ||
                                           (gamePad.Buttons.X == ButtonState.Pressed && _prevGamePad.Buttons.X == ButtonState.Released);

                    if (interactPressed)
                    {
                        // Pluck wild sprouts nearby
                        foreach (var sproutEntity in world.Query<WildSproutComponent, Transform3DComponent>())
                        {
                            var sprout = world.GetComponent<WildSproutComponent>(sproutEntity);
                            var sproutTrans = world.GetComponent<Transform3DComponent>(sproutEntity);

                            if (!sprout.IsPlucked && Vector3.Distance(transform.Position, sproutTrans.Position) <= 2.5f)
                            {
                                sprout.IsPlucked = true;
                                world.AddComponent(sproutEntity, sprout);
                                world.RemoveEntity(sproutEntity);

                                Random rnd = new Random();
                                Vector3 offset = new Vector3((float)rnd.NextDouble() * 2f - 1f, 0f, (float)rnd.NextDouble() * 2f - 1f);

                                var newMinion = world.CreateEntity();
                                float heightY = sprout.Type == MinionType.Winged ? 1.55f : 0.35f;
                                world.AddComponent(newMinion, new Transform3DComponent(sproutTrans.Position + new Vector3(0f, heightY, 0f)));
                                world.AddComponent(newMinion, new MinionComponent(entity.Id, offset, sprout.Type));
                                world.AddComponent(newMinion, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(sprout.Type), new Vector3(0.45f, 0.45f, 0.45f)));
                                break;
                            }
                        }

                        // Open Nest Storage Menu
                        foreach (var nestEntity in world.Query<MinionNestComponent, Transform3DComponent>())
                        {
                            var nestTrans = world.GetComponent<Transform3DComponent>(nestEntity);
                            var nestComp = world.GetComponent<MinionNestComponent>(nestEntity);

                            if (Vector3.Distance(transform.Position, nestTrans.Position) <= 4.5f)
                            {
                                nestComp.MenuOpen = true;
                                world.AddComponent(nestEntity, nestComp);
                                break;
                            }
                        }
                    }
                }

                world.AddComponent(entity, leader);
            }

            _prevKeyboard = keyboard;
            _prevMouse = mouse;
            _prevGamePad = gamePad;
        }
    }
}
