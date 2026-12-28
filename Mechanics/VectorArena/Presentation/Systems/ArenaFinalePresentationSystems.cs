using System;
using ECS_Base.Mechanics.BossParts.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hazards.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>
    /// Final boss world art, drawn on the arena floor (under shots and ships, so nothing hides a bullet): THE ARCHITECT's
    /// wireframe body behind its parts, THE FIREWALL's code walls, THE PRISM QUEEN's wings, and segmented lock rings on
    /// parts that cannot be hurt yet. Called from ArenaVisualSystem.FloorLayer.
    /// </summary>
    public class ArenaFinaleWorldArt
    {
        private readonly Texture2D _pixel;
        public ArenaFinaleWorldArt(GraphicsDevice device) { _pixel = WhitePixel.For(device); }

        public void DrawFloor(World world, SpriteBatch batch)
        {
            foreach (var e in world.Query<ArenaArchitectComponent, PositionComponent>()) DrawArchitect(world, batch, e);
            foreach (var e in world.Query<ArenaFirewallWallComponent, AdvancingWallComponent>()) DrawWall(batch, world.GetComponent<AdvancingWallComponent>(e), ArenaWorld.NavigationBounds(world));
            foreach (var e in world.Query<ArenaPrismQueenComponent, PositionComponent>()) DrawWings(world, batch, e);
            foreach (var e in world.Query<AttachedPartComponent, StatsComponent, PositionComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(e);
                if (!stats.InvulnerableOverride || stats.IsDead || !world.TryGetComponent<ArenaVisualComponent>(e, out var visual)) continue;
                Vector2 center = world.GetComponent<PositionComponent>(e).Value + visual.BaseSize / 2f;
                DrawSegmentedRing(batch, center, visual.BaseSize.X * .5f + 10f, 10, new Color(150, 170, 200, 150), 2f);
            }
        }

        private void DrawArchitect(World world, SpriteBatch batch, Entity controller)
        {
            var state = world.GetComponent<ArenaArchitectComponent>(controller);
            if (world.TryGetComponent<StatsComponent>(controller, out var s) && s.IsDead) return;
            Vector2 anchor = world.GetComponent<PositionComponent>(controller).Value;
            float rise = 1f - (1f - state.Rise) * (1f - state.Rise);
            Vector2 c = anchor - new Vector2(0f, Bosses.ArenaFinaleBosses.RiseDrop * (1f - rise));
            Color line = new Color(120, 196, 255) * (.28f * rise + .06f);
            Color faint = new Color(120, 196, 255) * (.14f * rise + .04f);
            // Head: a large hexagon around the eye, a crown of spokes above it.
            DrawPolygon(batch, c, 104f, 6, MathF.PI / 6f, line, 2f);
            DrawPolygon(batch, c, 74f, 6, 0f, faint, 1.5f);
            for (int i = 0; i < 5; i++)
            {
                float a = -MathF.PI / 2f + (i - 2) * .32f;
                DrawLine(batch, c + Dir(a) * 108f, c + Dir(a) * 150f, faint, 1.5f);
            }
            // Shoulders and arms to each live hand (or its rest point if it is gone).
            Vector2 leftShoulder = c + new Vector2(-150f, 40f), rightShoulder = c + new Vector2(150f, 40f);
            DrawLine(batch, c + new Vector2(-90f, 52f), leftShoulder, line, 2f);
            DrawLine(batch, c + new Vector2(90f, 52f), rightShoulder, line, 2f);
            foreach (var part in world.Query<ArenaArchitectPartComponent, AttachedPartComponent, PositionComponent>())
            {
                if (world.GetComponent<AttachedPartComponent>(part).OwnerId != controller.Id) continue;
                var info = world.GetComponent<ArenaArchitectPartComponent>(part);
                if (!info.IsHand) continue;
                bool dead = world.TryGetComponent<StatsComponent>(part, out var ps) && ps.IsDead;
                Vector2 hand = world.GetComponent<PositionComponent>(part).Value + new Vector2(ArenaFinaleTuning.HandSize / 2f);
                Vector2 shoulder = info.Part == ArchitectPart.LeftHand ? leftShoulder : info.Part == ArchitectPart.RightHand ? rightShoulder : c + new Vector2(0f, 80f);
                Vector2 elbow = (shoulder + hand) / 2f + new Vector2(0f, -36f);
                Color arm = dead ? faint * .5f : line;
                DrawLine(batch, shoulder, elbow, arm, 2f);
                DrawLine(batch, elbow, hand, arm, 2f);
                if (info.Mode is ArchitectHandMode.Hover or ArchitectHandMode.Lock)
                    DrawSegmentedRing(batch, info.Target, 62f, 12, new Color(255, 120, 110, info.Mode == ArchitectHandMode.Lock ? 200 : 90), 2f);
            }
            // Torso lines falling away below the head.
            DrawLine(batch, c + new Vector2(-60f, 92f), c + new Vector2(-110f, 230f), faint, 1.5f);
            DrawLine(batch, c + new Vector2(60f, 92f), c + new Vector2(110f, 230f), faint, 1.5f);
        }

        private void DrawWall(SpriteBatch batch, AdvancingWallComponent wall, Rectangle arena)
        {
            float back = wall.Direction > 0 ? arena.Left : wall.Face;
            float front = wall.Direction > 0 ? wall.Face : arena.Right;
            if (front - back < 1f) return;
            float top = Math.Max(wall.SpanMin, arena.Top), bottom = Math.Min(wall.SpanMax, arena.Bottom);
            var body = new Rectangle((int)back, (int)top, (int)(front - back), (int)(bottom - top));
            batch.Draw(_pixel, body, new Color(42, 14, 18, 238));
            // Static rows of code dashes (they ride with the wall; nothing scrolls on its own).
            int rowGap = 18;
            for (int row = 0; row * rowGap < body.Height; row++)
            {
                float y = body.Top + row * rowGap + 6;
                for (int k = 0; k < 6; k++)
                {
                    int hash = (row * 73 + k * 31) % 11;
                    float length = 6f + hash * 3f;
                    float x = wall.Face - wall.Direction * (14f + k * 15f + hash);
                    if (x < body.Left + 2 || x > body.Right - 2) continue;
                    batch.Draw(_pixel, new Rectangle((int)(wall.Direction > 0 ? x - length : x), (int)y, (int)length, 3), new Color(255, 116, 64) * (.18f + hash * .02f));
                }
            }
            batch.Draw(_pixel, new Rectangle((int)wall.Face - 2, body.Top, 4, body.Height), new Color(255, 150, 90));
            batch.Draw(_pixel, new Rectangle((int)wall.Face - wall.Direction * 9 - 1, body.Top, 2, body.Height), new Color(255, 116, 64, 120));
        }

        private void DrawWings(World world, SpriteBatch batch, Entity boss)
        {
            if (world.TryGetComponent<StatsComponent>(boss, out var s) && s.IsDead) return;
            if (!world.TryGetComponent<ArenaVisualComponent>(boss, out var visual)) return;
            Vector2 c = world.GetComponent<PositionComponent>(boss).Value + visual.BaseSize / 2f;
            var colors = ArenaFinaleTuning.Rainbow;
            for (int i = 0; i < colors.Length; i++)
            {
                float spread = (i - (colors.Length - 1) / 2f) * .16f;
                DrawLine(batch, c + new Vector2(-24f, 0f), c + Dir(MathF.PI + spread - .35f) * 92f, colors[i] * .32f, 2f);
                DrawLine(batch, c + new Vector2(24f, 0f), c + Dir(-spread + .35f) * 92f, colors[i] * .32f, 2f);
            }
        }

        private static Vector2 Dir(float a) => new(MathF.Cos(a), MathF.Sin(a));

        private void DrawPolygon(SpriteBatch batch, Vector2 c, float r, int sides, float start, Color color, float width)
        {
            for (int i = 0; i < sides; i++)
                DrawLine(batch, c + Dir(start + i * MathF.Tau / sides) * r, c + Dir(start + (i + 1) * MathF.Tau / sides) * r, color, width);
        }

        /// <summary>A ring of short segments (never a smooth loader ring).</summary>
        private void DrawSegmentedRing(SpriteBatch batch, Vector2 c, float r, int segments, Color color, float width)
        {
            float step = MathF.Tau / segments;
            for (int i = 0; i < segments; i++)
                DrawLine(batch, c + Dir(i * step + step * .15f) * r, c + Dir((i + 1) * step - step * .15f) * r, color, width);
        }

        private void DrawLine(SpriteBatch batch, Vector2 a, Vector2 b, Color color, float width)
        {
            Vector2 d = b - a;
            float length = d.Length();
            if (length < .5f) return;
            batch.Draw(_pixel, a, null, color, MathF.Atan2(d.Y, d.X), new Vector2(0f, .5f), new Vector2(length, width), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Finale screen layer (after the HUD): FINAL WAVE / LOOP banners, the secret radio line, and the RUN COMPLETE panel.
    /// The CASH OUT / LOOP and modifier cards are a UISelectionMenu (large card layout) drawn by the UI system.
    /// </summary>
    public class ArenaFinaleScreenSystem : IDisposable
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly ContentManager _content;
        private SpriteFont _font;
        private bool _fontTried;

        public ArenaFinaleScreenSystem(GraphicsDevice device, ContentManager content)
        {
            _spriteBatch = new SpriteBatch(device);
            _pixel = WhitePixel.For(device);
            _content = content;
        }

        public void Dispose() { _spriteBatch?.Dispose(); }

        private SpriteFont Font()
        {
            if (_font != null || _fontTried || _content == null) return _font;
            _fontTried = true;
            try { _font = _content.Load<SpriteFont>("Default"); }
            catch (ContentLoadException) { _font = null; }
            return _font;
        }

        public void Draw(World world)
        {
            if (!ArenaFinale.TryGet(world, out _, out var state) || ArenaMetaSystem.IsHomeOpen(world)) return;
            var font = Font();
            if (font == null) return;
            bool banner = state.BannerTimer > 0f && !state.IsModal && !ArenaProgressionSystem.IsUpgradeOpen(world);
            bool radio = state.RadioTimer > 0f && !state.IsModal;
            bool victory = state.Stage == ArenaFinaleStage.Victory;
            if (!banner && !radio && !victory) return;
            _spriteBatch.Begin(transformMatrix: RenderResolution.Matrix, samplerState: SamplerState.LinearClamp);
            if (banner) DrawBanner(font, state);
            if (radio) DrawRadio(font, state);
            if (victory) DrawVictory(world, font, state);
            _spriteBatch.End();
        }

        private void DrawBanner(SpriteFont font, in ArenaFinaleRunComponent state)
        {
            float alpha = MathHelper.Clamp(state.BannerTimer / .5f, 0f, 1f) * MathHelper.Clamp((ArenaFinaleRules.BannerSeconds - state.BannerTimer) / .25f + .2f, 0f, 1f);
            var box = new Rectangle(400, 345, 480, 104); // below the goal and achievement toasts, above the sector card
            _spriteBatch.Draw(_pixel, box, new Color(14, 12, 23) * (.88f * alpha));
            _spriteBatch.Draw(_pixel, new Rectangle(box.X, box.Y, box.Width, 3), state.BannerColor * alpha);
            Text(font, state.Banner ?? "", new Vector2(box.Center.X, box.Y + 18), state.BannerColor * alpha, 1.9f, true);
            Text(font, state.BannerSub ?? "", new Vector2(box.Center.X, box.Y + 68), new Color(226, 232, 244) * alpha, .82f, true);
        }

        private void DrawRadio(SpriteFont font, in ArenaFinaleRunComponent state)
        {
            float alpha = MathHelper.Clamp(state.RadioTimer / .5f, 0f, 1f);
            var box = new Rectangle(300, 516, 680, 64); // clear of the loadout cards along the bottom
            _spriteBatch.Draw(_pixel, box, new Color(14, 12, 23) * (.9f * alpha));
            _spriteBatch.Draw(_pixel, new Rectangle(box.X, box.Y, 4, box.Height), new Color(96, 224, 255) * alpha);
            Text(font, ArenaFinaleRules.HintSpeaker, new Vector2(box.X + 18, box.Y + 9), new Color(96, 224, 255) * alpha, .8f, false);
            Text(font, ArenaFinaleRules.HintLine, new Vector2(box.X + 18, box.Y + 33), new Color(232, 236, 246) * alpha, .8f, false);
        }

        private void DrawVictory(World world, SpriteFont font, in ArenaFinaleRunComponent state)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(0, 0, 1280, 720), new Color(14, 12, 23, 238));
            float rise = MathHelper.Clamp(state.StageTimer / .45f, 0f, 1f);
            Color gold = new Color(255, 214, 120) * rise;
            Text(font, "RUN COMPLETE", new Vector2(640, 128), gold, 2.6f, true);
            string defeated = $"{ArenaBossArchetypes.Boss(state.FinalKind).Name} DEFEATED";
            Text(font, defeated, new Vector2(640, 214), new Color(236, 240, 248) * rise, 1.1f, true);
            if (state.FinalIsSecret) Text(font, "SECRET FIGHT CLEARED", new Vector2(640, 250), ArenaFinaleTuning.Rainbow[5] * rise, .9f, true);
            ArenaVoltageRun.TryGetRun(world, out _, out var run);
            var lines = new System.Collections.Generic.List<(string Label, string Value, Color Color)>
            {
                ("LOOPS CLEARED", state.LoopsCompleted.ToString(), new Color(120, 196, 255)),
                ("SCORE", run.Score.ToString("N0"), Color.White),
                ("CORE IF YOU CASH OUT", ArenaFinaleSystem.CashOutCore(world).ToString(), new Color(255, 214, 120)),
            };
            if (state.Stacks != 0UL) lines.Add(("SCORE / CORE BONUS", $"x{ArenaLoopModifiers.ScoreMultiplier(state.Stacks):0.00} / x{ArenaLoopModifiers.CoreMultiplier(state.Stacks):0.00}", new Color(190, 220, 255)));
            if (state.TierCompletedNow) lines.Add(("VOLTAGE", $"{ArenaVoltage.TierName(ArenaVoltageRun.ActiveTier(world))} COMPLETE", new Color(255, 196, 92)));
            int y = 300;
            foreach (var (label, value, color) in lines)
            {
                _spriteBatch.Draw(_pixel, new Rectangle(420, y + 30, 440, 1), new Color(70, 80, 104) * rise);
                Text(font, label, new Vector2(430, y), new Color(160, 172, 196) * rise, .86f, false);
                var size = UIFonts.Measure(font, value, 1f);
                Text(font, value, new Vector2(850 - size.X, y - 2), color * rise, 1f, false);
                y += 44;
            }
            var hint = UIKeyHints.Confirm("CONTINUE");
            string prompt = hint.ToString();
            Text(font, prompt, new Vector2(640, 640), new Color(226, 232, 244) * rise, .9f, true);
        }

        private void Text(SpriteFont font, string text, Vector2 at, Color color, float scale, bool centered)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (centered) at.X -= UIFonts.Measure(font, text, scale).X / 2f;
            UIFonts.DrawString(_spriteBatch, font, text, new Vector2(MathF.Round(at.X), MathF.Round(at.Y)), color, scale);
        }
    }
}
