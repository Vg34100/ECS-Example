using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.Rendering.Components;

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
            if (DigFeedbackUtils.IsHitStopActive(world))
                return;

            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            var keyboard = Keyboard.GetState();
            var mouse = Mouse.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            bool terrainChanged = false;
            var batsToRemove = new List<Entity>();

            foreach (var entity in world.Query<DigPlayerComponent, PositionComponent, VelocityComponent, ColliderComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                var stats = world.GetComponent<StatsComponent>(entity);

                if (stats.IsDead)
                {
                    Respawn(ref position, ref velocity, ref player, ref stats);
                }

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
                player.IsGrounded = DigWorldUtils.CollidesWithTerrain(digWorld, OffsetBounds(position, collider, 0, 1));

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

                HandleToolUsage(world, entity, ref digWorld, ref player, ref position, ref velocity, collider, stats, attackPressed, attackHeld, ref terrainChanged, batsToRemove);

                player.PreviousVelocityY = velocity.Value.Y;
                if (!player.GrappleAttached)
                    velocity.Value.Y = Math.Min(velocity.Value.Y + (player.Gravity * deltaTime), player.MaxFallSpeed);

                bool crushedLooseTerrain = ResolveEmbedded(ref position, ref velocity, ref player, collider, ref digWorld);
                if (crushedLooseTerrain)
                    terrainChanged = true;
                MoveAxisX(ref position, ref velocity, ref player, collider, digWorld, deltaTime);
                MoveAxisY(ref position, ref velocity, ref player, collider, digWorld, deltaTime);

                bool wasGrounded = player.IsGrounded;
                player.IsGrounded = DigWorldUtils.CollidesWithTerrain(digWorld, OffsetBounds(position, collider, 0, 1));
                if (!wasGrounded && player.IsGrounded && player.PreviousVelocityY > player.FallDamageThreshold)
                {
                    _statsSystem.ApplyDamage(world, entity, MathF.Ceiling((player.PreviousVelocityY - player.FallDamageThreshold) / 20f));
                }

                if (position.Value.Y > digWorld.Height + 24)
                {
                    _statsSystem.ApplyDamage(world, entity, stats.MaxHealth + 1f);
                    Respawn(ref position, ref velocity, ref player, ref stats);
                }

                UpdateAimVisual(world, entity, position, collider, player);
                world.AddComponent(entity, player);
                world.AddComponent(entity, position);
                world.AddComponent(entity, velocity);
                world.AddComponent(entity, stats);
            }

            foreach (var bat in batsToRemove)
                world.RemoveEntity(bat);

            if (terrainChanged || digWorld.TextureDirty)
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

        private void HandleToolUsage(World world, Entity playerEntity, ref DigWorldComponent digWorld, ref DigPlayerComponent player, ref PositionComponent position, ref VelocityComponent velocity, ColliderComponent collider, StatsComponent stats, bool attackPressed, bool attackHeld, ref bool terrainChanged, List<Entity> batsToRemove)
        {
            Vector2 playerCenter = GetPlayerCenter(position, collider);
            Vector2 target = playerCenter + (player.AimDirection * player.MiningReach);

            switch (player.SelectedTool)
            {
                case DigToolType.Pickaxe:
                    if (attackPressed && player.SwingCooldown <= 0f)
                    {
                        if (MineCircle(ref digWorld, target, player.MiningRadius, ref player, world, batsToRemove, weakMode: false, player.AimDirection))
                            terrainChanged = true;
                        player.SwingCooldown = 0.18f;
                    }
                    player.GrappleAttached = false;
                    break;

                case DigToolType.Drill:
                    if (attackHeld && player.DrillTimer <= 0f)
                    {
                        if (MineCircle(ref digWorld, target, player.DrillRadius, ref player, world, batsToRemove, weakMode: true, player.AimDirection))
                            terrainChanged = true;
                        player.DrillTimer = player.HasDrillMod ? 0.038f : 0.05f;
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
                        SpawnBomb(world, playerEntity, position, collider, player);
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
            world.AddComponent(bomb, new PositionComponent(center.X - 2f, center.Y - 2f));
            world.AddComponent(bomb, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(32, 32, 32), new Vector2(4, 4)));
            world.AddComponent(bomb, new DigBombComponent(1.1f, player.BombRadius, owner));
        }

        private static bool ResolveEmbedded(ref PositionComponent position, ref VelocityComponent velocity, ref DigPlayerComponent player, ColliderComponent collider, ref DigWorldComponent digWorld)
        {
            var bounds = DigWorldUtils.GetBounds(position, collider);
            if (!DigWorldUtils.CollidesWithTerrain(digWorld, bounds))
                return false;

            var expandedBounds = bounds;
            expandedBounds.Inflate(1, 1);
            bool crushedLooseTerrain = CrushLooseOverlappingCells(expandedBounds, ref digWorld);
            if (crushedLooseTerrain && !DigWorldUtils.CollidesWithTerrain(digWorld, bounds))
                return true;

            if (DigWorldUtils.TryFindNearestFreeSpot(digWorld, bounds, 8, out var offset))
            {
                position.Value += offset.ToVector2();
                velocity.Value = Vector2.Zero;
                player.Remainder = Vector2.Zero;
            }

            return crushedLooseTerrain;
        }

        private static bool CrushLooseOverlappingCells(Rectangle bounds, ref DigWorldComponent digWorld)
        {
            bool changed = false;
            bool[,] visited = new bool[bounds.Width, bounds.Height];

            for (int localY = 0; localY < bounds.Height; localY++)
            {
                for (int localX = 0; localX < bounds.Width; localX++)
                {
                    int x = bounds.Left + localX;
                    int y = bounds.Top + localY;
                    if (visited[localX, localY])
                        continue;

                    DigCellType startCell = DigWorldUtils.GetCell(digWorld, x, y);
                    if (startCell == DigCellType.Empty || startCell == DigCellType.Bedrock)
                        continue;

                    var cluster = new List<Point>();
                    var queue = new Queue<Point>();
                    queue.Enqueue(new Point(x, y));
                    visited[localX, localY] = true;
                    bool tooLarge = false;

                    while (queue.Count > 0 && !tooLarge)
                    {
                        var point = queue.Dequeue();
                        cluster.Add(point);
                        if (cluster.Count > 3)
                        {
                            tooLarge = true;
                            break;
                        }

                        foreach (var neighbor in GetFourNeighbors(point))
                        {
                            if (neighbor.X < bounds.Left || neighbor.X >= bounds.Right || neighbor.Y < bounds.Top || neighbor.Y >= bounds.Bottom)
                                continue;

                            int nx = neighbor.X - bounds.Left;
                            int ny = neighbor.Y - bounds.Top;
                            if (visited[nx, ny])
                                continue;

                            if (DigWorldUtils.GetCell(digWorld, neighbor.X, neighbor.Y) != startCell)
                                continue;

                            visited[nx, ny] = true;
                            queue.Enqueue(neighbor);
                        }
                    }

                    if (tooLarge || cluster.Count == 0)
                        continue;

                    bool allLoose = true;
                    foreach (var point in cluster)
                    {
                        if (DigWorldUtils.GetCell(digWorld, point.X, point.Y + 1) != DigCellType.Empty)
                        {
                            allLoose = false;
                            break;
                        }

                        int support = CountSolidNeighbors(digWorld, point.X, point.Y, 1);
                        if (support > 4)
                        {
                            allLoose = false;
                            break;
                        }
                    }

                    if (!allLoose)
                        continue;

                    foreach (var point in cluster)
                    {
                        DigWorldUtils.SetCell(ref digWorld, point.X, point.Y, DigCellType.Empty);
                        changed = true;
                    }
                }
            }

            return changed;
        }

        private static IEnumerable<Point> GetFourNeighbors(Point point)
        {
            yield return new Point(point.X + 1, point.Y);
            yield return new Point(point.X - 1, point.Y);
            yield return new Point(point.X, point.Y + 1);
            yield return new Point(point.X, point.Y - 1);
        }

        private static int CountSolidNeighbors(DigWorldComponent digWorld, int x, int y, int radius)
        {
            int count = 0;
            for (int oy = -radius; oy <= radius; oy++)
            {
                for (int ox = -radius; ox <= radius; ox++)
                {
                    if (ox == 0 && oy == 0)
                        continue;

                    if (DigWorldUtils.GetCell(digWorld, x + ox, y + oy) != DigCellType.Empty)
                        count++;
                }
            }

            return count;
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

            Vector2 worldMouse = new Vector2(mouse.X, mouse.Y);
            foreach (var entity in world.Query<CameraComponent>())
            {
                var camera = world.GetComponent<CameraComponent>(entity);
                if (!camera.IsActive)
                    continue;

                worldMouse = (new Vector2(mouse.X, mouse.Y) / camera.Zoom) + camera.Position;
                break;
            }

            Vector2 delta = worldMouse - playerCenter;
            if (delta.LengthSquared() < 2f)
                return new Vector2(player.Facing * 0.55f, 0.83f);

            delta.Normalize();
            return delta;
        }

        private static bool MineCircle(ref DigWorldComponent digWorld, Vector2 center, int radius, ref DigPlayerComponent player, World world, List<Entity> batsToRemove, bool weakMode, Vector2 aimDirection)
        {
            int cx = (int)MathF.Round(center.X);
            int cy = (int)MathF.Round(center.Y);
            int radiusSq = radius * radius;
            int removedCount = 0;
            int oreCount = 0;
            DigImpactMaterial? impactMaterial = null;

            foreach (var entity in world.Query<DigResourceBarComponent, PositionComponent, ColliderComponent>())
            {
                var bar = world.GetComponent<DigResourceBarComponent>(entity);
                var pos = world.GetComponent<PositionComponent>(entity);
                var col = world.GetComponent<ColliderComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(pos, col);
                if (!bounds.Contains(cx, cy))
                    continue;

                bar.HitPoints -= weakMode ? 1 : 2;
                if (bar.HitPoints <= 0)
                {
                    bar.HitFlashTimer = 0.14f;
                    if (bar.Type == DigResourceBarType.Gold)
                    {
                        player.Gold += bar.GoldReward;
                        impactMaterial = DigImpactMaterial.BarGold;
                    }
                    else
                    {
                        player.Iron += bar.IronReward;
                        impactMaterial = DigImpactMaterial.BarIron;
                    }
                    world.RemoveEntity(entity);
                    DigFeedbackUtils.TriggerMiningImpact(world, center, aimDirection, impactMaterial.Value, 6, 2, weakMode);
                }
                else
                {
                    bar.HitFlashTimer = 0.14f;
                    world.AddComponent(entity, bar);
                    impactMaterial = bar.Type == DigResourceBarType.Gold ? DigImpactMaterial.BarGold : DigImpactMaterial.BarIron;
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
                    if (cell == DigCellType.Empty || cell == DigCellType.Bedrock)
                        continue;
                    if (weakMode && cell == DigCellType.Rock)
                        continue;

                    if (impactMaterial == null)
                    {
                        impactMaterial = cell switch
                        {
                            DigCellType.Rock => DigImpactMaterial.Rock,
                            DigCellType.Gold => DigImpactMaterial.Gold,
                            DigCellType.Iron => DigImpactMaterial.Iron,
                            _ => DigImpactMaterial.Dirt
                        };
                    }

                    if (cell == DigCellType.Gold)
                    {
                        player.Gold += 1;
                        oreCount++;
                    }
                    else if (cell == DigCellType.Iron)
                    {
                        player.Iron += 1;
                        oreCount++;
                    }

                    DigWorldUtils.SetCell(ref digWorld, x, y, DigCellType.Empty);
                    removedCount++;
                }
            }

            foreach (var bat in world.Query<DigBatComponent, PositionComponent, ColliderComponent>())
            {
                var batPos = world.GetComponent<PositionComponent>(bat);
                var batCollider = world.GetComponent<ColliderComponent>(bat);
                var batBounds = DigWorldUtils.GetBounds(batPos, batCollider);
                Vector2 batCenter = new Vector2(batBounds.Center.X, batBounds.Center.Y);
                if (Vector2.DistanceSquared(batCenter, center) <= (radius + 5) * (radius + 5))
                    batsToRemove.Add(bat);
            }

            if (removedCount > 0 && impactMaterial.HasValue)
                DigFeedbackUtils.TriggerMiningImpact(world, center, aimDirection, impactMaterial.Value, removedCount, oreCount, weakMode);

            return removedCount > 0;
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
                if (DigWorldUtils.CollidesWithTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
                {
                    bool stepped = false;
                    if (player.IsGrounded)
                    {
                        for (int i = 1; i <= player.StepHeight; i++)
                        {
                            position.Value.Y -= 1f;
                            if (!DigWorldUtils.CollidesWithTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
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
                if (DigWorldUtils.CollidesWithTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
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
                float progress = 1f - MathHelper.Clamp(player.SwingCooldown / 0.18f, 0f, 1f);
                if (progress < 0.35f)
                    anticipationOffset = MathHelper.Lerp(-3.5f, -1f, progress / 0.35f);
                else
                    anticipationOffset = MathHelper.Lerp(-1f, 4.5f, (progress - 0.35f) / 0.65f);
                anticipationSize = 1.2f + (MathF.Sin(progress * MathF.PI) * 0.18f);
            }
            else if (player.SelectedTool == DigToolType.Drill && player.DrillTimer > 0f)
            {
                float pulse = 1f - MathHelper.Clamp(player.DrillTimer / (player.HasDrillMod ? 0.038f : 0.05f), 0f, 1f);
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

        private static void Respawn(ref PositionComponent position, ref VelocityComponent velocity, ref DigPlayerComponent player, ref StatsComponent stats)
        {
            position.Value = player.Spawn;
            velocity.Value = Vector2.Zero;
            player.Remainder = Vector2.Zero;
            player.GrappleAttached = false;
            stats.Health = stats.MaxHealth;
            stats.IsDead = false;
            stats.IsInvulnerable = false;
        }
    }
}
