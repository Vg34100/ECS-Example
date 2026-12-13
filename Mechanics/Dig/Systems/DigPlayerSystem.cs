using System.Linq;
using System;
using ECS_Base.Mechanics.Input;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.UI.Systems;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigPlayerSystem
    {
        private readonly StatsSystem _statsSystem;
        private readonly DigToolType[] _toolCycle = new[] { DigToolType.Pickaxe, DigToolType.Drill, DigToolType.Grapple, DigToolType.Bomb };
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;
        private GamePadState _previousGamePad;

        public DigPlayerSystem(StatsSystem statsSystem)
        {
            _statsSystem = statsSystem;
        }

        public void Update(World world, float deltaTime)
        {
            _spillNoticeCooldown = Math.Max(0f, _spillNoticeCooldown - deltaTime);
            if (DigFeedbackUtils.IsHitStopActive(world))
                return;

            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            var keyboard = InputDevices.Keyboard();
            var mouse = InputDevices.Mouse();
            var gamePad = InputDevices.GamePad();
            if (UIStateUtils.IsGameplayBlocked(world))
            {
                _previousKeyboard = keyboard;
                _previousMouse = mouse;
                _previousGamePad = gamePad;
                return;
            }
            bool terrainChanged = false;
            if (DigWorldUtils.TryGetRun(world, out _, out var run) && run.Ended)
            {
                _previousKeyboard = keyboard;
                _previousMouse = mouse;
                _previousGamePad = gamePad;
                return;
            }

            foreach (var entity in world.Query<DigPlayerComponent, PositionComponent, VelocityComponent, ColliderComponent>().ToList())
            {
                var player = world.GetComponent<DigPlayerComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                var stats = world.GetComponent<StatsComponent>(entity);

                if (stats.IsDead || stats.Health <= 0f)
                    continue; // DigRunSystem ends the run (no respawn: death costs the satchel)

                player.SwingCooldown = Math.Max(0f, player.SwingCooldown - deltaTime);
                player.BombCooldown = Math.Max(0f, player.BombCooldown - deltaTime);
                player.DrillTimer = Math.Max(0f, player.DrillTimer - deltaTime);
                player.InvulnerabilityTimer = Math.Max(0f, player.InvulnerabilityTimer - deltaTime);

                HandleToolSelection(ref player, keyboard, gamePad);

                float inputX = 0f;
                if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left))
                    inputX -= 1f;
                if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right))
                    inputX += 1f;
                if (gamePad.IsConnected && MathF.Abs(gamePad.ThumbSticks.Left.X) > 0.18f)
                    inputX = gamePad.ThumbSticks.Left.X;

                if (!player.GrappleAttached)
                    velocity.Value.X = inputX * player.MoveSpeed;

                if (inputX < -0.05f)
                    player.Facing = -1;
                else if (inputX > 0.05f)
                    player.Facing = 1;

                player.AimDirection = GetAimDirection(world, GetPlayerCenter(position, collider), player, mouse, gamePad);
                player.IsGrounded = CollidesWithBlockingTerrain(digWorld, OffsetBounds(position, collider, 0, 1));

                bool jumpPressed = Pressed(keyboard, _previousKeyboard, Keys.Space) || Pressed(keyboard, _previousKeyboard, Keys.W) || Pressed(keyboard, _previousKeyboard, Keys.Up);
                jumpPressed |= gamePad.IsConnected && gamePad.Buttons.A == ButtonState.Pressed && _previousGamePad.Buttons.A == ButtonState.Released;
                if (jumpPressed && player.GrappleAttached)
                {
                    player.GrappleAttached = false;
                    velocity.Value = new Vector2(velocity.Value.X * 0.55f, -player.JumpSpeed * 0.9f);
                }
                else if (player.IsGrounded && jumpPressed && !player.GrappleAttached)
                {
                    velocity.Value.Y = -player.JumpSpeed;
                    player.IsGrounded = false;
                }

                bool attackPressed = mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
                bool attackHeld = mouse.LeftButton == ButtonState.Pressed;
                bool padAttackPressed = gamePad.IsConnected && gamePad.Triggers.Right > 0.45f && _previousGamePad.Triggers.Right <= 0.45f;
                bool padAttackHeld = gamePad.IsConnected && gamePad.Triggers.Right > 0.45f;
                attackPressed |= padAttackPressed;
                attackHeld |= padAttackHeld;

                HandleToolUsage(world, entity, ref digWorld, ref player, ref position, ref velocity, collider, attackPressed, attackHeld, ref terrainChanged);

                player.PreviousVelocityY = velocity.Value.Y;
                if (!player.GrappleAttached)
                    velocity.Value.Y = Math.Min(velocity.Value.Y + (player.Gravity * deltaTime), player.MaxFallSpeed);

                ResolveEmbedded(ref position, ref velocity, ref player, collider, digWorld);
                MoveAxisX(ref position, ref velocity, ref player, collider, digWorld, deltaTime);
                MoveAxisY(ref position, ref velocity, ref player, collider, digWorld, deltaTime);

                bool wasGrounded = player.IsGrounded;
                player.IsGrounded = CollidesWithBlockingTerrain(digWorld, OffsetBounds(position, collider, 0, 1));
                UpdateAimVisual(world, entity, position, collider, player);
                world.AddComponent(entity, player);
                world.AddComponent(entity, position);
                world.AddComponent(entity, velocity);

                if (!wasGrounded && player.IsGrounded && player.PreviousVelocityY > player.FallDamageThreshold)
                    DigCombat.HurtPlayer(world, _statsSystem, entity, MathF.Ceiling((player.PreviousVelocityY - player.FallDamageThreshold) / 20f), "a long fall");
            }

            DigCombat.RemoveDead(world);

            if (terrainChanged)
                world.AddComponent(worldEntity, digWorld);

            _previousKeyboard = keyboard;
            _previousMouse = mouse;
            _previousGamePad = gamePad;
        }

        private void HandleToolSelection(ref DigPlayerComponent player, KeyboardState keyboard, GamePadState gamePad)
        {
            if (Pressed(keyboard, _previousKeyboard, Keys.Q) || (gamePad.IsConnected && gamePad.Buttons.LeftShoulder == ButtonState.Pressed && _previousGamePad.Buttons.LeftShoulder == ButtonState.Released))
            {
                CycleTool(ref player, -1);
            }

            if (Pressed(keyboard, _previousKeyboard, Keys.E) || (gamePad.IsConnected && gamePad.Buttons.RightShoulder == ButtonState.Pressed && _previousGamePad.Buttons.RightShoulder == ButtonState.Released))
            {
                CycleTool(ref player, 1);
            }
        }

        private void CycleTool(ref DigPlayerComponent player, int delta)
        {
            int index = 0;
            for (int i = 0; i < _toolCycle.Length; i++)
            {
                if (_toolCycle[i] == player.SelectedTool)
                {
                    index = i;
                    break;
                }
            }

            index = (index + delta + _toolCycle.Length) % _toolCycle.Length;
            player.SelectedTool = _toolCycle[index];
        }

        private void HandleToolUsage(World world, Entity playerEntity, ref DigWorldComponent digWorld, ref DigPlayerComponent player, ref PositionComponent position, ref VelocityComponent velocity, ColliderComponent collider, bool attackPressed, bool attackHeld, ref bool terrainChanged)
        {
            Vector2 playerCenter = GetPlayerCenter(position, collider);
            Vector2 target = playerCenter + (player.AimDirection * player.MiningReach);

            switch (player.SelectedTool)
            {
                case DigToolType.Pickaxe:
                    if (attackPressed && player.SwingCooldown <= 0f)
                    {
                        if (MineCircle(ref digWorld, target, player.MiningRadius, ref player, world, weakMode: false, player.AimDirection))
                            terrainChanged = true;
                        player.SwingCooldown = player.SwingInterval;
                    }
                    player.GrappleAttached = false;
                    break;

                case DigToolType.Drill:
                    if (attackHeld && player.DrillTimer <= 0f)
                    {
                        if (MineCircle(ref digWorld, target, player.DrillRadius, ref player, world, weakMode: true, player.AimDirection))
                            terrainChanged = true;
                        player.DrillTimer = player.DrillInterval;
                    }
                    player.GrappleAttached = false;
                    break;

                case DigToolType.Grapple:
                    if (attackPressed)
                    {
                        if (player.GrappleAttached)
                        {
                            player.GrappleAttached = false;
                        }
                        else if (DigWorldUtils.TryRaycastSolid(digWorld, playerCenter, player.AimDirection, player.GrappleRange, out var hit))
                        {
                            player.GrappleAttached = true;
                            player.GrappleAnchor = hit.ToVector2();
                        }
                    }

                    if (player.GrappleAttached)
                    {
                        Vector2 toAnchor = player.GrappleAnchor - playerCenter;
                        if (toAnchor.LengthSquared() < 4f)
                        {
                            player.GrappleAttached = false;
                            velocity.Value *= 0.35f;
                        }
                        else
                        {
                            toAnchor.Normalize();
                            velocity.Value = toAnchor * player.GrapplePullSpeed;
                        }
                    }
                    break;

                case DigToolType.Bomb:
                    if (attackPressed && player.BombCooldown <= 0f)
                    {
                        if (player.Bombs > 0)
                        {
                            SpawnBomb(world, playerEntity, position, collider, player);
                            player.Bombs--;
                        }
                        else DigFeedbackUtils.Announce(world, "NO BOMBS LEFT  -  SHOPS SELL BOMB PACKS");
                        player.BombCooldown = 0.35f;
                    }
                    player.GrappleAttached = false;
                    break;
            }
        }

        private static void SpawnBomb(World world, Entity owner, PositionComponent position, ColliderComponent collider, DigPlayerComponent player)
        {
            var bomb = world.CreateEntity();
            Vector2 center = GetPlayerCenter(position, collider) + (player.AimDirection * 6f);
            Vector2 throwVelocity = new Vector2(player.AimDirection.X * 42f, (player.AimDirection.Y * 28f) - 16f);
            world.AddComponent(bomb, new PositionComponent(center.X - 2f, center.Y - 2f));
            world.AddComponent(bomb, new ColliderComponent(new Rectangle(0, 0, 4, 4), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(bomb, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(32, 32, 32), new Vector2(4, 4)));
            world.AddComponent(bomb, new DigBombComponent(1.1f, player.BombRadius, owner, throwVelocity));
        }

        private static void ResolveEmbedded(ref PositionComponent position, ref VelocityComponent velocity, ref DigPlayerComponent player, ColliderComponent collider, DigWorldComponent digWorld)
        {
            var bounds = DigWorldUtils.GetBounds(position, collider);
            if (!CollidesWithBlockingTerrain(digWorld, bounds))
                return;

            if (DigWorldUtils.TryFindNearestFreeSpot(digWorld, bounds, 8, true, out var offset))
            {
                position.Value += offset.ToVector2();
                velocity.Value = Vector2.Zero;
                player.Remainder = Vector2.Zero;
            }
        }

        private static Rectangle OffsetBounds(PositionComponent position, ColliderComponent collider, int offsetX, int offsetY)
        {
            var bounds = DigWorldUtils.GetBounds(position, collider);
            bounds.Offset(offsetX, offsetY);
            return bounds;
        }

        private static Vector2 GetPlayerCenter(PositionComponent position, ColliderComponent collider)
        {
            var bounds = DigWorldUtils.GetBounds(position, collider);
            return new Vector2(bounds.Center.X, bounds.Center.Y);
        }

        private static bool Pressed(KeyboardState current, KeyboardState previous, Keys key)
        {
            return current.IsKeyDown(key) && previous.IsKeyUp(key);
        }

        private static Vector2 GetAimDirection(World world, Vector2 playerCenter, DigPlayerComponent player, MouseState mouse, GamePadState gamePad)
        {
            if (gamePad.IsConnected)
            {
                Vector2 stick = new Vector2(gamePad.ThumbSticks.Right.X, -gamePad.ThumbSticks.Right.Y);
                if (stick.LengthSquared() >= 0.12f)
                {
                    stick.Normalize();
                    return stick;
                }
            }

            // The camera's real transform (position, zoom, kick, shake); the mouse is already in the 1280x720 frame
            // (InputDevices undoes the letterbox), and RenderResolution only exists during Draw.
            Vector2 worldMouse = ECS_Base.Mechanics.Camera.Systems.CameraSystem.ScreenToWorld(world, new Vector2(mouse.X, mouse.Y));

            Vector2 delta = worldMouse - playerCenter;
            if (delta.LengthSquared() < 2f)
                return new Vector2(player.Facing * 0.55f, 0.83f);

            delta.Normalize();
            return delta;
        }

        /// <summary>Hard cells: the drill needs a hardened bit (DRILL BIT rank 2, DIVE HARD BIT) to cut them; the pickaxe always can.</summary>
        public static bool IsHard(DigCellType cell) => DigWorldUtils.IsStoneLike(cell) || cell == DigCellType.Crystal;

        /// <summary>Cells no tool cuts (bombs clear magma).</summary>
        public static bool IsUncuttable(DigCellType cell) => cell == DigCellType.Bedrock || cell == DigCellType.Magma;

        private static float _spillNoticeCooldown;

        private static bool MineCircle(ref DigWorldComponent digWorld, Vector2 center, int radius, ref DigPlayerComponent player, World world, bool weakMode, Vector2 aimDirection)
        {
            int cx = (int)MathF.Round(center.X);
            int cy = (int)MathF.Round(center.Y);
            int radiusSq = radius * radius;
            int removedCount = 0;
            int blockedCount = 0;
            int goldGained = 0;
            int ironGained = 0;
            int oreCount = 0;
            DigImpactMaterial? impactMaterial = null;
            DigImpactMaterial oreMaterial = DigImpactMaterial.Gold;

            foreach (var entity in world.Query<DigResourceBarComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var bar = world.GetComponent<DigResourceBarComponent>(entity);
                var pos = world.GetComponent<PositionComponent>(entity);
                var col = world.GetComponent<ColliderComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(pos, col);
                if (!bounds.Contains(cx, cy))
                    continue;

                bar.HitPoints -= weakMode ? 1 : 2;
                bar.HitFlashTimer = 0.14f;
                impactMaterial = bar.Type == DigResourceBarType.Gold ? DigImpactMaterial.BarGold : DigImpactMaterial.BarIron;
                if (bar.HitPoints <= 0)
                {
                    int kept = DigRunRules.CollectGold(ref player, bar.GoldReward);
                    DigRunRules.CollectIron(ref player, bar.IronReward);
                    world.RemoveEntity(entity);
                    DigFeedbackUtils.TriggerMiningImpact(world, center, aimDirection, impactMaterial.Value, 6, 2, weakMode);
                    DigFeedbackUtils.TriggerOrePop(world, center, DigFeedbackUtils.MaterialColor(impactMaterial.Value), 8);
                    if (kept < bar.GoldReward) SatchelFull(world);
                }
                else
                {
                    world.AddComponent(entity, bar);
                    DigFeedbackUtils.TriggerMiningImpact(world, center, aimDirection, impactMaterial.Value, 3, 0, weakMode);
                }
                return true;
            }

            for (int y = cy - radius; y <= cy + radius; y++)
            {
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    int dx = x - cx;
                    int dy = y - cy;
                    if ((dx * dx) + (dy * dy) > radiusSq)
                        continue;

                    DigCellType cell = DigWorldUtils.GetCell(digWorld, x, y);
                    if (cell == DigCellType.Empty)
                        continue;
                    if (IsUncuttable(cell) || (weakMode && IsHard(cell) && !player.DrillCutsStone))
                    {
                        blockedCount++;
                        continue;
                    }

                    impactMaterial ??= DigFeedbackUtils.MaterialOf(cell);
                    var biome = DigBiomes.At(y, digWorld.SurfaceY, digWorld.Height);
                    if (cell == DigCellType.Gold) { goldGained += biome.GoldPerCell; oreCount++; oreMaterial = DigImpactMaterial.Gold; }
                    else if (cell == DigCellType.Crystal) { goldGained += biome.CrystalGold; oreCount++; oreMaterial = DigImpactMaterial.Crystal; }
                    else if (cell == DigCellType.Iron) { ironGained += biome.IronPerCell; oreCount++; if (goldGained == 0) oreMaterial = DigImpactMaterial.Iron; }

                    DigWorldUtils.SetCell(ref digWorld, x, y, DigCellType.Empty);
                    removedCount++;
                }
            }

            int keptGold = DigRunRules.CollectGold(ref player, goldGained);
            DigRunRules.CollectIron(ref player, ironGained);
            if (keptGold < goldGained) SatchelFull(world);

            int hits = DigCombat.DamageEnemiesInRadius(world, center, radius + 2f, weakMode ? DigCombat.DrillDamage : DigCombat.PickDamage, aimDirection);

            if (removedCount > 0 && impactMaterial.HasValue)
                DigFeedbackUtils.TriggerMiningImpact(world, center, aimDirection, impactMaterial.Value, removedCount, oreCount, weakMode);
            else if (blockedCount > 0)
                DigFeedbackUtils.EmitSparks(world, center, aimDirection, weakMode ? 4 : 7, new Color(255, 236, 190)); // clink: too hard for this tool
            if (goldGained + ironGained > 0)
                DigFeedbackUtils.TriggerOrePop(world, center, DigFeedbackUtils.MaterialColor(oreMaterial), goldGained + ironGained);

            return removedCount > 0 || hits > 0;
        }

        private static void SatchelFull(World world)
        {
            if (_spillNoticeCooldown > 0f) return;
            _spillNoticeCooldown = 3f;
            DigFeedbackUtils.Announce(world, "SATCHEL FULL  -  BANK AT A TERMINAL");
        }

        private static void MoveAxisX(ref PositionComponent position, ref VelocityComponent velocity, ref DigPlayerComponent player, ColliderComponent collider, DigWorldComponent digWorld, float deltaTime)
        {
            player.Remainder.X += velocity.Value.X * deltaTime;
            int move = (int)MathF.Round(player.Remainder.X);
            if (move == 0)
                return;

            player.Remainder.X -= move;
            int step = Math.Sign(move);
            while (move != 0)
            {
                position.Value.X += step;
                if (CollidesWithBlockingTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
                {
                    bool stepped = false;
                    if (player.IsGrounded)
                    {
                        for (int i = 1; i <= player.StepHeight; i++)
                        {
                            position.Value.Y -= 1f;
                            if (!CollidesWithBlockingTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
                            {
                                stepped = true;
                                break;
                            }
                        }
                    }

                    if (!stepped)
                    {
                        position.Value.X -= step;
                        velocity.Value.X = 0f;
                        player.Remainder.X = 0f;
                        break;
                    }
                }
                move -= step;
            }
        }

        private static void MoveAxisY(ref PositionComponent position, ref VelocityComponent velocity, ref DigPlayerComponent player, ColliderComponent collider, DigWorldComponent digWorld, float deltaTime)
        {
            player.Remainder.Y += velocity.Value.Y * deltaTime;
            int move = (int)MathF.Round(player.Remainder.Y);
            if (move == 0)
                return;

            player.Remainder.Y -= move;
            int step = Math.Sign(move);
            while (move != 0)
            {
                position.Value.Y += step;
                if (CollidesWithBlockingTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
                {
                    position.Value.Y -= step;
                    velocity.Value.Y = 0f;
                    player.Remainder.Y = 0f;
                    break;
                }
                move -= step;
            }
        }

        private static void UpdateAimVisual(World world, Entity playerEntity, PositionComponent position, ColliderComponent collider, DigPlayerComponent player)
        {
            Vector2 playerCenter = GetPlayerCenter(position, collider);
            float rotation = MathF.Atan2(player.AimDirection.Y, player.AimDirection.X);
            float reach = MathF.Max(5f, player.MiningReach * 0.65f);
            float anticipationOffset = 0f;
            float anticipationSize = 1f;

            if (player.SelectedTool == DigToolType.Pickaxe && player.SwingCooldown > 0f)
            {
                float progress = 1f - MathHelper.Clamp(player.SwingCooldown / Math.Max(0.01f, player.SwingInterval), 0f, 1f);
                if (progress < 0.35f)
                    anticipationOffset = MathHelper.Lerp(-3.5f, -1f, progress / 0.35f);
                else
                    anticipationOffset = MathHelper.Lerp(-1f, 4.5f, (progress - 0.35f) / 0.65f);
                anticipationSize = 1.2f + (MathF.Sin(progress * MathF.PI) * 0.18f);
            }
            else if (player.SelectedTool == DigToolType.Drill && player.DrillTimer > 0f)
            {
                float pulse = 1f - MathHelper.Clamp(player.DrillTimer / Math.Max(0.01f, player.DrillInterval), 0f, 1f);
                anticipationOffset = 2.5f + (MathF.Sin(pulse * MathF.PI) * 1.5f);
                anticipationSize = 1.15f;
            }

            Vector2 size = player.SelectedTool switch
            {
                DigToolType.Pickaxe => new Vector2(8f, 2f) * anticipationSize,
                DigToolType.Drill => new Vector2(10f, 2f) * anticipationSize,
                DigToolType.Grapple => new Vector2(player.GrappleAttached ? Vector2.Distance(playerCenter, player.GrappleAnchor) : 9f, 1f),
                DigToolType.Bomb => new Vector2(5f, 5f),
                _ => new Vector2(8f, 2f)
            };
            Color color = player.SelectedTool switch
            {
                DigToolType.Pickaxe => new Color(205, 180, 110),
                DigToolType.Drill => new Color(120, 190, 255),
                DigToolType.Grapple => new Color(180, 180, 180),
                DigToolType.Bomb => new Color(255, 120, 60),
                _ => Color.White
            };
            Vector2 center = player.SelectedTool == DigToolType.Grapple && player.GrappleAttached
                ? (playerCenter + player.GrappleAnchor) * 0.5f
                : playerCenter + (player.AimDirection * (reach + anticipationOffset));

            world.AddComponent(playerEntity, new RotatedRectComponent(center, size, rotation, color));
        }

        private static bool CollidesWithBlockingTerrain(DigWorldComponent digWorld, Rectangle bounds)
        {
            return DigWorldUtils.CollidesWithTerrain(digWorld, bounds, ignoreLooseDebris: true);
        }
    }
}
