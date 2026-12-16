using System;
using ECS_Base.Mechanics.Input;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Dialogue.Components;
using ECS_Base.Mechanics.Progression.Components;
using ECS_Base.Mechanics.Hike.Data;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    public class HikePresentationSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _spriteBatch?.Dispose();
            _roundedSquareMask?.Dispose();
            _diamondMask?.Dispose();
            _circleMask?.Dispose();
        }

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly Texture2D _roundedSquareMask;
        private readonly Texture2D _diamondMask;
        private readonly Texture2D _circleMask;
        private readonly GraphicsDevice _graphicsDevice;
        private readonly CameraSystem _cameraSystem;
        private readonly HikeMenuSystem _menuSystem;
        private SpriteFont _font;

        private KeyboardState _previousKeyboard;
        private float _animTimer = 0f;
        private readonly List<Particle> _particles = new List<Particle>();

        private class Particle
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public Color Color;
            public float Scale;
            public float Lifetime;
            public float MaxLifetime;
        }

        public HikePresentationSystem(GraphicsDevice graphicsDevice, SpriteFont font = null, CameraSystem cameraSystem = null)
        {
            _graphicsDevice = graphicsDevice;
            _cameraSystem = cameraSystem;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);

            _roundedSquareMask = CreateRoundedSquareMask(graphicsDevice, 128, 0.28f);
            _diamondMask = CreateDiamondMask(graphicsDevice, 128);
            _circleMask = CreateCircleMask(graphicsDevice, 128);
            _font = font;

            _menuSystem = new HikeMenuSystem(graphicsDevice, font);
        }

        public void SetFont(SpriteFont font)
        {
            _font = font;
            _menuSystem.SetFont(font);
        }

        public void SpawnDustPuff(Vector2 pos, int count = 6)
        {
            Random rand = new Random();
            for (int i = 0; i < count; i++)
            {
                float angle = (float)(rand.NextDouble() * Math.PI);
                float speed = (float)(rand.NextDouble() * 120 + 40);
                _particles.Add(new Particle
                {
                    Position = pos,
                    Velocity = new Vector2(MathF.Cos(angle) * speed, -MathF.Sin(angle) * speed * 0.5f),
                    Color = new Color(220, 235, 255, 180),
                    Scale = (float)(rand.NextDouble() * 8 + 4),
                    Lifetime = 0.35f,
                    MaxLifetime = 0.35f
                });
            }
        }

        public void Draw(World world)
        {
            var keyboard = InputDevices.Keyboard();
            bool escPressed = keyboard.IsKeyDown(Keys.Escape) && !_previousKeyboard.IsKeyDown(Keys.Escape);

            if (escPressed)
            {
                if (HikeGameState.CurrentMode == HikeGameMode.MainMenu)
                    HikeGameState.CurrentMode = HikeGameMode.HikeTestGym;
                else
                    HikeGameState.CurrentMode = HikeGameMode.MainMenu;
            }

            _previousKeyboard = keyboard;

            // Standalone Main Menu Scene rendering
            if (HikeGameState.CurrentMode == HikeGameMode.MainMenu)
            {
                _menuSystem.Update(world, 0.016f);
                _menuSystem.Draw();
                return;
            }

            _animTimer += 0.016f;
            Vector2 screenSize = new Vector2(
                _graphicsDevice.Viewport.Width > 0 ? _graphicsDevice.Viewport.Width : 1280,
                _graphicsDevice.Viewport.Height > 0 ? _graphicsDevice.Viewport.Height : 720
            );

            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                var p = _particles[i];
                p.Lifetime -= 0.016f;
                p.Position += p.Velocity * 0.016f;
                if (p.Lifetime <= 0f) _particles.RemoveAt(i);
            }

            Matrix viewMatrix = _cameraSystem != null ? _cameraSystem.GetViewMatrix(world) : Matrix.Identity;

            _spriteBatch.Begin(transformMatrix: viewMatrix, blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);

            // 1. Floating Text Signs
            foreach (var signEntity in world.Query<FloatingTextComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(signEntity, out var signPos) &&
                    world.TryGetComponent<FloatingTextComponent>(signEntity, out var sign) && _font != null)
                {
                    _spriteBatch.DrawString(_font, sign.Text, signPos.Value + new Vector2(2, 2), Color.Black * 0.7f, 0f, Vector2.Zero, sign.Scale, SpriteEffects.None, 0f);
                    _spriteBatch.DrawString(_font, sign.Text, signPos.Value, sign.TextColor, 0f, Vector2.Zero, sign.Scale, SpriteEffects.None, 0f);
                }
            }

            // 2. Translucent Purple Inverted Gravity Cavern Box
            foreach (var zoneEntity in world.Query<GravityZoneComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(zoneEntity, out var zonePos) &&
                    world.TryGetComponent<GravityZoneComponent>(zoneEntity, out var zone))
                {
                    Rectangle caveRect = new Rectangle((int)zonePos.Value.X, (int)zonePos.Value.Y, zone.ZoneArea.Width, zone.ZoneArea.Height);

                    _spriteBatch.Draw(_pixel, caveRect, new Color(160, 80, 240, 55));
                    int b = 3;
                    _spriteBatch.Draw(_pixel, new Rectangle(caveRect.X, caveRect.Y, caveRect.Width, b), new Color(210, 120, 255));
                    _spriteBatch.Draw(_pixel, new Rectangle(caveRect.X, caveRect.Bottom - b, caveRect.Width, b), new Color(210, 120, 255));
                    _spriteBatch.Draw(_pixel, new Rectangle(caveRect.X, caveRect.Y, b, caveRect.Height), new Color(210, 120, 255));
                    _spriteBatch.Draw(_pixel, new Rectangle(caveRect.Right - b, caveRect.Y, b, caveRect.Height), new Color(210, 120, 255));
                }
            }

            // 3. Vector Slope Ramps
            foreach (var slopeEntity in world.Query<VectorSlopeComponent>())
            {
                if (world.TryGetComponent<VectorSlopeComponent>(slopeEntity, out var slope))
                {
                    Vector2 pA = slope.PointA;
                    Vector2 pB = slope.PointB;
                    float distance = Vector2.Distance(pA, pB);
                    float angle = MathF.Atan2(pB.Y - pA.Y, pB.X - pA.X);

                    _spriteBatch.Draw(_pixel, pA, null, slope.SlopeColor, angle, Vector2.Zero, new Vector2(distance, 24f), SpriteEffects.None, 0f);
                    _spriteBatch.Draw(_pixel, pA, null, new Color(90, 220, 140), angle, Vector2.Zero, new Vector2(distance, 4f), SpriteEffects.None, 0f);
                }
            }

            // 4. Slingshot Tether Nodes (Glowing Cyan Star Nodes!)
            foreach (var nodeEntity in world.Query<TetherNodeComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(nodeEntity, out var nodePos))
                {
                    Vector2 pos = nodePos.Value;
                    _spriteBatch.Draw(_circleMask, new Rectangle((int)pos.X - 16, (int)pos.Y + 18, 32, 12), new Color(0, 0, 0, 110));
                    _spriteBatch.Draw(_circleMask, new Rectangle((int)pos.X - 22, (int)pos.Y - 22, 44, 44), new Color(80, 230, 255, 180));
                    _spriteBatch.Draw(_diamondMask, new Rectangle((int)pos.X - 12, (int)pos.Y - 12, 24, 24), new Color(220, 250, 255));
                }
            }

            // 5. Floating Water Orbs
            foreach (var orbEntity in world.Query<WaterOrbComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(orbEntity, out var oPos) &&
                    world.TryGetComponent<WaterOrbComponent>(orbEntity, out var orb))
                {
                    int diameter = (int)(orb.Radius * 2);
                    Rectangle orbRect = new Rectangle((int)(oPos.Value.X - orb.Radius), (int)(oPos.Value.Y - orb.Radius), diameter, diameter);

                    _spriteBatch.Draw(_circleMask, orbRect, new Color(80, 180, 255, 130));
                    _spriteBatch.Draw(_circleMask, new Rectangle(orbRect.X + 4, orbRect.Y + 4, orbRect.Width - 8, orbRect.Height - 8), new Color(150, 220, 255, 90));
                }
            }

            // 6. Golden Feathers
            foreach (var featherEntity in world.Query<CollectibleComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(featherEntity, out var fPos))
                {
                    Vector2 pos = fPos.Value;
                    float floatOffset = MathF.Sin(_animTimer * 4f) * 4f;
                    Vector2 drawPos = new Vector2(pos.X, pos.Y + floatOffset);

                    _spriteBatch.Draw(_circleMask, new Rectangle((int)drawPos.X - 4, (int)drawPos.Y + 20, 24, 10), new Color(0, 0, 0, 110));
                    _spriteBatch.Draw(_circleMask, new Rectangle((int)drawPos.X - 6, (int)drawPos.Y - 6, 28, 34), new Color(255, 220, 50, 140));
                    _spriteBatch.Draw(_roundedSquareMask, new Rectangle((int)drawPos.X, (int)drawPos.Y, 16, 24), new Color(255, 215, 0));
                    _spriteBatch.Draw(_diamondMask, new Rectangle((int)drawPos.X + 3, (int)drawPos.Y + 5, 10, 14), Color.White * 0.95f);
                }
            }

            // 7. Destructible Crates (ONLY RENDER IF NOT DESTROYED!)
            foreach (var crateEntity in world.Query<DestructibleComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(crateEntity, out var cPos) &&
                    world.TryGetComponent<DestructibleComponent>(crateEntity, out var crate) && !crate.IsDestroyed)
                {
                    Rectangle cRect = new Rectangle((int)cPos.Value.X, (int)cPos.Value.Y, 48, 48);
                    _spriteBatch.Draw(_roundedSquareMask, cRect, crate.Color);
                    _spriteBatch.Draw(_pixel, new Rectangle(cRect.X + 4, cRect.Y + 4, 40, 4), Color.White * 0.4f);
                }
            }

            // 8. Crumbling Platforms (ONLY RENDER IF NOT CRUMBLED!)
            foreach (var crumbleEntity in world.Query<CrumblingPlatformComponent, PositionComponent, PlatformComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(crumbleEntity, out var cPos) &&
                    world.TryGetComponent<CrumblingPlatformComponent>(crumbleEntity, out var crumble) &&
                    world.TryGetComponent<PlatformComponent>(crumbleEntity, out var plat) && !crumble.IsCrumbled)
                {
                    Rectangle cRect = new Rectangle((int)cPos.Value.X, (int)cPos.Value.Y, (int)plat.Width, (int)plat.Height);
                    Color cColor = crumble.IsSteppedOn ? (MathF.Sin(_animTimer * 24f) > 0f ? Color.Red : Color.Orange) : new Color(240, 210, 80);

                    _spriteBatch.Draw(_roundedSquareMask, cRect, cColor);
                }
            }

            // 9. Phase Platforms (SHOW SOLID CYAN WHEN SOLID, 20% ALPHA GHOST WHEN NON-SOLID!)
            foreach (var phaseEntity in world.Query<PhasePlatformComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(phaseEntity, out var pPos) &&
                    world.TryGetComponent<PhasePlatformComponent>(phaseEntity, out var phase))
                {
                    Rectangle pRect = new Rectangle((int)pPos.Value.X, (int)pPos.Value.Y, phase.Width, phase.Height);
                    Color pColor = phase.IsSolid ? new Color(80, 230, 255) : new Color(80, 230, 255, 45);

                    _spriteBatch.Draw(_roundedSquareMask, pRect, pColor);
                }
            }

            // 10. Pushable Blocks & Weight Switches
            foreach (var blockEntity in world.Query<PushableBlockComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(blockEntity, out var bPos) &&
                    world.TryGetComponent<PushableBlockComponent>(blockEntity, out var block))
                {
                    Rectangle bRect = new Rectangle((int)bPos.Value.X, (int)bPos.Value.Y, block.Width, block.Height);
                    _spriteBatch.Draw(_roundedSquareMask, bRect, block.Color);
                }
            }

            foreach (var switchEntity in world.Query<WeightSwitchComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(switchEntity, out var sPos) &&
                    world.TryGetComponent<WeightSwitchComponent>(switchEntity, out var wSwitch))
                {
                    Rectangle sRect = new Rectangle((int)sPos.Value.X, (int)sPos.Value.Y, wSwitch.Width, wSwitch.Height);
                    Color sColor = wSwitch.IsActivated ? new Color(100, 255, 120) : new Color(220, 80, 90);
                    _spriteBatch.Draw(_pixel, sRect, sColor);
                }
            }

            // 11. Falling Stalactites
            foreach (var stEntity in world.Query<StalactiteHazardComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(stEntity, out var stPos) &&
                    world.TryGetComponent<StalactiteHazardComponent>(stEntity, out var st) && !st.HasFallen)
                {
                    DrawTriangle(_spriteBatch, _pixel, stPos.Value, 28, 48, new Color(180, 200, 230));
                }
            }

            // 12. Breakable Shortcut Walls
            foreach (var wallEntity in world.Query<BreakableWallComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(wallEntity, out var wPos) &&
                    world.TryGetComponent<BreakableWallComponent>(wallEntity, out var wall) && !wall.IsBroken)
                {
                    Rectangle wRect = new Rectangle((int)wPos.Value.X, (int)wPos.Value.Y, wall.Width, wall.Height);
                    _spriteBatch.Draw(_roundedSquareMask, wRect, wall.Color);
                    _spriteBatch.Draw(_pixel, new Rectangle(wRect.X + 4, wRect.Y + 20, wRect.Width - 8, 4), Color.Black * 0.4f);
                }
            }

            // 13. Generic Platforms (EXCLUDE ALL SPECIALIZED INTERACTIVE PLATFORMS!)
            foreach (var platformEntity in world.Query<PlatformComponent, PositionComponent, ShapeComponent>())
            {
                if (world.HasComponent<DestructibleComponent>(platformEntity) ||
                    world.HasComponent<CrumblingPlatformComponent>(platformEntity) ||
                    world.HasComponent<PhasePlatformComponent>(platformEntity) ||
                    world.HasComponent<BreakableWallComponent>(platformEntity) ||
                    world.HasComponent<PushableBlockComponent>(platformEntity))
                {
                    continue; // Handled by specialized rendering loops above!
                }

                if (world.TryGetComponent<PositionComponent>(platformEntity, out var platPos) &&
                    world.TryGetComponent<PlatformComponent>(platformEntity, out var plat) &&
                    world.TryGetComponent<ShapeComponent>(platformEntity, out var shape))
                {
                    int w = (int)plat.Width;
                    int h = (int)plat.Height;
                    Rectangle platRect = new Rectangle((int)platPos.Value.X, (int)platPos.Value.Y, w, h);

                    VectorRenderHelper.DrawDropShadow(_spriteBatch, _pixel, platRect, new Vector2(4, 6), new Color(0, 0, 0, 110));
                    _spriteBatch.Draw(_roundedSquareMask, platRect, shape.Color);

                    // If Ice Platform (Sector 9), draw glowing white/cyan ice top cap!
                    Color topCapColor = world.HasComponent<IcePlatformComponent>(platformEntity)
                        ? new Color(180, 240, 255)
                        : (platPos.Value.Y < -600 ? new Color(240, 248, 255) : new Color(60, 180, 110));

                    _spriteBatch.Draw(_pixel, new Rectangle((int)platPos.Value.X + 2, (int)platPos.Value.Y, w - 4, 5), topCapColor);
                }
            }

            // 14. Particles
            foreach (var p in _particles)
            {
                float alpha = p.Lifetime / p.MaxLifetime;
                _spriteBatch.Draw(_circleMask, new Rectangle((int)p.Position.X, (int)p.Position.Y, (int)p.Scale, (int)p.Scale), p.Color * alpha);
            }

            // 15. Vector Player Avatar
            foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, VelocityComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(playerEntity, out var pPos) &&
                    world.TryGetComponent<VelocityComponent>(playerEntity, out var pVel))
                {
                    Vector2 pos = pPos.Value;
                    Vector2 vel = pVel.Value;
                    float speed = vel.Length();

                    float stretch = MathHelper.Clamp(speed / 380f, 0f, 0.40f);
                    float widthScale = 1f;
                    float heightScale = 1f;

                    if (MathF.Abs(vel.Y) > MathF.Abs(vel.X))
                    {
                        widthScale = 1f - stretch * 0.40f;
                        heightScale = 1f + stretch * 0.70f;
                    }
                    else
                    {
                        widthScale = 1f + stretch * 0.60f;
                        heightScale = 1f - stretch * 0.35f;
                    }

                    int baseW = 26;
                    int baseH = 34;
                    int drawW = (int)(baseW * widthScale);
                    int drawH = (int)(baseH * heightScale);

                    Vector2 drawPos = new Vector2(pos.X + (baseW - drawW) / 2f, pos.Y + (baseH - drawH) / 2f);
                    float tiltAngle = vel.X * 0.0012f;

                    _spriteBatch.Draw(_circleMask, new Rectangle((int)pos.X - 4, (int)pos.Y + baseH - 4, baseW + 8, 12), new Color(0, 0, 0, 130));

                    Vector2 origin = new Vector2(_roundedSquareMask.Width / 2f, _roundedSquareMask.Height / 2f);
                    Vector2 centerPos = new Vector2(drawPos.X + drawW / 2f, drawPos.Y + drawH / 2f);

                    _spriteBatch.Draw(
                        _roundedSquareMask,
                        centerPos,
                        null,
                        new Color(65, 185, 255),
                        tiltAngle,
                        origin,
                        new Vector2((float)drawW / _roundedSquareMask.Width, (float)drawH / _roundedSquareMask.Height),
                        SpriteEffects.None,
                        0f
                    );

                    _spriteBatch.Draw(
                        _diamondMask,
                        centerPos,
                        null,
                        new Color(230, 248, 255),
                        tiltAngle,
                        new Vector2(_diamondMask.Width / 2f, _diamondMask.Height / 2f),
                        new Vector2(16f / _diamondMask.Width, 16f / _diamondMask.Height),
                        SpriteEffects.None,
                        0f
                    );
                }
            }

            _spriteBatch.End();

            // -------------------------------------------------------------------------
            // SCREEN-SPACE UI RENDERING
            // -------------------------------------------------------------------------
            _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);

            // Golden Feather Stamina HUD
            foreach (var entity in world.Query<StaminaComponent>())
            {
                if (!world.TryGetComponent<StaminaComponent>(entity, out var stamina))
                    continue;

                int startX = 24;
                int startY = 24;
                int featherWidth = 20;
                int featherHeight = 30;
                int spacing = 10;

                bool isLowStamina = stamina.CurrentStamina < 0.25f;
                Color fillColor = isLowStamina && (MathF.Sin(_animTimer * 16f) > 0f) ? new Color(255, 60, 70) : new Color(255, 215, 0);

                if (_font != null)
                {
                    _spriteBatch.DrawString(_font, "GOLDEN FEATHERS", new Vector2(startX, startY - 18), new Color(255, 230, 140), 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
                }

                for (int i = 0; i < stamina.SegmentCount; i++)
                {
                    float segmentStart = i * stamina.StaminaPerSegment;
                    float fillRatio = MathHelper.Clamp((stamina.CurrentStamina - segmentStart) / stamina.StaminaPerSegment, 0f, 1f);

                    Rectangle featherRect = new Rectangle(startX + i * (featherWidth + spacing), startY + 8, featherWidth, featherHeight);

                    VectorRenderHelper.DrawDropShadow(_spriteBatch, _pixel, featherRect, new Vector2(2, 2), new Color(0, 0, 0, 120));
                    _spriteBatch.Draw(_roundedSquareMask, featherRect, new Color(35, 42, 55, 220));

                    if (fillRatio > 0f)
                    {
                        int fillHeight = (int)(featherHeight * fillRatio);
                        Rectangle fillRect = new Rectangle(featherRect.X + 2, featherRect.Bottom - fillHeight - 2, featherWidth - 4, fillHeight);
                        _spriteBatch.Draw(_pixel, fillRect, fillColor);
                    }
                }
                break;
            }

            // Controls Panel
            if (_font != null)
            {
                string infoText = "CONTROLS:\n[A/D or Arrows] Move  |  [SPACE] Jump / Feather Double-Jump / GLIDE\n[W/UP] Wall Climb / Peek  |  [S/DOWN Air] Ground-Pound Slam / Peak Look\n[S/DOWN Slope] Surf & Ramp Launch  |  [SHIFT] Air-Dash\n[E] Aim & Pull ANGRY BIRDS SLINGSHOT  |  [Q] Sonar Echo Pulse  |  [ESC] Main Menu";
                Vector2 infoSize = _font.MeasureString(infoText) * 0.55f;

                Rectangle panelRect = new Rectangle((int)(screenSize.X - infoSize.X - 36), 16, (int)infoSize.X + 24, (int)infoSize.Y + 20);

                VectorRenderHelper.DrawDropShadow(_spriteBatch, _pixel, panelRect, new Vector2(3, 3), new Color(0, 0, 0, 140));
                _spriteBatch.Draw(_roundedSquareMask, panelRect, new Color(20, 28, 44, 210));

                _spriteBatch.DrawString(_font, infoText, new Vector2(panelRect.X + 12, panelRect.Y + 10), new Color(180, 220, 255), 0f, Vector2.Zero, 0.55f, SpriteEffects.None, 0f);
            }

            _spriteBatch.End();
        }

        private Texture2D CreateRoundedSquareMask(GraphicsDevice device, int size, float cornerRadiusRatio)
        {
            Texture2D tex = new Texture2D(device, size, size);
            Color[] data = new Color[size * size];

            float radius = size * cornerRadiusRatio;
            float minX = radius;
            float maxX = size - radius;
            float minY = radius;
            float maxY = size - radius;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;

                    float cx = MathHelper.Clamp(px, minX, maxX);
                    float cy = MathHelper.Clamp(py, minY, maxY);

                    float dist = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                    float alpha = MathHelper.Clamp((radius - dist) + 0.5f, 0f, 1f);

                    data[y * size + x] = Color.White * alpha;
                }
            }

            tex.SetData(data);
            return tex;
        }

        private Texture2D CreateDiamondMask(GraphicsDevice device, int size)
        {
            Texture2D tex = new Texture2D(device, size, size);
            Color[] data = new Color[size * size];

            float center = size * 0.5f;
            float radius = size * 0.45f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = MathF.Abs(x + 0.5f - center);
                    float dy = MathF.Abs(y + 0.5f - center);
                    float d = dx + dy;
                    float alpha = MathHelper.Clamp((radius - d) + 0.5f, 0f, 1f);

                    data[y * size + x] = Color.White * alpha;
                }
            }

            tex.SetData(data);
            return tex;
        }

        private Texture2D CreateCircleMask(GraphicsDevice device, int size)
        {
            Texture2D tex = new Texture2D(device, size, size);
            Color[] data = new Color[size * size];

            float center = size * 0.5f;
            float radius = size * 0.45f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(center, center));
                    float alpha = MathHelper.Clamp((radius - d) + 0.5f, 0f, 1f);

                    data[y * size + x] = Color.White * alpha;
                }
            }

            tex.SetData(data);
            return tex;
        }

        private void DrawTriangle(SpriteBatch spriteBatch, Texture2D pixel, Vector2 topApex, int baseWidth, int height, Color color)
        {
            int steps = height;
            for (int y = 0; y < steps; y++)
            {
                float t = (float)y / steps;
                int currentWidth = (int)(baseWidth * t);
                int x = (int)(topApex.X - currentWidth / 2f);
                spriteBatch.Draw(pixel, new Rectangle(x, (int)topApex.Y + y, currentWidth, 1), color);
            }
        }
    }
}
