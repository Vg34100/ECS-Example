using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public class ArenaInputSystem
    {
        private readonly Vector2 _screenCenter;

        public ArenaInputSystem(Vector2 screenSize)
        {
            _screenCenter = screenSize * 0.5f;
        }

        public void Update(World world)
        {
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            var mouse = Mouse.GetState();
            foreach (var entity in world.Query<InputComponent, ArenaAimComponent>())
            {
                var input = world.GetComponent<InputComponent>(entity);
                var aim = world.GetComponent<ArenaAimComponent>(entity);
                if (ArenaRunSystem.IsGameOver(world))
                {
                    input.Movement = Vector2.Zero;
                    world.AddComponent(entity, input);
                    continue;
                }
                Vector2 movement = Vector2.Zero;
                if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) movement.X -= 1f;
                if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) movement.X += 1f;
                if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up)) movement.Y -= 1f;
                if (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) movement.Y += 1f;
                if (gamePad.IsConnected && gamePad.ThumbSticks.Left.LengthSquared() > 0.04f)
                    movement = new Vector2(gamePad.ThumbSticks.Left.X, -gamePad.ThumbSticks.Left.Y);
                input.Movement = movement;

                Vector2 controllerAim = new Vector2(gamePad.ThumbSticks.Right.X, -gamePad.ThumbSticks.Right.Y);
                Vector2 mouseAim = new Vector2(mouse.X, mouse.Y) - _screenCenter;
                Vector2 nextAim = controllerAim.LengthSquared() > 0.08f ? controllerAim : mouseAim;
                if (nextAim.LengthSquared() > 36f)
                {
                    nextAim.Normalize();
                    aim.Direction = nextAim;
                    aim.HasAim = true;
                }
                world.AddComponent(entity, input);
                world.AddComponent(entity, aim);
            }
        }
    }

    public class ArenaRunSystem
    {
        private readonly Random _random = new(42042);
        private readonly Rectangle _arena;

        public ArenaRunSystem(Rectangle arena)
        {
            _arena = arena;
        }

        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                if (run.IsGameOver)
                    continue;
                run.ElapsedTime += deltaTime;
                run.SpawnTimer -= deltaTime;
                if (run.SpawnTimer <= 0f)
                {
                    SpawnEnemy(world, PickRole(run.ElapsedTime), FindPlayerPosition(world));
                    float intensity = MathHelper.Clamp(run.ElapsedTime / 180f, 0f, 1f);
                    run.SpawnTimer = MathHelper.Lerp(0.84f, 0.24f, intensity) + ((float)_random.NextDouble() * 0.12f);
                }
                run.Score = run.Kills * 100 + (int)(run.ElapsedTime * 8f);
                world.AddComponent(entity, run);
            }
        }

        public static bool IsGameOver(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
                return world.GetComponent<ArenaRunComponent>(entity).IsGameOver;
            return false;
        }

        private ArenaEnemyRole PickRole(float elapsed)
        {
            float roll = (float)_random.NextDouble();
            if (elapsed < 18f) return ArenaEnemyRole.Chaser;
            if (elapsed < 48f) return roll < 0.73f ? ArenaEnemyRole.Chaser : ArenaEnemyRole.Shooter;
            return roll < 0.50f ? ArenaEnemyRole.Chaser : roll < 0.78f ? ArenaEnemyRole.Shooter : ArenaEnemyRole.Tank;
        }

        private Vector2 FindPlayerPosition(World world)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
                return world.GetComponent<PositionComponent>(entity).Value;
            return new Vector2(_arena.Center.X, _arena.Center.Y);
        }

        private void SpawnEnemy(World world, ArenaEnemyRole role, Vector2 playerPosition)
        {
            const float safeDistance = 160f;
            Vector2 spawn;
            do
            {
                int edge = _random.Next(4);
                spawn = edge switch
                {
                    0 => new Vector2(_random.Next(_arena.Left + 16, _arena.Right - 16), _arena.Top + 12),
                    1 => new Vector2(_random.Next(_arena.Left + 16, _arena.Right - 16), _arena.Bottom - 12),
                    2 => new Vector2(_arena.Left + 12, _random.Next(_arena.Top + 16, _arena.Bottom - 16)),
                    _ => new Vector2(_arena.Right - 12, _random.Next(_arena.Top + 16, _arena.Bottom - 16))
                };
            } while (Vector2.DistanceSquared(spawn, playerPosition) < safeDistance * safeDistance);

            var enemy = world.CreateEntity();
            var (size, color, speed, health, range) = role switch
            {
                ArenaEnemyRole.Shooter => (new Vector2(12, 12), new Color(116, 171, 207), 46f, 4f, 165f),
                ArenaEnemyRole.Tank => (new Vector2(23, 23), new Color(183, 132, 99), 30f, 16f, 0f),
                _ => (new Vector2(14, 14), new Color(191, 107, 121), 62f, 3f, 0f)
            };
            world.AddComponent(enemy, new PositionComponent(spawn.X - size.X / 2f, spawn.Y - size.Y / 2f));
            world.AddComponent(enemy, new VelocityComponent());
            world.AddComponent(enemy, new ColliderComponent(new Rectangle(0, 0, (int)size.X, (int)size.Y), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(enemy, new StatsComponent(health, 1f, 0f, 1f));
            world.AddComponent(enemy, new ArenaEnemyComponent(role, speed, range));
            world.AddComponent(enemy, new ArenaVisualComponent(size, color, Color.Black));
        }
    }

    public class ArenaEnemySystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaRunSystem.IsGameOver(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerPosition)) return;
            foreach (var entity in world.Query<ArenaEnemyComponent, PositionComponent, VelocityComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                Vector2 toPlayer = playerPosition - GetCenter(world, entity, position.Value);
                float distance = toPlayer.Length();
                Vector2 direction = distance > 0.01f ? toPlayer / distance : Vector2.Zero;
                enemy.ContactCooldown = Math.Max(0f, enemy.ContactCooldown - deltaTime);
                enemy.ShotCooldown = Math.Max(0f, enemy.ShotCooldown - deltaTime);
                velocity.Value = direction * enemy.Speed;
                if (enemy.Role == ArenaEnemyRole.Shooter)
                {
                    if (distance < enemy.PreferredRange * 0.75f) velocity.Value = -direction * enemy.Speed;
                    if (distance < 260f && enemy.ShotCooldown <= 0f)
                    {
                        SpawnProjectile(world, GetCenter(world, entity, position.Value), direction, false, new Color(171, 119, 206), 1f, 180f, 0);
                        enemy.ShotCooldown = 1.35f;
                    }
                }
                world.AddComponent(entity, enemy);
                world.AddComponent(entity, velocity);
            }
        }

        private static bool TryGetPlayer(World world, out Entity player, out Vector2 position)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
            {
                player = entity;
                position = GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                return true;
            }
            player = null;
            position = Vector2.Zero;
            return false;
        }

        internal static Vector2 GetCenter(World world, Entity entity, Vector2 position)
        {
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                return position + new Vector2(collider.Bounds.Width, collider.Bounds.Height) * 0.5f;
            return position;
        }

        internal static void SpawnProjectile(World world, Vector2 center, Vector2 direction, bool playerOwned, Color color, float damage, float speed, int pierces)
        {
            if (direction.LengthSquared() < 0.001f) return;
            direction.Normalize();
            var projectile = world.CreateEntity();
            const int size = 5;
            world.AddComponent(projectile, new PositionComponent(center.X - size / 2f, center.Y - size / 2f));
            world.AddComponent(projectile, new VelocityComponent(direction.X * speed, direction.Y * speed));
            world.AddComponent(projectile, new ColliderComponent(new Rectangle(0, 0, size, size), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(projectile, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(size, size)));
            world.AddComponent(projectile, new ArenaProjectileComponent(playerOwned, damage, 1.7f, pierces, direction));
        }
    }

    public class ArenaWeaponSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaRunSystem.IsGameOver(world)) return;
            foreach (var entity in world.Query<ArenaWeaponComponent, ArenaAimComponent, PositionComponent>())
            {
                var weapon = world.GetComponent<ArenaWeaponComponent>(entity);
                var aim = world.GetComponent<ArenaAimComponent>(entity);
                weapon.FireCooldown = Math.Max(0f, weapon.FireCooldown - deltaTime);
                if (aim.HasAim && weapon.FireCooldown <= 0f)
                {
                    var center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    ArenaEnemySystem.SpawnProjectile(world, center, aim.Direction, true, Color.White, weapon.ProjectileDamage, weapon.ProjectileSpeed, weapon.PierceLevel);
                    if (weapon.SpreadLevel > 0)
                    {
                        float angle = 0.18f;
                        ArenaEnemySystem.SpawnProjectile(world, center, Rotate(aim.Direction, angle), true, new Color(208, 231, 244), weapon.ProjectileDamage * 0.75f, weapon.ProjectileSpeed, weapon.PierceLevel);
                        ArenaEnemySystem.SpawnProjectile(world, center, Rotate(aim.Direction, -angle), true, new Color(208, 231, 244), weapon.ProjectileDamage * 0.75f, weapon.ProjectileSpeed, weapon.PierceLevel);
                    }
                    weapon.FireCooldown = Math.Max(0.075f, weapon.FireInterval - weapon.FireRateLevel * 0.028f);
                    if (world.TryGetComponent<ArenaVisualComponent>(entity, out var visual))
                    {
                        visual.RecoilTimer = 0.10f;
                        world.AddComponent(entity, visual);
                    }
                }
                world.AddComponent(entity, weapon);
            }
        }

        private static Vector2 Rotate(Vector2 vector, float angle)
        {
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            return new Vector2(vector.X * cos - vector.Y * sin, vector.X * sin + vector.Y * cos);
        }
    }

    public class ArenaCombatSystem
    {
        private readonly StatsSystem _stats;

        public ArenaCombatSystem(StatsSystem stats)
        {
            _stats = stats;
        }

        public void Update(World world, float deltaTime)
        {
            if (ArenaRunSystem.IsGameOver(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerBounds)) return;
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent, ColliderComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                projectile.Lifetime -= deltaTime;
                if (projectile.Lifetime <= 0f)
                {
                    removals.Add(entity);
                    continue;
                }
                Rectangle bounds = Bounds(world, entity);
                if (projectile.IsPlayerOwned)
                {
                    foreach (var target in world.Query<ArenaEnemyComponent, StatsComponent, PositionComponent, ColliderComponent>())
                    {
                        if (!bounds.Intersects(Bounds(world, target))) continue;
                        _stats.ApplyDamage(world, target, projectile.Damage, player);
                        if (projectile.RemainingPierces-- <= 0) removals.Add(entity);
                        break;
                    }
                }
                else if (bounds.Intersects(playerBounds))
                {
                    _stats.ApplyDamage(world, player, projectile.Damage, entity);
                    removals.Add(entity);
                }
                world.AddComponent(entity, projectile);
            }

            foreach (var entity in world.Query<ArenaEnemyComponent, PositionComponent, ColliderComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (enemy.ContactCooldown > 0f || !playerBounds.Intersects(Bounds(world, entity))) continue;
                _stats.ApplyDamage(world, player, enemy.Role == ArenaEnemyRole.Tank ? 2f : 1f, entity);
                enemy.ContactCooldown = 0.7f;
                world.AddComponent(entity, enemy);
            }

            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent, PositionComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(entity);
                if (!stats.IsDead && stats.Health > 0f) continue;
                SpawnPickup(world, ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value), world.GetComponent<ArenaEnemyComponent>(entity).Role);
                removals.Add(entity);
                IncrementKills(world);
            }

            if (world.TryGetComponent<StatsComponent>(player, out var playerStats) && (playerStats.IsDead || playerStats.Health <= 0f))
                SetGameOver(world);
            foreach (var entity in removals)
                if (world.GetEntities().Contains(entity)) world.RemoveEntity(entity);
        }

        private static void SpawnPickup(World world, Vector2 position, ArenaEnemyRole role)
        {
            var pickup = world.CreateEntity();
            ArenaEnergyType type = (ArenaEnergyType)role;
            Color color = type switch
            {
                ArenaEnergyType.Shooter => new Color(116, 171, 207),
                ArenaEnergyType.Tank => new Color(183, 132, 99),
                _ => new Color(191, 107, 121)
            };
            world.AddComponent(pickup, new PositionComponent(position.X - 4, position.Y - 4));
            world.AddComponent(pickup, new ColliderComponent(new Rectangle(0, 0, 8, 8), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(pickup, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(8, 8)));
            world.AddComponent(pickup, new ArenaPickupComponent(type));
        }

        private static void IncrementKills(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                run.Kills++;
                world.AddComponent(entity, run);
                return;
            }
        }

        private static void SetGameOver(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                run.IsGameOver = true;
                world.AddComponent(entity, run);
            }
            foreach (var entity in world.Query<UIModalStateComponent>())
            {
                var modal = world.GetComponent<UIModalStateComponent>(entity);
                modal.IsOpen = true;
                world.AddComponent(entity, modal);
            }
        }

        private static bool TryGetPlayer(World world, out Entity player, out Rectangle bounds)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent, ColliderComponent>())
            {
                player = entity;
                bounds = Bounds(world, entity);
                return true;
            }
            player = null;
            bounds = Rectangle.Empty;
            return false;
        }

        private static Rectangle Bounds(World world, Entity entity)
        {
            var pos = world.GetComponent<PositionComponent>(entity);
            var collider = world.GetComponent<ColliderComponent>(entity);
            return new Rectangle((int)pos.Value.X + collider.Bounds.X, (int)pos.Value.Y + collider.Bounds.Y, collider.Bounds.Width, collider.Bounds.Height);
        }
    }

    public class ArenaPickupSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaRunSystem.IsGameOver(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerCenter)) return;
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaPickupComponent, PositionComponent>())
            {
                var pickup = world.GetComponent<ArenaPickupComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                Vector2 center = position.Value + new Vector2(4f, 4f);
                Vector2 toPlayer = playerCenter - center;
                float distance = toPlayer.Length();
                if (distance < pickup.MagnetRange && distance > 1f)
                {
                    position.Value += toPlayer / distance * pickup.MagnetSpeed * deltaTime;
                    world.AddComponent(entity, position);
                }
                if (distance < 13f)
                {
                    AddEnergy(world, player, pickup.Type);
                    removals.Add(entity);
                }
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }

        private static bool TryGetPlayer(World world, out Entity player, out Vector2 center)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
            {
                player = entity;
                center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                return true;
            }
            player = null;
            center = Vector2.Zero;
            return false;
        }

        private static void AddEnergy(World world, Entity player, ArenaEnergyType type)
        {
            if (!world.TryGetComponent<ArenaEvolutionComponent>(player, out var evolution) ||
                !world.TryGetComponent<ArenaWeaponComponent>(player, out var weapon)) return;
            switch (type)
            {
                case ArenaEnergyType.Chaser:
                    if (++evolution.ChaserEnergy % 5 == 0) { evolution.ChaserLevel++; weapon.FireRateLevel++; }
                    break;
                case ArenaEnergyType.Shooter:
                    if (++evolution.ShooterEnergy % 5 == 0) { evolution.ShooterLevel++; weapon.SpreadLevel = 1; }
                    break;
                case ArenaEnergyType.Tank:
                    if (++evolution.TankEnergy % 4 == 0) { evolution.TankLevel++; weapon.PierceLevel++; }
                    break;
            }
            world.AddComponent(player, evolution);
            world.AddComponent(player, weapon);
        }
    }

    public class ArenaVisualSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly CameraSystem _cameraSystem;
        private readonly Rectangle _arena;

        public ArenaVisualSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem, Rectangle arena)
        {
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _cameraSystem = cameraSystem;
            _arena = arena;
        }

        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaVisualComponent>())
            {
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                Vector2 target = visual.BaseSize;
                if (world.TryGetComponent<VelocityComponent>(entity, out var velocity) && velocity.Value.LengthSquared() > 16f)
                {
                    float stretch = MathHelper.Clamp(velocity.Value.Length() / 180f, 0f, 0.24f);
                    target = new Vector2(visual.BaseSize.X * (1f + stretch), visual.BaseSize.Y * (1f - stretch * 0.45f));
                }
                if (visual.RecoilTimer > 0f)
                {
                    visual.RecoilTimer = Math.Max(0f, visual.RecoilTimer - deltaTime);
                    target *= new Vector2(0.86f, 1.15f);
                }
                visual.DisplaySize = Vector2.Lerp(visual.DisplaySize, target, MathHelper.Clamp(deltaTime * 13f, 0f, 1f));
                world.AddComponent(entity, visual);
            }
        }

        public void Draw(World world)
        {
            _spriteBatch.Begin(transformMatrix: _cameraSystem.GetViewMatrix(world), samplerState: SamplerState.PointClamp);
            _spriteBatch.Draw(_pixel, _arena, new Color(20, 28, 40));
            foreach (var entity in world.Query<ArenaVisualComponent, PositionComponent>())
            {
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                var pos = world.GetComponent<PositionComponent>(entity).Value;
                int width = Math.Max(1, (int)visual.DisplaySize.X);
                int height = Math.Max(1, (int)visual.DisplaySize.Y);
                int outline = Math.Max(1, (int)visual.OutlineThickness);
                var outer = new Rectangle((int)(pos.X - outline), (int)(pos.Y - outline), width + outline * 2, height + outline * 2);
                _spriteBatch.Draw(_pixel, outer, visual.OutlineColor);
                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X, (int)pos.Y, width, height), visual.FillColor);
            }
            _spriteBatch.End();
        }
    }

    public class ArenaHudSystem
    {
        public void Update(World world)
        {
            ArenaRunComponent run = default;
            foreach (var entity in world.Query<ArenaRunComponent>()) { run = world.GetComponent<ArenaRunComponent>(entity); break; }
            foreach (var entity in world.Query<UITextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                if (text.Text.StartsWith("ARENA:"))
                    text.Text = run.IsGameOver ? $"RUN OVER  SCORE {run.Score}\n{run.Kills} KILLS  {run.ElapsedTime:0.0}s\nR / START TO RESTART" : $"ARENA: {run.Score}\nKILLS {run.Kills}   TIME {run.ElapsedTime:0.0}";
                world.AddComponent(entity, text);
            }
        }
    }

    public class ArenaRestartSystem
    {
        private readonly ECS_Base.Game1 _game;
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public ArenaRestartSystem(ECS_Base.Game1 game)
        {
            _game = game;
        }

        public void Update(World world)
        {
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            if (ArenaRunSystem.IsGameOver(world))
            {
                bool restart = (keyboard.IsKeyDown(Keys.R) && _previousKeyboard.IsKeyUp(Keys.R)) ||
                               (gamePad.IsConnected && gamePad.Buttons.Start == ButtonState.Pressed && _previousGamePad.Buttons.Start == ButtonState.Released);
                if (restart) _game.RequestRestart();
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }
    }
}
