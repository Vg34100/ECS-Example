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
            // WORLD-SPACE RENDERING: Vector World Models, Drop Shadows, Beveled Platforms & Entities
            // -------------------------------------------------------------------------
            _spriteBatch.Begin(transformMatrix: viewMatrix, samplerState: SamplerState.PointClamp);

            // 1. Draw Platform Drop Shadows & Beveled Rock Ledges with Grass/Snow Rims
            foreach (var platformEntity in world.Query<PlatformComponent, PositionComponent, ShapeComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(platformEntity, out var platPos) ||
                    !world.TryGetComponent<PlatformComponent>(platformEntity, out var plat) ||
                    !world.TryGetComponent<ShapeComponent>(platformEntity, out var shape))
                    continue;

                int w = (int)plat.Width;
                int h = (int)plat.Height;
                Rectangle platRect = new Rectangle((int)platPos.Value.X, (int)platPos.Value.Y, w, h);

                // Platform Drop Shadow
                VectorRenderHelper.DrawDropShadow(_spriteBatch, _pixel, platRect, new Vector2(4, 6), new Color(0, 0, 0, 110));

                // Rounded Beveled Rock Body
                VectorRenderHelper.DrawRoundedRectangle(_spriteBatch, _pixel, platRect, shape.Color, 4);

                // Top Grass / Snow Cap Layer
                Color topCapColor = platPos.Value.Y < -600 ? new Color(240, 248, 255) : new Color(60, 180, 110);
                Rectangle capRect = new Rectangle((int)platPos.Value.X, (int)platPos.Value.Y, w, 5);
                _spriteBatch.Draw(_pixel, capRect, topCapColor);
            }

            // 2. Draw Decorative Vector Trees & Crystals
            VectorRenderHelper.DrawVectorPineTree(_spriteBatch, _pixel, new Vector2(-180, 680), new Color(34, 110, 70));
            VectorRenderHelper.DrawVectorPineTree(_spriteBatch, _pixel, new Vector2(-60, 680), new Color(38, 125, 78));
            VectorRenderHelper.DrawVectorPineTree(_spriteBatch, _pixel, new Vector2(340, 680), new Color(32, 105, 66));
            VectorRenderHelper.DrawVectorPineTree(_spriteBatch, _pixel, new Vector2(720, 680), new Color(38, 125, 78));

            VectorRenderHelper.DrawVectorCrystal(_spriteBatch, _pixel, new Vector2(-540, 180), new Color(180, 90, 255), 1.2f);
            VectorRenderHelper.DrawVectorCrystal(_spriteBatch, _pixel, new Vector2(-480, -180), new Color(200, 120, 255), 1.4f);
            VectorRenderHelper.DrawVectorCrystal(_spriteBatch, _pixel, new Vector2(-320, -160), new Color(160, 80, 240), 1.0f);

            // 3. Draw Stylized Campfires (Detailed Vector Logs & Warm Flame Triangles - NO pulsating aura)
            foreach (var fireEntity in world.Query<CampfireComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(fireEntity, out var firePos))
                    continue;

                Vector2 pos = firePos.Value;

                // Campfire Ground Drop Shadow
                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X - 16, (int)pos.Y + 18, 32, 6), new Color(0, 0, 0, 120));

                // Crossed Wooden Logs
                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X - 14, (int)pos.Y + 12, 28, 6), new Color(110, 70, 45));
                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X - 10, (int)pos.Y + 8, 20, 6), new Color(90, 55, 35));

                // Vector Flames (3 overlapping warm triangles)
                DrawTriangle(_spriteBatch, _pixel, new Vector2(pos.X, pos.Y - 12), 20, 22, new Color(255, 90, 20));
                DrawTriangle(_spriteBatch, _pixel, new Vector2(pos.X, pos.Y - 8), 14, 16, new Color(255, 170, 30));
                DrawTriangle(_spriteBatch, _pixel, new Vector2(pos.X, pos.Y - 4), 8, 10, new Color(255, 230, 90));
            }

            // 4. Draw Tether Star Nodes (Multi-Ring Glowing Vector Stars with Drop Shadows)
            foreach (var nodeEntity in world.Query<TetherNodeComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(nodeEntity, out var nodePos))
                    continue;

                Vector2 pos = nodePos.Value;

                // Ground Drop Shadow
                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X - 12, (int)pos.Y + 22, 24, 6), new Color(0, 0, 0, 100));

                // Outer Glowing Ring & Core Diamond
                VectorRenderHelper.DrawVectorCrystal(_spriteBatch, _pixel, pos, new Color(100, 240, 255), 1.1f);
                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X - 6, (int)pos.Y - 6, 12, 12), new Color(220, 250, 255));
            }

            // 5. Draw NPC Vector Character Models (Ranger with Hat, Pippin Bird)
            foreach (var npcEntity in world.Query<DialogueComponent, PositionComponent, ShapeComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(npcEntity, out var npcPos) ||
                    !world.TryGetComponent<ShapeComponent>(npcEntity, out var npcShape))
                    continue;

                Vector2 pos = npcPos.Value;
                Rectangle npcBounds = new Rectangle((int)pos.X, (int)pos.Y, (int)npcShape.Size.X, (int)npcShape.Size.Y);

                // NPC Drop Shadow
                VectorRenderHelper.DrawDropShadow(_spriteBatch, _pixel, npcBounds, new Vector2(2, 4), new Color(0, 0, 0, 120));

                // NPC Body (Rounded Vector Shape)
                VectorRenderHelper.DrawRoundedRectangle(_spriteBatch, _pixel, npcBounds, npcShape.Color, 5);

                // Eye dot & hat/beak glyphs
                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X + 6, (int)pos.Y + 8, 4, 4), Color.White);
                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X + 8, (int)pos.Y + 8, 2, 2), Color.Black);

                if (world.TryGetComponent<DialogueComponent>(npcEntity, out var dComp) && dComp.SpeakerName.Contains("Ranger"))
                {
                    // Ranger Hat Brim
                    _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X - 4, (int)pos.Y + 4, (int)npcShape.Size.X + 8, 4), new Color(140, 90, 40));
                }
            }

            // 6. Draw Player Bird Hiker Avatar Model
            foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, ShapeComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(playerEntity, out var pPos) ||
                    !world.TryGetComponent<ShapeComponent>(playerEntity, out var pShape) ||
                    !world.TryGetComponent<VelocityComponent>(playerEntity, out var pVel))
                    continue;

                Vector2 pos = pPos.Value;
                int w = (int)pShape.Size.X;
                int h = (int)pShape.Size.Y;
                Rectangle playerBounds = new Rectangle((int)pos.X, (int)pos.Y, w, h);

                // Ground Drop Shadow
                VectorRenderHelper.DrawDropShadow(_spriteBatch, _pixel, playerBounds, new Vector2(3, 5), new Color(0, 0, 0, 130));

                // Bird Body (Stylized Cyan Blue Bird Hiker with Rounded Edges)
                VectorRenderHelper.DrawRoundedRectangle(_spriteBatch, _pixel, playerBounds, new Color(75, 175, 255), 6);

                // Yellow Beak Glyph
                int facingRight = pVel.Value.X >= 0 ? 1 : -1;
                int beakX = facingRight > 0 ? (int)pos.X + w - 2 : (int)pos.X - 6;
                DrawTriangle(_spriteBatch, _pixel, new Vector2(beakX + 4, (int)pos.Y + 10), 8, 8, new Color(255, 210, 40));

                // White Eye & Black Pupil
                int eyeX = facingRight > 0 ? (int)pos.X + w - 8 : (int)pos.X + 4;
                _spriteBatch.Draw(_pixel, new Rectangle(eyeX, (int)pos.Y + 6, 5, 5), Color.White);
                _spriteBatch.Draw(_pixel, new Rectangle(eyeX + (facingRight > 0 ? 2 : 1), (int)pos.Y + 7, 2, 2), Color.Black);

                // Wing Accent Panel
                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.X + 4, (int)pos.Y + 16, 12, 10), new Color(50, 140, 220));
            }

            _spriteBatch.End();

            // -------------------------------------------------------------------------
            // SCREEN-SPACE UI RENDERING: Golden Feather HUD & Controls Panel
            // -------------------------------------------------------------------------
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);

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
                    VectorRenderHelper.DrawRoundedRectangle(_spriteBatch, _pixel, featherRect, new Color(35, 42, 55, 220), 4);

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
                VectorRenderHelper.DrawRoundedRectangle(_spriteBatch, _pixel, panelRect, new Color(20, 28, 44, 210), 6);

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
