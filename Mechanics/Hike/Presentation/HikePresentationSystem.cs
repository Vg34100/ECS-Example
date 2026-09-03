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
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    public class HikePresentationSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly Texture2D _roundedSquareMask;
        private readonly Texture2D _diamondMask;
        private readonly Texture2D _circleMask;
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

            _roundedSquareMask = CreateRoundedSquareMask(graphicsDevice, 128, 0.28f);
            _diamondMask = CreateDiamondMask(graphicsDevice, 128);
            _circleMask = CreateCircleMask(graphicsDevice, 128);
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
            // WORLD-SPACE RENDERING: Vector Arena Visual Engine (AlphaBlend)
            // -------------------------------------------------------------------------
            _spriteBatch.Begin(transformMatrix: viewMatrix, blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);

            // 1. Draw World-Space Floating Sector Test Signs
            foreach (var signEntity in world.Query<FloatingTextComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(signEntity, out var signPos) ||
                    !world.TryGetComponent<FloatingTextComponent>(signEntity, out var sign))
                    continue;

                if (_font != null)
                {
                    Vector2 textOrigin = Vector2.Zero;
                    _spriteBatch.DrawString(_font, sign.Text, signPos.Value + new Vector2(2, 2), Color.Black * 0.7f, 0f, textOrigin, sign.Scale, SpriteEffects.None, 0f);
                    _spriteBatch.DrawString(_font, sign.Text, signPos.Value, sign.TextColor, 0f, textOrigin, sign.Scale, SpriteEffects.None, 0f);
                }
            }

            // 2. Draw Continuous Rotated Angled Slope Hill Ramp (Point A -> Point B Smooth Rotated Polygon)
            foreach (var slopeEntity in world.Query<VectorSlopeComponent>())
            {
                if (!world.TryGetComponent<VectorSlopeComponent>(slopeEntity, out var slope))
                    continue;

                Vector2 pA = slope.PointA;
                Vector2 pB = slope.PointB;
                float distance = Vector2.Distance(pA, pB);
                float angle = MathF.Atan2(pB.Y - pA.Y, pB.X - pA.X);

                // Draw Smooth Continuous Rotated Angled Slope Ramp Surface
                _spriteBatch.Draw(
                    _pixel,
                    pA,
                    null,
                    slope.SlopeColor,
                    angle,
                    Vector2.Zero,
                    new Vector2(distance, 24f),
                    SpriteEffects.None,
                    0f
                );

                // Top Smooth Grass/Snow Cap Line
                _spriteBatch.Draw(
                    _pixel,
                    pA,
                    null,
                    new Color(90, 220, 140),
                    angle,
                    Vector2.Zero,
                    new Vector2(distance, 4f),
                    SpriteEffects.None,
                    0f
                );
            }

            // 3. Draw Golden Feathers Floating Collectibles in World Space!
            foreach (var featherEntity in world.Query<CollectibleComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(featherEntity, out var fPos))
                    continue;

                Vector2 pos = fPos.Value;
                float floatOffset = MathF.Sin(_animTimer * 4f) * 4f;
                Vector2 drawPos = new Vector2(pos.X, pos.Y + floatOffset);

                // Soft Drop Shadow
                _spriteBatch.Draw(_circleMask, new Rectangle((int)drawPos.X - 4, (int)drawPos.Y + 20, 24, 10), new Color(0, 0, 0, 110));

                // Outer Glowing Golden Aura Ring
                _spriteBatch.Draw(_circleMask, new Rectangle((int)drawPos.X - 6, (int)drawPos.Y - 6, 28, 34), new Color(255, 220, 50, 140));

                // Inner Golden Feather Capsule Body
                _spriteBatch.Draw(_roundedSquareMask, new Rectangle((int)drawPos.X, (int)drawPos.Y, 16, 24), new Color(255, 215, 0));

                // Diamond Core Shine
                _spriteBatch.Draw(_diamondMask, new Rectangle((int)drawPos.X + 3, (int)drawPos.Y + 5, 10, 14), Color.White * 0.95f);
            }

            // 4. Draw Translucent Purple Inverted Gravity Zone Box with Glowing Border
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

            // 5. Draw Platform Ledges using Vector Arena Rounded Square Mask
            foreach (var platformEntity in world.Query<PlatformComponent, PositionComponent, ShapeComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(platformEntity, out var platPos) ||
                    !world.TryGetComponent<PlatformComponent>(platformEntity, out var plat) ||
                    !world.TryGetComponent<ShapeComponent>(platformEntity, out var shape))
                    continue;

                int w = (int)plat.Width;
                int h = (int)plat.Height;
                Rectangle platRect = new Rectangle((int)platPos.Value.X, (int)platPos.Value.Y, w, h);

                VectorRenderHelper.DrawDropShadow(_spriteBatch, _pixel, platRect, new Vector2(4, 6), new Color(0, 0, 0, 110));
                _spriteBatch.Draw(_roundedSquareMask, platRect, shape.Color);

                Color topCapColor = platPos.Value.Y < -600 ? new Color(240, 248, 255) : new Color(60, 180, 110);
                Rectangle capRect = new Rectangle((int)platPos.Value.X + 2, (int)platPos.Value.Y, w - 4, 5);
                _spriteBatch.Draw(_pixel, capRect, topCapColor);
            }

            // 6. Draw Campfires
            foreach (var fireEntity in world.Query<CampfireComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(fireEntity, out var firePos))
                    continue;

                Vector2 pos = firePos.Value;

                _spriteBatch.Draw(_circleMask, new Rectangle((int)pos.X - 16, (int)pos.Y + 12, 32, 10), new Color(0, 0, 0, 120));
                DrawTriangle(_spriteBatch, _pixel, new Vector2(pos.X, pos.Y - 14), 22, 24, new Color(255, 90, 20));
                DrawTriangle(_spriteBatch, _pixel, new Vector2(pos.X, pos.Y - 10), 16, 18, new Color(255, 170, 30));
                DrawTriangle(_spriteBatch, _pixel, new Vector2(pos.X, pos.Y - 6), 10, 12, new Color(255, 230, 90));
            }

            // 7. Draw Tether Star Nodes
            foreach (var nodeEntity in world.Query<TetherNodeComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(nodeEntity, out var nodePos))
                    continue;

                Vector2 pos = nodePos.Value;

                _spriteBatch.Draw(_circleMask, new Rectangle((int)pos.X - 16, (int)pos.Y + 18, 32, 12), new Color(0, 0, 0, 110));
                _spriteBatch.Draw(_circleMask, new Rectangle((int)pos.X - 18, (int)pos.Y - 18, 36, 36), new Color(80, 230, 255, 180));
                _spriteBatch.Draw(_diamondMask, new Rectangle((int)pos.X - 10, (int)pos.Y - 10, 20, 20), new Color(220, 250, 255));
            }

            // 8. Draw NPC Vector Avatars
            foreach (var npcEntity in world.Query<DialogueComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(npcEntity, out var npcPos) ||
                    !world.TryGetComponent<DialogueComponent>(npcEntity, out var dComp))
                    continue;

                Vector2 pos = npcPos.Value;
                int npcW = 28;
                int npcH = 38;
                Rectangle npcBounds = new Rectangle((int)pos.X, (int)pos.Y, npcW, npcH);
                Color npcColor = dComp.SpeakerName.Contains("Ranger") ? new Color(255, 180, 50) : new Color(230, 100, 250);

                _spriteBatch.Draw(_circleMask, new Rectangle((int)pos.X - 4, (int)pos.Y + npcH - 6, npcW + 8, 12), new Color(0, 0, 0, 120));
                _spriteBatch.Draw(_roundedSquareMask, npcBounds, npcColor);
                _spriteBatch.Draw(_diamondMask, new Rectangle((int)pos.X + 6, (int)pos.Y + 10, 16, 16), Color.White * 0.9f);
            }

            // 9. Draw Vector Arena Player Avatar with Motion Squish/Stretch
            foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(playerEntity, out var pPos) ||
                    !world.TryGetComponent<VelocityComponent>(playerEntity, out var pVel))
                    continue;

                Vector2 pos = pPos.Value;
                Vector2 vel = pVel.Value;
                float speed = vel.Length();

                // Dynamic Squish & Stretch calculation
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

                Vector2 drawPos = new Vector2(
                    pos.X + (baseW - drawW) / 2f,
                    pos.Y + (baseH - drawH) / 2f
                );

                float tiltAngle = vel.X * 0.0012f;

                _spriteBatch.Draw(_circleMask, new Rectangle((int)pos.X - 4, (int)pos.Y + baseH - 4, baseW + 8, 12), new Color(0, 0, 0, 130));

                Rectangle playerRect = new Rectangle((int)drawPos.X, (int)drawPos.Y, drawW, drawH);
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

            // 2. Draw Vector Controls Overlay (Top-Right Panel with Drop Shadow)
            if (_font != null)
            {
                string infoText = "CONTROLS:\n[A/D or Arrows] Move\n[SPACE] Jump / Feather Double-Jump / GLIDE\n[W/UP at Wall] CLIMB & LEDGE VAULT\n[SHIFT] Air-Dash\n[S/DOWN] Slope Surf & Ramp Launch\n[E] Aim & Pull ANGRY BIRDS SLINGSHOT / Talk\n[Q] Sonar Echo Pulse";
                Vector2 infoSize = _font.MeasureString(infoText) * 0.60f;

                Rectangle panelRect = new Rectangle((int)(screenSize.X - infoSize.X - 36), 16, (int)infoSize.X + 24, (int)infoSize.Y + 20);

                VectorRenderHelper.DrawDropShadow(_spriteBatch, _pixel, panelRect, new Vector2(3, 3), new Color(0, 0, 0, 140));
                _spriteBatch.Draw(_roundedSquareMask, panelRect, new Color(20, 28, 44, 210));

                _spriteBatch.DrawString(_font, infoText, new Vector2(panelRect.X + 12, panelRect.Y + 10), new Color(180, 220, 255), 0f, Vector2.Zero, 0.60f, SpriteEffects.None, 0f);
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
