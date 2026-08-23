using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Dialogue.Components;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    public class HikePresentationSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly Texture2D _smoothCapsule;
        private readonly Texture2D _smoothCircle;
        private readonly GraphicsDevice _graphicsDevice;
        private readonly CameraSystem _cameraSystem;
        private SpriteFont _font;
        private float _animTimer = 0f;

        public HikePresentationSystem(GraphicsDevice graphicsDevice, SpriteFont font = null, CameraSystem cameraSystem = null)
        {
            _graphicsDevice = graphicsDevice;
            _cameraSystem = cameraSystem;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });

            // Generate high-fidelity SDF anti-aliased smooth textures
            _smoothCapsule = VectorTextureGenerator.CreateSmoothRoundedCapsule(graphicsDevice, 128, 128);
            _smoothCircle = VectorTextureGenerator.CreateSmoothCircle(graphicsDevice, 128);
            _font = font;
        }

        public void SetFont(SpriteFont font) => _font = font;

        public void Draw(World world)
        {
            _animTimer += 0.016f;
            Vector2 screenSize = new Vector2(
                _graphicsDevice.Viewport.Width > 0 ? _graphicsDevice.Viewport.Width : 1280,
                _graphicsDevice.Viewport.Height > 0 ? _graphicsDevice.Viewport.Height : 720
            );

            Matrix viewMatrix = _cameraSystem != null ? _cameraSystem.GetViewMatrix(world) : Matrix.Identity;

            // -------------------------------------------------------------------------
            // WORLD-SPACE RENDERING: Smooth Anti-Aliased Vector Primitives (LinearClamp)
            // -------------------------------------------------------------------------
            _spriteBatch.Begin(transformMatrix: viewMatrix, samplerState: SamplerState.LinearClamp);

            // 1. Draw Translucent Purple Inverted Gravity Zone Box with Glowing Border
            foreach (var zoneEntity in world.Query<GravityZoneComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(zoneEntity, out var zonePos) ||
                    !world.TryGetComponent<GravityZoneComponent>(zoneEntity, out var zone))
                    continue;

                Rectangle caveRect = new Rectangle(
                    (int)zonePos.Value.X + zone.ZoneArea.X,
                    (int)zonePos.Value.Y + zone.ZoneArea.Y,
                    zone.ZoneArea.Width,
                    zone.ZoneArea.Height
                );

                _spriteBatch.Draw(_pixel, caveRect, new Color(160, 80, 240, 55));

                int b = 3;
                _spriteBatch.Draw(_pixel, new Rectangle(caveRect.X, caveRect.Y, caveRect.Width, b), new Color(210, 120, 255));
                _spriteBatch.Draw(_pixel, new Rectangle(caveRect.X, caveRect.Bottom - b, caveRect.Width, b), new Color(210, 120, 255));
                _spriteBatch.Draw(_pixel, new Rectangle(caveRect.X, caveRect.Y, b, caveRect.Height), new Color(210, 120, 255));
                _spriteBatch.Draw(_pixel, new Rectangle(caveRect.Right - b, caveRect.Y, b, caveRect.Height), new Color(210, 120, 255));
            }

            // 2. Draw Smooth Anti-Aliased Platform Ledges with Cap Rims
            foreach (var platformEntity in world.Query<PlatformComponent, PositionComponent, ShapeComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(platformEntity, out var platPos) ||
                    !world.TryGetComponent<PlatformComponent>(platformEntity, out var plat) ||
                    !world.TryGetComponent<ShapeComponent>(platformEntity, out var shape))
                    continue;

                int w = (int)plat.Width;
                int h = (int)plat.Height;
                Rectangle platRect = new Rectangle((int)platPos.Value.X, (int)platPos.Value.Y, w, h);

                // Soft Smooth Drop Shadow
                VectorRenderHelper.DrawDropShadow(_spriteBatch, _pixel, platRect, new Vector2(4, 6), new Color(0, 0, 0, 110));

                // Smooth Anti-Aliased Beveled Platform
                _spriteBatch.Draw(_smoothCapsule, platRect, shape.Color);

                // Top Grass / Snow Cap Layer
                Color topCapColor = platPos.Value.Y < -600 ? new Color(240, 248, 255) : new Color(60, 180, 110);
                Rectangle capRect = new Rectangle((int)platPos.Value.X + 2, (int)platPos.Value.Y, w - 4, 5);
                _spriteBatch.Draw(_pixel, capRect, topCapColor);
            }

            // 3. Draw Smooth Anti-Aliased Crystals
            VectorRenderHelper.DrawVectorCrystal(_spriteBatch, _pixel, new Vector2(-540, 180), new Color(180, 90, 255), 1.2f);
            VectorRenderHelper.DrawVectorCrystal(_spriteBatch, _pixel, new Vector2(-480, -180), new Color(200, 120, 255), 1.4f);
            VectorRenderHelper.DrawVectorCrystal(_spriteBatch, _pixel, new Vector2(-320, -160), new Color(160, 80, 240), 1.0f);

            // 4. Draw Smooth Anti-Aliased Campfires (Glowing Circle Base & Warm Flame Triangle)
            foreach (var fireEntity in world.Query<CampfireComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(fireEntity, out var firePos))
                    continue;

                Vector2 pos = firePos.Value;

                // Soft Circle Ground Drop Shadow
                _spriteBatch.Draw(_smoothCircle, new Rectangle((int)pos.X - 16, (int)pos.Y + 12, 32, 10), new Color(0, 0, 0, 120));

                // Clean Anti-Aliased Flame Triangles
                DrawTriangle(_spriteBatch, _pixel, new Vector2(pos.X, pos.Y - 14), 22, 24, new Color(255, 90, 20));
                DrawTriangle(_spriteBatch, _pixel, new Vector2(pos.X, pos.Y - 10), 16, 18, new Color(255, 170, 30));
                DrawTriangle(_spriteBatch, _pixel, new Vector2(pos.X, pos.Y - 6), 10, 12, new Color(255, 230, 90));
            }

            // 5. Draw Smooth Anti-Aliased Tether Star Nodes (Glowing Smooth Circle Rings)
            foreach (var nodeEntity in world.Query<TetherNodeComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(nodeEntity, out var nodePos))
                    continue;

                Vector2 pos = nodePos.Value;

                // Soft Circle Ground Drop Shadow
                _spriteBatch.Draw(_smoothCircle, new Rectangle((int)pos.X - 16, (int)pos.Y + 18, 32, 12), new Color(0, 0, 0, 110));

                // Outer Smooth Glowing Vector Circle
                _spriteBatch.Draw(_smoothCircle, new Rectangle((int)pos.X - 18, (int)pos.Y - 18, 36, 36), new Color(80, 230, 255, 180));

                // Inner Core Diamond
                VectorRenderHelper.DrawVectorCrystal(_spriteBatch, _pixel, pos, new Color(220, 250, 255), 0.9f);
            }

            // 6. Draw Smooth Anti-Aliased NPC Avatars (High-Precision Smooth Capsules with Drop Shadows)
            foreach (var npcEntity in world.Query<DialogueComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(npcEntity, out var npcPos) ||
                    !world.TryGetComponent<DialogueComponent>(npcEntity, out var dComp))
                    continue;

                Vector2 pos = npcPos.Value;
                int npcW = 26;
                int npcH = 42;
                Rectangle npcBounds = new Rectangle((int)pos.X, (int)pos.Y, npcW, npcH);
                Color npcColor = dComp.SpeakerName.Contains("Ranger") ? new Color(255, 180, 50) : new Color(230, 100, 250);

                // Soft Ground Drop Shadow
                _spriteBatch.Draw(_smoothCircle, new Rectangle((int)pos.X - 4, (int)pos.Y + npcH - 6, npcW + 8, 12), new Color(0, 0, 0, 120));

                // High-Precision Smooth Rounded Vector Capsule
                _spriteBatch.Draw(_smoothCapsule, npcBounds, npcColor);

                // Core Vector Gem Indicator
                _spriteBatch.Draw(_smoothCircle, new Rectangle((int)pos.X + 7, (int)pos.Y + 10, 12, 12), Color.White * 0.9f);
            }

            // 7. Draw Smooth High-Fidelity Player Avatar (Smooth Rounded Vector Cylinder/Capsule)
            foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(playerEntity, out var pPos) ||
                    !world.TryGetComponent<VelocityComponent>(playerEntity, out var pVel))
                    continue;

                Vector2 pos = pPos.Value;
                int w = 26;
                int h = 36;
                Rectangle playerBounds = new Rectangle((int)pos.X, (int)pos.Y, w, h);

                // Soft Ground Drop Shadow
                _spriteBatch.Draw(_smoothCircle, new Rectangle((int)pos.X - 4, (int)pos.Y + h - 6, w + 8, 12), new Color(0, 0, 0, 130));

                // High-Precision Smooth Anti-Aliased Vector Cylinder/Capsule Avatar
                _spriteBatch.Draw(_smoothCapsule, playerBounds, new Color(65, 185, 255));

                // Core Inner Vector Gem Accent
                _spriteBatch.Draw(_smoothCircle, new Rectangle((int)pos.X + 6, (int)pos.Y + 8, 14, 14), new Color(230, 248, 255));
            }

            _spriteBatch.End();

            // -------------------------------------------------------------------------
            // SCREEN-SPACE UI RENDERING: Golden Feather HUD & Controls Panel
            // -------------------------------------------------------------------------
            _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);

            // 1. Draw Golden Feather Stamina HUD (Top-Left)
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
                    _spriteBatch.Draw(_smoothCapsule, featherRect, new Color(35, 42, 55, 220));

                    if (fillRatio > 0f)
                    {
                        int fillHeight = (int)(featherHeight * fillRatio);
                        Rectangle fillRect = new Rectangle(featherRect.X + 2, featherRect.Bottom - fillHeight - 2, featherWidth - 4, fillHeight);
                        _spriteBatch.Draw(_pixel, fillRect, fillColor);
                    }
                }
                break;
            }

            // 2. Draw Vector Controls Overlay (Top-Right Panel with Drop Shadow)
            if (_font != null)
            {
                string infoText = "CONTROLS:\n[A/D or Arrows] Move\n[SPACE] Jump / Feather Double-Jump / GLIDE\n[W/UP at Wall] CLIMB\n[SHIFT] Air-Dash\n[S/DOWN] Slope Surf\n[E] Aim & Pull ANGRY BIRDS SLINGSHOT / Talk\n[Q] Sonar Echo Pulse";
                Vector2 infoSize = _font.MeasureString(infoText) * 0.60f;

                Rectangle panelRect = new Rectangle((int)(screenSize.X - infoSize.X - 36), 16, (int)infoSize.X + 24, (int)infoSize.Y + 20);

                VectorRenderHelper.DrawDropShadow(_spriteBatch, _pixel, panelRect, new Vector2(3, 3), new Color(0, 0, 0, 140));
                _spriteBatch.Draw(_smoothCapsule, panelRect, new Color(20, 28, 44, 210));

                _spriteBatch.DrawString(_font, infoText, new Vector2(panelRect.X + 12, panelRect.Y + 10), new Color(180, 220, 255), 0f, Vector2.Zero, 0.60f, SpriteEffects.None, 0f);
            }

            _spriteBatch.End();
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
