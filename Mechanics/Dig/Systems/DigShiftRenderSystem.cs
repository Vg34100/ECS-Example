using System;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Shift HUD bits and the lift panel, plain functional drawing (the look pass restyles them): level / biome
    /// counter, drill fuel gauge, the "F  LIFT" prompt and the CLOCK OUT / GO DEEPER panel (rows from
    /// <see cref="DigLiftPanel"/>, so what is drawn is what is clicked). Screen space, drawn after DigScreenRenderSystem
    /// (its counter sits in that run panel) and not at all while paused or off the run screen.
    /// </summary>
    public class DigShiftRenderSystem
    {
        private readonly SpriteBatch _batch;
        private readonly ContentManager _content;
        private readonly Texture2D _pixel;
        private SpriteFont _font;

        private static readonly Color Panel = new Color(10, 9, 14, 230);
        private static readonly Color Ink = new Color(236, 230, 218);
        private static readonly Color Dim = new Color(150, 144, 136);
        private static readonly Color Gold = new Color(255, 206, 92);
        private static readonly Color Mint = new Color(120, 240, 200);
        private static readonly Color Fuel = new Color(120, 230, 255);
        private static readonly Color Bad = new Color(255, 110, 100);

        public DigShiftRenderSystem(GraphicsDevice device, ContentManager content)
        {
            _batch = new SpriteBatch(device);
            _content = content;
            _pixel = new Texture2D(device, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Draw(World world)
        {
            if (!DigShiftSystem.TryGetLevel(world, out _, out var level)) return;
            DigScreenComponent screen = default;
            foreach (var e in world.Query<DigScreenComponent>()) { screen = world.GetComponent<DigScreenComponent>(e); break; }
            if (screen.Screen != DigScreen.Run || screen.Paused) return;
            if (!DigWorldUtils.TryGetRun(world, out _, out var run) || run.Ended) return;
            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent, StatsComponent>()) { player = e; break; }
            if (player == null) return;
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var stats = world.GetComponent<StatsComponent>(player);
            var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(player), world.GetComponent<ColliderComponent>(player));
            _font ??= _content.Load<SpriteFont>("Default");

            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, RenderResolution.UiSampler, transformMatrix: RenderResolution.Matrix);
            DrawCounter(level);
            DrawFuel(dig);
            if (!level.PanelOpen && !screen.Paused && DigShiftSystem.NearLift(world, bounds))
                DrawPrompt(level);
            if (level.PanelOpen && !screen.Paused)
                DrawPanel(level, dig, stats);
            _batch.End();
        }

        private void DrawCounter(DigLevelComponent level)
        {
            // Inside the shared run panel (420,10 440x64), second line.
            var at = new Vector2(434, 50);
            var biome = level.Biome;
            Text($"LEVEL {level.Level + 1}/{DigShiftRules.LevelCount}", at, Ink, 0.9f);
            Text($"{biome.Name} {DigShiftRules.LevelInBiome(level.Level)}", at + new Vector2(118, 0), biome.Accent, 0.9f);
            if (level.Station) Text("STATION", at + new Vector2(330, 0), Mint, 0.9f);
        }

        private void DrawFuel(DigPlayerComponent dig)
        {
            if (dig.FuelMax <= 0f) return;
            var r = new Rectangle(16, 122, 132, 26);
            Rect(r, Panel);
            Text("FUEL", new Vector2(r.X + 8, r.Y + 5), Dim, 0.8f);
            var bar = new Rectangle(r.X + 50, r.Y + 8, r.Width - 58, r.Height - 16);
            Rect(bar, new Color(30, 32, 40));
            float f = MathHelper.Clamp(dig.Fuel / dig.FuelMax, 0f, 1f);
            Rect(new Rectangle(bar.X, bar.Y, (int)(bar.Width * f), bar.Height), f <= 0f ? Bad : f < 0.25f ? new Color(255, 170, 80) : Fuel);
            // Quarter ticks (segmented, no smooth ring).
            for (int i = 1; i < 4; i++) Rect(new Rectangle(bar.X + bar.Width * i / 4, bar.Y, 1, bar.Height), new Color(10, 9, 14));
        }

        private void DrawPrompt(DigLevelComponent level)
        {
            var r = new Rectangle(470, 572, 340, 44);
            Rect(r, Panel);
            Frame(r, Mint, 2);
            Rect(new Rectangle(r.X + 10, r.Y + 8, 28, 28), Mint);
            TextCentered("F", new Vector2(r.X + 24, r.Y + 12), new Color(10, 12, 14), 1.1f);
            Text(level.Station ? "STATION LIFT" : "LIFT", new Vector2(r.X + 50, r.Y + 5), Ink, 1f);
            Text(level.Last ? "Clock out: shift complete" : "Clock out or go deeper", new Vector2(r.X + 50, r.Y + 24), Dim, 0.8f);
        }

        private void DrawPanel(DigLevelComponent level, DigPlayerComponent dig, StatsComponent stats)
        {
            Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, 120));
            var f = DigLiftPanel.Frame(level);
            Rect(f, Panel);
            Frame(f, level.Station ? Mint : new Color(110, 205, 255), 2);
            TextCentered(level.Station ? "STATION LIFT" : "LIFT", new Vector2(f.Center.X, f.Y + 16), level.Station ? Mint : Ink, 1.6f);
            TextCentered($"LEVEL {level.Level + 1}/{DigShiftRules.LevelCount}  {level.Biome.Name}", new Vector2(f.Center.X, f.Y + 54), level.Biome.Accent, 1f);

            int descended = level.Level + 1;
            int bonus = DigShiftRules.DepthBonus(dig.Gold, descended);
            int y = f.Y + DigLiftPanel.InfoTop;
            void Line(string label, string value, Color c)
            {
                Text(label, new Vector2(f.X + 44, y), Dim, 1f);
                var size = UIFonts.Measure(_font, value, 1f);
                Text(value, new Vector2(f.Right - 44 - size.X, y), c, 1f);
                y += DigLiftPanel.InfoLine;
            }
            Line("CARRYING", $"{dig.Gold} GOLD   {dig.Iron} IRON{(dig.CarryingRelic ? "   RELIC" : "")}", Gold);
            Line($"DEPTH BONUS  ({descended} x {(int)MathF.Round(DigShiftRules.DepthBonusPerLevel * 100f)}%)", $"+{bonus} GOLD", bonus > 0 ? Mint : Dim);
            Line("CLOCK OUT BANKS", $"{dig.Gold + bonus} GOLD", Mint);
            if (level.Last) Line("NEXT", "THE OLD WORKS (LOCKED)", Dim);
            else
            {
                int next = level.Level + 1;
                string tag = DigShiftRules.IsStation(next) ? "  (STATION)" : "";
                Line("NEXT", $"LEVEL {next + 1}  {DigShiftRules.BiomeOf(next).Name}{tag}", DigShiftRules.BiomeOf(next).Accent);
            }
            if (level.Station) Line("FUEL / HEALTH", $"{(int)dig.Fuel}/{(int)dig.FuelMax}   {stats.Health:0}/{stats.MaxHealth:0} HP", Fuel);

            var rows = DigLiftPanel.Choices(level);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = DigLiftPanel.Row(level, i);
                bool sel = i == level.PanelIndex;
                Color accent = rows[i] == DigLiftChoice.ClockOut ? Mint : rows[i] == DigLiftChoice.GoDeeper ? Gold : Ink;
                Rect(r, sel ? new Color(56, 46, 28, 240) : new Color(18, 16, 24, 220));
                if (sel) Frame(r, accent, 2);
                TextCentered(DigLiftPanel.Label(rows[i], level), new Vector2(r.Center.X, r.Y + r.Height / 2f - 9), sel ? accent : Ink, 1.1f);
            }
            if (level.PanelNoticeTime > 0f && !string.IsNullOrEmpty(level.PanelNotice))
                TextCentered(level.PanelNotice, new Vector2(f.Center.X, f.Bottom + 10), Gold * Math.Min(1f, level.PanelNoticeTime * 2f), 1f);
            TextCentered("W/S  ENTER to choose   ESC to close", new Vector2(f.Center.X, f.Bottom - 18), Dim, 0.75f);
        }

        private void Rect(Rectangle r, Color c) => _batch.Draw(_pixel, r, c);

        private void Frame(Rectangle r, Color c, int t)
        {
            Rect(new Rectangle(r.X, r.Y, r.Width, t), c);
            Rect(new Rectangle(r.X, r.Bottom - t, r.Width, t), c);
            Rect(new Rectangle(r.X, r.Y, t, r.Height), c);
            Rect(new Rectangle(r.Right - t, r.Y, t, r.Height), c);
        }

        private void Text(string text, Vector2 pos, Color c, float scale) => UIFonts.DrawString(_batch, _font, text, pos, c, scale);

        private void TextCentered(string text, Vector2 pos, Color c, float scale)
        {
            var size = UIFonts.Measure(_font, text, scale);
            UIFonts.DrawString(_batch, _font, text, new Vector2(MathF.Round(pos.X - size.X / 2f), pos.Y), c, scale);
        }
    }
}
