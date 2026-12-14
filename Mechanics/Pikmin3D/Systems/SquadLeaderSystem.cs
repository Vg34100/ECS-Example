using System;
using ECS_Base.Mechanics.Input;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Collision3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement3D.Components;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.PlayerController.Components;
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
        private readonly Audio3DSystem _audioSystem = new Audio3DSystem();

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            var mouse = InputDevices.Mouse();
            var gamePad = InputDevices.GamePad();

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

            foreach (var entity in world.Query<SquadLeaderComponent, Transform3DComponent, CharacterController3DComponent>().ToList())
            {
                var leader = world.GetComponent<SquadLeaderComponent>(entity);
                var transform = world.GetComponent<Transform3DComponent>(entity);
                var character = world.GetComponent<CharacterController3DComponent>(entity);

                if (leader.ThrowTimer > 0f)
                    leader.ThrowTimer -= deltaTime;

                float maxThrowDist = leader.SelectedType == MinionType.Yellow ? 14.0f : 8.5f;
                leader.AimDistance = maxThrowDist;

                // --- COYOTE TIME & JUMP BUFFERING & VARIABLE JUMP HEIGHT ---
                if (character.IsGrounded)
                {
                    leader.CoyoteTimer = 0.15f;
                    leader.IsJumping = false;
                    leader.VariableJumpTimer = 0f;
                }
                else
                {
                    if (leader.CoyoteTimer > 0f) leader.CoyoteTimer -= deltaTime;
                }

                bool jumpPressed = (keyboard.IsKeyDown(Keys.Space) && !_prevKeyboard.IsKeyDown(Keys.Space)) ||
                                   (gamePad.Buttons.A == ButtonState.Pressed && _prevGamePad.Buttons.A == ButtonState.Released);

                if (jumpPressed)
                {
                    leader.JumpBufferTimer = 0.15f;
                }
                else if (leader.JumpBufferTimer > 0f)
                {
                    leader.JumpBufferTimer -= deltaTime;
                }

                if (leader.JumpBufferTimer > 0f && (character.IsGrounded || leader.CoyoteTimer > 0f))
                {
                    character.VerticalVelocity = 8.5f;
                    character.IsGrounded = false;
                    leader.CoyoteTimer = 0f;
                    leader.JumpBufferTimer = 0f;
                    leader.IsJumping = true;
                    leader.VariableJumpTimer = 0.25f;
                }

                bool jumpHeld = keyboard.IsKeyDown(Keys.Space) || gamePad.Buttons.A == ButtonState.Pressed;
                if (leader.IsJumping && jumpHeld && leader.VariableJumpTimer > 0f)
                {
                    character.VerticalVelocity += 16f * deltaTime;
                    leader.VariableJumpTimer -= deltaTime;
                }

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

                // --- (2) CONTROLLER & KEYBOARD LOCK-ON TARGET CYCLING (R Key / Tab / Scroll Wheel / Y Button / DPad Up / RS Click) ---
                bool cycleTargetPressed = (keyboard.IsKeyDown(Keys.R) && !_prevKeyboard.IsKeyDown(Keys.R)) ||
                                          (keyboard.IsKeyDown(Keys.Tab) && !_prevKeyboard.IsKeyDown(Keys.Tab)) ||
                                          (gamePad.Buttons.Y == ButtonState.Pressed && _prevGamePad.Buttons.Y == ButtonState.Released) ||
                                          (gamePad.Buttons.RightStick == ButtonState.Pressed && _prevGamePad.Buttons.RightStick == ButtonState.Released) ||
                                          (gamePad.DPad.Up == ButtonState.Pressed && _prevGamePad.DPad.Up == ButtonState.Released) ||
                                          (mouse.ScrollWheelValue != _prevMouse.ScrollWheelValue && leader.LockedTargetEntityId != -1);

                Vector3 forwardDir = Vector3.Transform(Vector3.Forward, Matrix.CreateRotationY(transform.Rotation.Y));

                if (lockOnPressed)
                {
                    if (leader.LockedTargetEntityId != -1)
                    {
                        leader.LockedTargetEntityId = -1; // Toggle Off
                    }
                    else
                    {
                        // (3) Smart Lock-On Selection nearest to facing/aim direction
                        leader.LockedTargetEntityId = FindBestLockOnTarget(world, transform.Position, forwardDir, maxThrowDist);
                    }
                }
                else if (cycleTargetPressed && leader.LockedTargetEntityId != -1)
                {
                    // (2 & 3) Cycle to NEXT adjacent target in range
                    leader.LockedTargetEntityId = FindNextLockOnTarget(world, transform.Position, forwardDir, maxThrowDist, leader.LockedTargetEntityId);
                }

                // Check Lock-On Target Distance Limit (14.0m max)
                if (leader.LockedTargetEntityId != -1)
                {
                    var lockedEnt = world.GetEntities().FirstOrDefault(e => e.Id == leader.LockedTargetEntityId);
                    if (lockedEnt != null && world.TryGetComponent<Transform3DComponent>(lockedEnt, out var lockedTrans))
                    {
                        float targetDist = Vector3.Distance(transform.Position, lockedTrans.Position);

                        if (targetDist <= 14.0f)
                        {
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
                    Vector2 rightStick = gamePad.ThumbSticks.Right;

                    if (rightStick.LengthSquared() > 0.04f)
                    {
                        Vector3 stickAim = new Vector3(rightStick.X, 0f, -rightStick.Y);
                        stickAim = Vector3.Transform(stickAim, Matrix.CreateRotationY(cameraYaw));
                        leader.AimTargetPosition = transform.Position + stickAim * maxThrowDist;
                    }
                    else
                    {
                        leader.AimTargetPosition = transform.Position + forwardDir * maxThrowDist;
                    }
                }

                // Update Reticle Entity Position
                foreach (var reticleEntity in world.Query<AimReticle3DComponent, Transform3DComponent>())
                {
                    var reticleTrans = world.GetComponent<Transform3DComponent>(reticleEntity);
                    reticleTrans.Position = leader.AimTargetPosition;
                    world.AddComponent(reticleEntity, reticleTrans);
                }

                // Check Nest Menu State
                bool isNestMenuOpen = false;
                foreach (var nestEntity in world.Query<MinionNestComponent>())
                {
                    var nest = world.GetComponent<MinionNestComponent>(nestEntity);
                    if (nest.MenuOpen)
                    {
                        isNestMenuOpen = true;
                        break;
                    }
                }

                if (!isNestMenuOpen)
                {
                    // --- DISBAND SQUAD COMMAND (T Key / DPad Down) ---
                    bool disbandPressed = (keyboard.IsKeyDown(Keys.T) && !_prevKeyboard.IsKeyDown(Keys.T)) ||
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

                    // --- THROW MECHANIC (Left Click / J Key / RT / A) ---
                    bool throwPressed = (keyboard.IsKeyDown(Keys.J) && !_prevKeyboard.IsKeyDown(Keys.J)) ||
                                        (mouse.LeftButton == ButtonState.Pressed && _prevMouse.LeftButton == ButtonState.Released) ||
                                        (gamePad.Triggers.Right > 0.3f && _prevGamePad.Triggers.Right <= 0.3f);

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

                            Vector3 startPos = transform.Position + new Vector3(0f, 0.8f, 0f);
                            minionTrans.Position = startPos;

                            float flightTime = 0.65f;
                            Vector3 delta = leader.AimTargetPosition - startPos;
                            Vector3 horizontalVelocity = new Vector3(delta.X, 0f, delta.Z) / flightTime;
                            float gravity = 18f;
                            float verticalVelocity = (delta.Y / flightTime) + (0.5f * gravity * flightTime);

                            minionComp.State = MinionState.Thrown;
                            minionComp.Velocity = horizontalVelocity + new Vector3(0f, verticalVelocity, 0f);
                            minionComp.TargetEntityId = leader.LockedTargetEntityId;

                            world.AddComponent(minionToThrow.Entity, minionComp);
                            world.AddComponent(minionToThrow.Entity, minionTrans);

                            _audioSystem.PlaySoundCue(startPos, transform.Position, SoundCueType.PikminThrow);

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
                        foreach (var sproutEntity in world.Query<WildSproutComponent, Transform3DComponent>().ToList())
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
                    }
                }

                world.AddComponent(entity, leader);
                world.AddComponent(entity, character);
            }

            _prevKeyboard = keyboard;
            _prevMouse = mouse;
            _prevGamePad = gamePad;
        }

        private static int FindBestLockOnTarget(World world, Vector3 playerPos, Vector3 aimDir, float maxDist)
        {
            var candidates = GetAllLockOnCandidates(world, playerPos, aimDir, maxDist);
            return candidates.Count > 0 ? candidates[0].Id : -1;
        }

        private static int FindNextLockOnTarget(World world, Vector3 playerPos, Vector3 aimDir, float maxDist, int currentTargetId)
        {
            var candidates = GetAllLockOnCandidates(world, playerPos, aimDir, maxDist);
            if (candidates.Count <= 1) return currentTargetId;

            int index = candidates.FindIndex(c => c.Id == currentTargetId);
            int nextIndex = (index + 1) % candidates.Count;
            return candidates[nextIndex].Id;
        }

        private static List<(int Id, Vector3 Pos, float AngleScore)> GetAllLockOnCandidates(World world, Vector3 playerPos, Vector3 aimDir, float maxDist)
        {
            var candidates = new List<(int Id, Vector3 Pos)>();

            foreach (var cEnt in world.Query<HostileCreatureComponent, Transform3DComponent>())
            {
                var cComp = world.GetComponent<HostileCreatureComponent>(cEnt);
                if (!cComp.IsDead) candidates.Add((cEnt.Id, world.GetComponent<Transform3DComponent>(cEnt).Position));
            }
            foreach (var cEnt in world.Query<CarryableComponent, Transform3DComponent>())
            {
                candidates.Add((cEnt.Id, world.GetComponent<Transform3DComponent>(cEnt).Position));
            }
            foreach (var bEnt in world.Query<PushableBoulderComponent, Transform3DComponent>())
            {
                candidates.Add((bEnt.Id, world.GetComponent<Transform3DComponent>(bEnt).Position));
            }
            foreach (var pEnt in world.Query<MushroomBouncePadComponent, Transform3DComponent>())
            {
                candidates.Add((pEnt.Id, world.GetComponent<Transform3DComponent>(pEnt).Position));
            }
            foreach (var sEnt in world.Query<CounterweightSeesawComponent, Transform3DComponent>())
            {
                candidates.Add((sEnt.Id, world.GetComponent<Transform3DComponent>(sEnt).Position));
            }
            foreach (var ventEnt in world.Query<AirUpdraftVentComponent, Transform3DComponent>())
            {
                candidates.Add((ventEnt.Id, world.GetComponent<Transform3DComponent>(ventEnt).Position));
            }
            foreach (var elecEnt in world.Query<ElectricCircuitComponent, Transform3DComponent>())
            {
                candidates.Add((elecEnt.Id, world.GetComponent<Transform3DComponent>(elecEnt).Position));
            }
            foreach (var moundEnt in world.Query<BuriedMoundComponent, Transform3DComponent>())
            {
                var mound = world.GetComponent<BuriedMoundComponent>(moundEnt);
                if (!mound.IsFullyDug) candidates.Add((moundEnt.Id, world.GetComponent<Transform3DComponent>(moundEnt).Position));
            }

            // (3) Smart angle score: Combines distance and alignment with facing/aim direction
            return candidates.Where(c => Vector3.Distance(playerPos, c.Pos) <= maxDist)
                             .Select(c =>
                             {
                                 Vector3 dirToTarget = Vector3.Normalize(c.Pos - playerPos);
                                 dirToTarget.Y = 0f;
                                 float dot = Vector3.Dot(aimDir, dirToTarget);
                                 float score = Vector3.Distance(playerPos, c.Pos) * (1.5f - dot * 0.5f);
                                 return (c.Id, c.Pos, AngleScore: score);
                             })
                             .OrderBy(c => c.AngleScore)
                             .ToList();
        }
    }
}
