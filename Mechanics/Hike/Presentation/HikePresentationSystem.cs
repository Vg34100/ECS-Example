using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Camera.Systems;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    public class HikePresentationSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;
        private readonly CameraSystem _cameraSystem;
        private SpriteFont _font;
        private float _flashTimer = 0f;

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
            _flashTimer += 0.016f;
            Vector2 screenSize = new Vector2(
                _graphicsDevice.Viewport.Width > 0 ? _graphicsDevice.Viewport.Width : 1280,
                _graphicsDevice.Viewport.Height > 0 ? _graphicsDevice.Viewport.Height : 720
            );

            Matrix viewMatrix = _cameraSystem != null ? _cameraSystem.GetViewMatrix(world) : Matrix.Identity;

            // -------------------------------------------------------------------------
            // WORLD-SPACE RENDERING: Vector Pine Trees, Crystals, Campfire Ember Glow, Drop Shadows
            // -------------------------------------------------------------------------
            _spriteBatch.Begin(transformMatrix: viewMatrix, samplerState: SamplerState.PointClamp);

            // 1. Draw Decorative Vector Pine Trees in Foothills Valley
            VectorRenderHelper.DrawVectorPineTree(_spriteBatch, _pixel, new Vector2(-180, 680), new Color(34, 110, 70));
            VectorRenderHelper.DrawVectorPineTree(_spriteBatch, _pixel, new Vector2(-60, 680), new Color(38, 125, 78));
            VectorRenderHelper.DrawVectorPineTree(_spriteBatch, _pixel, new Vector2(340, 680), new Color(32, 105, 66));
            VectorRenderHelper.DrawVectorPineTree(_spriteBatch, _pixel, new Vector2(720, 680), new Color(38, 125, 78));

            // 2. Draw Decorative Glowing Vector Crystals inside West Gravity Cave
            VectorRenderHelper.DrawVectorCrystal(_spriteBatch, _pixel, new Vector2(-540, 180), new Color(180, 90, 255), 1.2f);
            VectorRenderHelper.DrawVectorCrystal(_spriteBatch, _pixel, new Vector2(-480, -180), new Color(200, 120, 255), 1.4f);
            VectorRenderHelper.DrawVectorCrystal(_spriteBatch, _pixel, new Vector2(-320, -160), new Color(160, 80, 240), 1.0f);

            // 3. Draw Campfire Warm Ambient Glow & Embers
            foreach (var fireEntity in world.Query<CampfireComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(fireEntity, out var firePos))
                    continue;

                float glowPulse = 1f + MathF.Sin(_flashTimer * 8f) * 0.15f;
                int glowRadius = (int)(90 * glowPulse);

                Rectangle glowRect = new Rectangle((int)firePos.Value.X - glowRadius / 2, (int)firePos.Value.Y - glowRadius / 2, glowRadius, glowRadius);
                _spriteBatch.Draw(_pixel, glowRect, new Color(255, 140, 40, 35));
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
                Color fillColor = isLowStamina && (MathF.Sin(_flashTimer * 16f) > 0f) ? new Color(255, 60, 70) : new Color(255, 215, 0);

                if (_font != null)
                {
                    _spriteBatch.DrawString(_font, "GOLDEN FEATHERS", new Vector2(startX, startY - 18), new Color(255, 230, 140), 0f, Vector2.Zero, 0.75f, SpriteEffects.None, 0f);
                }

                for (int i = 0; i < stamina.SegmentCount; i++)
                {
                    float segmentStart = i * stamina.StaminaPerSegment;
                    float fillRatio = MathHelper.Clamp((stamina.CurrentStamina - segmentStart) / stamina.StaminaPerSegment, 0f, 1f);

                    Rectangle featherRect = new Rectangle(startX + i * (featherWidth + spacing), startY + 8, featherWidth, featherHeight);

                    // Drop Shadow & Rounded Socket Background
                    VectorRenderHelper.DrawDropShadow(_spriteBatch, _pixel, featherRect, new Vector2(2, 2), new Color(0, 0, 0, 120));
                    VectorRenderHelper.DrawRoundedRectangle(_spriteBatch, _pixel, featherRect, new Color(35, 42, 55, 220), 4);

                    // Fill ratio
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
    }
}
