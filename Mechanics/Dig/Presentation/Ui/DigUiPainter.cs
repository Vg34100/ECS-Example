using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>
    /// Dig's UI palette: a penal mining colony. Gunmetal plates with bevels and rivets, yellow/black hazard stripes,
    /// prison-orange tags, an amber wrist-device readout, cream ledger paper with red rubber stamps. Nothing here is
    /// shared with VECTOR's translucent panels.
    /// </summary>
    public static class DigUiPalette
    {
        public static readonly Color Steel = new Color(52, 56, 64);
        public static readonly Color SteelLight = new Color(92, 98, 110);
        public static readonly Color SteelDark = new Color(30, 32, 38);
        public static readonly Color Edge = new Color(10, 10, 12);
        public static readonly Color Rivet = new Color(136, 142, 152);
        public static readonly Color Hazard = new Color(240, 184, 40);
        public static readonly Color HazardDark = new Color(26, 24, 22);
        public static readonly Color Orange = new Color(236, 112, 38);
        public static readonly Color OrangeDark = new Color(150, 62, 22);
        public static readonly Color Ink = new Color(236, 230, 212);
        public static readonly Color Dim = new Color(150, 146, 134);
        public static readonly Color Shadow = new Color(8, 8, 10);
        public static readonly Color Amber = new Color(255, 178, 60);
        public static readonly Color AmberDim = new Color(120, 74, 24);
        public static readonly Color LcdBack = new Color(34, 22, 10);
        public static readonly Color Paper = new Color(226, 214, 182);
        public static readonly Color PaperLine = new Color(190, 176, 146);
        public static readonly Color PaperInk = new Color(54, 44, 38);
        public static readonly Color Stamp = new Color(196, 38, 34);
        public static readonly Color StampGreen = new Color(40, 140, 80);
        public static readonly Color Gold = new Color(255, 196, 64);
        /// <summary>Iron in the UI = the iron ore colour (DigOres), never the old green.</summary>
        public static readonly Color Iron = ECS_Base.Mechanics.Dig.Data.DigOres.Iron.Light;
        public static readonly Color Mint = new Color(120, 240, 200);
        public static readonly Color Bad = new Color(255, 96, 80);
        public static readonly Color Health = new Color(120, 230, 120);
    }

    /// <summary>Drawing primitives in Dig's UI style (screen space, inside a batch begun with point sampling).</summary>
    public sealed class DigUiPainter : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            Font?.Dispose();
            _icons?.Dispose();
            _hazard?.Dispose();
        }

        private readonly Texture2D _pixel;
        private readonly Texture2D _hazard;
        private readonly DigSpriteBank _icons;
        public DigPixelFont Font { get; }
        public SpriteBatch Batch { get; set; }

        public DigUiPainter(GraphicsDevice device)
        {
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(device);
            Font = new DigPixelFont(device);
            _icons = new DigSpriteBank(device);
            const int tile = 8;
            var data = new Color[tile * tile];
            for (int y = 0; y < tile; y++)
                for (int x = 0; x < tile; x++)
                    data[y * tile + x] = ((x + y) % tile) < tile / 2 ? DigUiPalette.Hazard : DigUiPalette.HazardDark;
            _hazard = new Texture2D(device, tile, tile);
            _hazard.SetData(data);
        }

        public void Rect(Rectangle r, Color c)
        {
            if (r.Width > 0 && r.Height > 0 && c.A > 0) Batch.Draw(_pixel, r, c);
        }

        public void Frame(Rectangle r, Color c, int t = 2)
        {
            Rect(new Rectangle(r.X, r.Y, r.Width, t), c);
            Rect(new Rectangle(r.X, r.Bottom - t, r.Width, t), c);
            Rect(new Rectangle(r.X, r.Y, t, r.Height), c);
            Rect(new Rectangle(r.Right - t, r.Y, t, r.Height), c);
        }

        /// <summary>Riveted gunmetal plate: black edge, bevel light top-left, shadow bottom-right, rivets in the corners.</summary>
        public void Plate(Rectangle r, float alpha = 1f, Color? fill = null, bool rivets = true)
        {
            Color steel = (fill ?? DigUiPalette.Steel) * alpha;
            Rect(new Rectangle(r.X + 3, r.Y + 3, r.Width, r.Height), DigUiPalette.Shadow * (0.6f * alpha));
            Rect(r, DigUiPalette.Edge * alpha);
            var inner = new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
            Rect(inner, steel);
            Rect(new Rectangle(inner.X, inner.Y, inner.Width, 2), DigUiPalette.SteelLight * alpha);
            Rect(new Rectangle(inner.X, inner.Y, 2, inner.Height), DigUiPalette.SteelLight * (0.7f * alpha));
            Rect(new Rectangle(inner.X, inner.Bottom - 2, inner.Width, 2), DigUiPalette.SteelDark * alpha);
            Rect(new Rectangle(inner.Right - 2, inner.Y, 2, inner.Height), DigUiPalette.SteelDark * alpha);
            // Clean face (2026-12-14: the brushed 1 px lines read as stray stripes): one soft inner shade along the
            // bottom third, no lines.
            int shade = Math.Max(0, (inner.Height - 4) / 3);
            Rect(new Rectangle(inner.X + 2, inner.Bottom - 2 - shade, inner.Width - 4, shade), DigUiPalette.SteelDark * (0.22f * alpha));
            if (rivets && r.Width >= 30 && r.Height >= 24)
            {
                Rivet(new Point(inner.X + 4, inner.Y + 4), alpha);
                Rivet(new Point(inner.Right - 8, inner.Y + 4), alpha);
                Rivet(new Point(inner.X + 4, inner.Bottom - 8), alpha);
                Rivet(new Point(inner.Right - 8, inner.Bottom - 8), alpha);
            }
        }

        /// <summary>A count meter that never leaves <paramref name="area"/>: pips while they stay readable, else a
        /// segmented bar with "value/max" beside it (DigMeterLayout).</summary>
        public void Meter(Rectangle area, int value, int max, Color lit, Color off, float alpha = 1f, int preferredScale = 2)
        {
            max = Math.Max(1, max);
            value = Math.Clamp(value, 0, max);
            var fit = DigMeterLayout.Fit(max, area.Width);
            if (fit.Mode == DigMeterMode.Pips)
            {
                for (int i = 0; i < max; i++)
                {
                    var pip = DigMeterLayout.Pip(area, fit, i);
                    Rect(pip, DigUiPalette.Edge * alpha);
                    var inner = new Rectangle(pip.X + 2, pip.Y + 2, pip.Width - 4, pip.Height - 4);
                    Rect(inner, (i < value ? lit : off) * alpha);
                    if (i < value) Rect(new Rectangle(inner.X, inner.Y, inner.Width, Math.Min(2, inner.Height / 3)), Color.White * (0.4f * alpha));
                }
                return;
            }
            var numberRect = DigMeterLayout.NumberRect(area, max, preferredScale);
            int scale = DigMeterLayout.NumberScale(area, max, preferredScale);
            var bar = DigMeterLayout.Bar(area, numberRect.Width);
            Rect(bar, DigUiPalette.Edge * alpha);
            var face = new Rectangle(bar.X + 2, bar.Y + 2, bar.Width - 4, bar.Height - 4);
            Rect(face, off * alpha);
            int filled = (int)((long)face.Width * value / max);
            Rect(new Rectangle(face.X, face.Y, filled, face.Height), lit * alpha);
            if (filled > 0) Rect(new Rectangle(face.X, face.Y, filled, Math.Min(2, face.Height / 3)), Color.White * (0.35f * alpha));
            int per = DigMeterLayout.Fit(max, face.Width, maxPips: 0).PerTick;
            for (int p = per; p < max; p += per)
                Rect(new Rectangle(DigMeterLayout.TickX(face, max, p), face.Y, 1, face.Height), DigUiPalette.Edge * (0.55f * alpha));
            Font.DrawRight(Batch, DigMeterLayout.Number(value, max), new Vector2(area.Right, numberRect.Y), lit * alpha, scale, DigUiPalette.Shadow * alpha);
        }

        public void Rivet(Point at, float alpha = 1f)
        {
            Rect(new Rectangle(at.X, at.Y, 4, 4), DigUiPalette.SteelDark * alpha);
            Rect(new Rectangle(at.X, at.Y, 3, 3), DigUiPalette.Rivet * alpha);
            Rect(new Rectangle(at.X, at.Y, 1, 1), Color.White * (0.7f * alpha));
        }

        /// <summary>Diagonal yellow/black hazard stripes filling <paramref name="r"/> (stripes 2x the tile size).</summary>
        public void Hazard(Rectangle r, float alpha = 1f, int scale = 2)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            Batch.Draw(_hazard, r, new Rectangle(0, 0, Math.Max(1, r.Width / scale), Math.Max(1, r.Height / scale)), Color.White * alpha);
        }

        /// <summary>Plate with a hazard-striped header strip and a stencilled title on a dark label.</summary>
        public void HeaderPlate(Rectangle r, string title, float alpha = 1f, int titleScale = 2)
        {
            Plate(r, alpha);
            var strip = new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, HeaderHeight(titleScale) - 2);
            Hazard(strip, alpha);
            Rect(new Rectangle(strip.X, strip.Bottom, strip.Width, 2), DigUiPalette.Edge * alpha);
            if (!string.IsNullOrEmpty(title))
            {
                var size = DigPixelFont.Measure(title, titleScale);
                var label = new Rectangle((int)(r.Center.X - size.X / 2 - 14), strip.Y + 2, (int)size.X + 28, strip.Height - 4);
                Rect(label, DigUiPalette.Edge * alpha);
                Rect(new Rectangle(label.X + 2, label.Y + 2, label.Width - 4, label.Height - 4), DigUiPalette.HazardDark * alpha);
                Font.DrawCentered(Batch, title, label.Center.ToVector2(), DigUiPalette.Hazard * alpha, titleScale);
            }
        }

        public int HeaderHeight(int titleScale = 2) => 16 + titleScale * 7;

        /// <summary>Amber wrist-device screen: dark glass, faint scanline-free segment grid, bevel.</summary>
        public void Lcd(Rectangle r, float alpha = 1f)
        {
            Rect(r, DigUiPalette.Edge * alpha);
            var glass = new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
            Rect(glass, DigUiPalette.LcdBack * alpha);
            Rect(new Rectangle(glass.X, glass.Y, glass.Width, 1), DigUiPalette.AmberDim * (0.5f * alpha));
        }

        /// <summary>Prison-orange ID tag with a punched hole on the left.</summary>
        public void Tag(Rectangle r, float alpha = 1f)
        {
            Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width, r.Height), DigUiPalette.Shadow * (0.6f * alpha));
            Rect(r, DigUiPalette.OrangeDark * alpha);
            Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), DigUiPalette.Orange * alpha);
            Rect(new Rectangle(r.X + 6, r.Center.Y - 3, 6, 6), DigUiPalette.OrangeDark * alpha);
            Rect(new Rectangle(r.X + 7, r.Center.Y - 2, 4, 4), DigUiPalette.Shadow * alpha);
        }

        /// <summary>Ledger paper: cream sheet, ruled lines, a red margin line.</summary>
        public void Paper(Rectangle r, float alpha = 1f, int lineEvery = 30)
        {
            Rect(new Rectangle(r.X + 4, r.Y + 4, r.Width, r.Height), DigUiPalette.Shadow * (0.55f * alpha));
            Rect(r, DigUiPalette.Paper * alpha);
            for (int y = r.Y + lineEvery; y < r.Bottom - 6; y += lineEvery)
                Rect(new Rectangle(r.X + 8, y, r.Width - 16, 1), DigUiPalette.PaperLine * alpha);
            Rect(new Rectangle(r.X + 40, r.Y, 1, r.Height), new Color(220, 120, 110) * alpha);
            // Torn bottom edge.
            for (int x = r.X; x < r.Right; x += 6)
                Rect(new Rectangle(x, r.Bottom, 3, 2 + ((x / 6) % 2) * 2), DigUiPalette.Paper * alpha);
        }

        /// <summary>A rubber stamp: rotated block letters inside a double frame, slightly broken ink.</summary>
        public void Stamp(string text, Vector2 center, int scale, float angle, Color color)
        {
            var size = DigPixelFont.Measure(text, scale);
            float w = size.X + 12 * scale / 2f + 16, h = size.Y + 18;
            float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
            Vector2 Rot(float x, float y) => center + new Vector2(x * cos - y * sin, x * sin + y * cos);
            // Frame: two rotated rectangles of thin bars.
            for (int ring = 0; ring < 2; ring++)
            {
                float hw = w / 2f - ring * 5, hh = h / 2f - ring * 5;
                Bar(Rot(-hw, -hh), Rot(hw, -hh), 3 - ring, color);
                Bar(Rot(-hw, hh), Rot(hw, hh), 3 - ring, color);
                Bar(Rot(-hw, -hh), Rot(-hw, hh), 3 - ring, color);
                Bar(Rot(hw, -hh), Rot(hw, hh), 3 - ring, color);
            }
            // Letters: each glyph pixel as a rotated square, with a few dropped for worn ink.
            float startX = -size.X / 2f, startY = -size.Y / 2f;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ') continue;
                var rows = DigPixelFont.GlyphRows(text[i]);
                for (int gy = 0; gy < DigPixelFont.GlyphHeight; gy++)
                    for (int gx = 0; gx < DigPixelFont.GlyphWidth; gx++)
                    {
                        if (rows[gy][gx] == '.') continue;
                        if (((i * 31 + gx * 7 + gy * 13) % 17) == 0) continue;
                        float px = startX + (i * DigPixelFont.Advance + gx) * scale, py = startY + gy * scale;
                        Batch.Draw(_pixel, Rot(px, py), null, color, angle, Vector2.Zero, new Vector2(scale, scale), SpriteEffects.None, 0f);
                    }
            }
        }

        public void Line(Vector2 a, Vector2 b, float thickness, Color color) => Bar(a, b, thickness, color);

        private void Bar(Vector2 a, Vector2 b, float thickness, Color color)
        {
            var d = b - a;
            float length = d.Length();
            if (length < 0.5f) return;
            Batch.Draw(_pixel, a, null, color, MathF.Atan2(d.Y, d.X), new Vector2(0f, 0.5f), new Vector2(length, thickness), SpriteEffects.None, 0f);
        }

        /// <summary>A keycap: a stubby steel key with the label stamped on it.</summary>
        public void Key(Rectangle r, string label, float alpha = 1f)
        {
            Rect(r, DigUiPalette.Edge * alpha);
            Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), DigUiPalette.Ink * alpha);
            Rect(new Rectangle(r.X + 2, r.Bottom - 5, r.Width - 4, 3), DigUiPalette.Dim * alpha);
            int scale = label.Length > 2 ? 1 : 2;
            Font.DrawCentered(Batch, label, new Vector2(r.Center.X, r.Center.Y - 1), DigUiPalette.HazardDark * alpha, scale);
        }

        /// <summary>Width of one prompt (glyph + gap + action) at <paramref name="scale"/>.</summary>
        public static int PromptWidth(ECS_Base.Mechanics.UI.Components.UIKeyHint hint, int scale = 2)
        {
            int glyph = GlyphWidth(hint.Key, scale);
            return glyph + (glyph > 0 ? 8 : 0) + (int)DigPixelFont.Measure(hint.Action, scale).X;
        }

        private static int GlyphWidth(string key, int scale)
        {
            if (string.IsNullOrEmpty(key)) return 0;
            if (ECS_Base.Mechanics.Dig.Data.DigPrompts.IsPadButton(key)) return 9 * scale + 4;
            if (key == ECS_Base.Mechanics.Dig.Data.DigPrompts.PadDPad) return 9 * scale + 4;
            return (int)DigPixelFont.Measure(key, scale - 1 < 1 ? 1 : scale - 1).X + 14;
        }

        /// <summary>A row of control prompts centred on <paramref name="center"/> (device-aware glyphs: keycaps,
        /// round face buttons, a d-pad cross). Returns the drawn width.</summary>
        public int Prompts(ECS_Base.Mechanics.UI.Components.UIKeyHint[] hints, Vector2 center, Color text, int scale = 2, float alpha = 1f)
        {
            if (hints == null || hints.Length == 0) return 0;
            const int gap = 26;
            int total = 0;
            foreach (var h in hints) total += PromptWidth(h, scale);
            total += gap * (hints.Length - 1);
            int x = (int)(center.X - total / 2f);
            int h7 = 7 * scale;
            int y = (int)(center.Y - h7 / 2f);
            foreach (var h in hints)
            {
                int glyph = PromptGlyph(h.Key, new Point(x, y), scale, alpha);
                if (glyph > 0) x += glyph + 8;
                Text(h.Action, new Vector2(x, y), text * alpha, scale);
                x += (int)DigPixelFont.Measure(h.Action, scale).X + gap;
            }
            return total;
        }

        /// <summary>One prompt glyph with its top-left at <paramref name="at"/> (text-height aligned). Returns its width.</summary>
        public int PromptGlyph(string key, Point at, int scale = 2, float alpha = 1f)
        {
            if (string.IsNullOrEmpty(key)) return 0;
            int size = 9 * scale + 4;
            int top = at.Y + (7 * scale - size) / 2;
            if (ECS_Base.Mechanics.Dig.Data.DigPrompts.IsPadButton(key))
            {
                Color face = key switch
                {
                    "A" => new Color(92, 196, 84),
                    "B" => new Color(228, 78, 60),
                    "X" => new Color(70, 128, 228),
                    _ => new Color(238, 196, 52),
                };
                Disc(new Rectangle(at.X, top, size, size), DigUiPalette.Edge * alpha);
                Disc(new Rectangle(at.X + 2, top + 2, size - 4, size - 4), face * alpha);
                Disc(new Rectangle(at.X + 4, top + 3, size - 8, size - 8), Color.Lerp(face, Color.White, 0.18f) * alpha);
                Font.DrawCentered(Batch, key, new Vector2(at.X + size / 2f, top + size / 2f), DigUiPalette.Edge * alpha, Math.Max(1, scale - 1));
                return size;
            }
            if (key == ECS_Base.Mechanics.Dig.Data.DigPrompts.PadDPad)
            {
                int arm = size / 3;
                Rect(new Rectangle(at.X + arm - 1, top - 1, arm + 2, size + 2), DigUiPalette.Edge * alpha);
                Rect(new Rectangle(at.X - 1, top + arm - 1, size + 2, arm + 2), DigUiPalette.Edge * alpha);
                Rect(new Rectangle(at.X + arm, top, arm, size), DigUiPalette.SteelLight * alpha);
                Rect(new Rectangle(at.X, top + arm, size, arm), DigUiPalette.SteelLight * alpha);
                Rect(new Rectangle(at.X + arm + 1, top + arm + 1, arm - 2, arm - 2), DigUiPalette.Steel * alpha);
                return size;
            }
            int keyScale = Math.Max(1, scale - 1);
            int w = (int)DigPixelFont.Measure(key, keyScale).X + 14;
            var r = new Rectangle(at.X, top, w, size);
            Rect(r, DigUiPalette.Edge * alpha);
            Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), DigUiPalette.Ink * alpha);
            Rect(new Rectangle(r.X + 2, r.Bottom - 5, r.Width - 4, 3), DigUiPalette.Dim * alpha);
            Font.DrawCentered(Batch, key, new Vector2(r.Center.X, r.Center.Y - 1), DigUiPalette.HazardDark * alpha, keyScale);
            return w;
        }

        /// <summary>A filled pixel disc inside <paramref name="r"/> (row spans; no texture).</summary>
        public void Disc(Rectangle r, Color c)
        {
            float rx = r.Width / 2f, ry = r.Height / 2f;
            for (int y = 0; y < r.Height; y++)
            {
                float dy = (y + 0.5f - ry) / ry;
                float half = rx * MathF.Sqrt(Math.Max(0f, 1f - dy * dy));
                int x0 = (int)MathF.Round(rx - half);
                Rect(new Rectangle(r.X + x0, r.Y + y, r.Width - 2 * x0, 1), c);
            }
        }

        /// <summary>A recessed dark steel well (for text blocks on plates; replaces the old ledger paper).</summary>
        public void Inset(Rectangle r, float alpha = 1f)
        {
            Rect(r, DigUiPalette.Edge * alpha);
            Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), new Color(22, 23, 28) * alpha);
            Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, 2), new Color(8, 8, 10) * alpha);
            Rect(new Rectangle(r.X + 2, r.Bottom - 3, r.Width - 4, 1), DigUiPalette.SteelLight * (0.35f * alpha));
        }

        /// <summary>A texture (hand-drawn art) at an integer scale, point-sampled by the batch.</summary>
        public void Texture(Texture2D texture, Rectangle destination, Color? tint = null)
        {
            if (texture != null) Batch.Draw(texture, destination, tint ?? Color.White);
        }

        /// <summary>A pixel icon from a DigSprites mask, at an integer scale, in a main colour.</summary>
        public void Icon(string[] mask, string key, Vector2 at, int scale, Color main, float alpha = 1f)
        {
            int packed = (int)(main.PackedValue & 0x00ffffffu);
            var texture = _icons.Get(key, "icon-" + packed, mask, DigSpritePalettes.For(DigArtStyles.Get(DigArtStyleKind.Carved), DigSpriteFamily.Icon, packed));
            Batch.Draw(texture, new Rectangle((int)at.X, (int)at.Y, texture.Width * scale, texture.Height * scale), Color.White * alpha);
        }

        /// <summary>A sprite from a DigSprites mask in a family palette (e.g. a ware or the miner), at an integer scale.</summary>
        public void Sprite(string[] mask, string key, DigSpriteFamily family, int variant, Vector2 at, int scale, float alpha = 1f)
        {
            var style = DigArtStyles.Get(DigArtStyleKind.Carved);
            var texture = _icons.Get(key, DigSpritePalettes.Key(style.Kind, family, variant), mask, DigSpritePalettes.For(style, family, variant));
            Batch.Draw(texture, new Rectangle((int)at.X, (int)at.Y, texture.Width * scale, texture.Height * scale), Color.White * alpha);
        }

        /// <summary>Segmented gauge: chunky cells, lit up to <paramref name="fraction"/>.</summary>
        public void Gauge(Rectangle r, float fraction, Color lit, int cells, float alpha = 1f)
        {
            Rect(r, DigUiPalette.Edge * alpha);
            int gap = 2;
            int inner = r.Width - 4;
            float cellW = (inner - gap * (cells - 1)) / (float)cells;
            int on = (int)MathF.Round(MathHelper.Clamp(fraction, 0f, 1f) * cells);
            for (int i = 0; i < cells; i++)
            {
                int x = r.X + 2 + (int)(i * (cellW + gap));
                int w = (int)(r.X + 2 + (i + 1) * (cellW + gap) - gap) - x;
                var cell = new Rectangle(x, r.Y + 2, Math.Max(1, w), r.Height - 4);
                Rect(cell, (i < on ? lit : DigUiPalette.SteelDark) * alpha);
                if (i < on) Rect(new Rectangle(cell.X, cell.Y, cell.Width, 1), Color.White * (0.35f * alpha));
            }
        }

        /// <summary>Menu row: a riveted plate; the selected one turns into a prison-orange tag with hazard ends.</summary>
        public void MenuRow(Rectangle r, string label, bool selected, float alpha = 1f)
        {
            if (selected)
            {
                Rect(new Rectangle(r.X + 3, r.Y + 3, r.Width, r.Height), DigUiPalette.Shadow * (0.6f * alpha));
                Rect(r, DigUiPalette.OrangeDark * alpha);
                Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), DigUiPalette.Orange * alpha);
                Hazard(new Rectangle(r.X + 2, r.Y + 2, 10, r.Height - 4), alpha);
                Hazard(new Rectangle(r.Right - 12, r.Y + 2, 10, r.Height - 4), alpha);
                string text = "> " + label.ToUpperInvariant() + " <";
                Font.DrawCentered(Batch, text, r.Center.ToVector2(), DigUiPalette.HazardDark * alpha, FitScale(text, r.Width - 30, 2));
            }
            else
            {
                Plate(r, alpha, rivets: true);
                string text = label.ToUpperInvariant();
                TextCentered(text, r.Center.ToVector2(), DigUiPalette.Ink * alpha, FitScale(text, r.Width - 30, 2));
            }
        }

        public void Text(string text, Vector2 at, Color color, int scale = 2, bool shadow = true) =>
            Font.Draw(Batch, text, at, color, scale, shadow ? DigUiPalette.Shadow * (color.A / 255f) : (Color?)null);

        public void TextCentered(string text, Vector2 center, Color color, int scale = 2, bool shadow = true) =>
            Font.DrawCentered(Batch, text, center, color, scale, shadow ? DigUiPalette.Shadow * (color.A / 255f) : (Color?)null);

        public void TextRight(string text, Vector2 topRight, Color color, int scale = 2, bool shadow = true) =>
            Font.DrawRight(Batch, text, topRight, color, scale, shadow ? DigUiPalette.Shadow * (color.A / 255f) : (Color?)null);

        /// <summary>Largest integer scale (from <paramref name="preferred"/> down to 1) at which the text fits the width.</summary>
        public static int FitScale(string text, float width, int preferred)
        {
            for (int s = preferred; s > 1; s--)
                if (DigPixelFont.Measure(text, s).X <= width) return s;
            return 1;
        }
    }
}
