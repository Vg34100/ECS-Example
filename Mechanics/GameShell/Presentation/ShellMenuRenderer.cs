using System;
using ECS_Base.Mechanics.GameShell.Data;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.UI.Pixel;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.GameShell.Presentation
{
    /// <summary>
    /// Draws a <see cref="ShellMenuView"/> with a <see cref="ShellSkin"/>: backdrop, a panel body drawn in code (wood,
    /// bubble, storybook page, framed), a title header, rows (buttons, sliders, toggles, choices, section labels), an
    /// animated cursor, a detail line and key hints. Everything snaps to the skin pixel, so it stays crisp in the pixel-UI
    /// layer. Call between the game's own SpriteBatch.Begin (with RenderResolution.Matrix) and End.
    /// Layout is pure (<see cref="Layout"/>) and tested.
    /// </summary>
    public static class ShellMenuRenderer
    {
        /// <summary>Panel, header and row rectangles for a view (virtual pixels).</summary>
        public readonly struct ShellLayout
        {
            public readonly Rectangle Panel, Header;
            public readonly int RowsTop, RowHeight, RowLeft, RowWidth;
            public ShellLayout(Rectangle panel, Rectangle header, int rowsTop, int rowHeight, int rowLeft, int rowWidth)
            {
                Panel = panel; Header = header; RowsTop = rowsTop; RowHeight = rowHeight; RowLeft = rowLeft; RowWidth = rowWidth;
            }
            public Rectangle Row(int i) => new Rectangle(RowLeft, RowsTop + i * RowHeight, RowWidth, RowHeight);
        }

        /// <summary>Skin colors are straight alpha (r, g, b, a); SpriteBatch wants premultiplied.</summary>
        public static Color Pre(Color c) => c.A == 255 ? c : Color.FromNonPremultiplied(c.R, c.G, c.B, c.A);

        /// <summary>The same color with its alpha scaled (still straight alpha).</summary>
        public static Color Fade(Color c, float f) => new Color(c.R, c.G, c.B, (int)Math.Clamp(c.A * f, 0f, 255f));

        public static int Snap(float v, int unit) => unit <= 1 ? (int)MathF.Round(v) : (int)MathF.Round(v / unit) * unit;

        public static ShellLayout Layout(ShellSkin skin, ShellMenuView view)
        {
            int u = Math.Max(1, skin.Unit);
            int width = Snap(view.Width > 0 ? view.Width : skin.Width, u);
            int rowH = Snap(skin.RowHeight, u);
            int rows = view.Rows.Count;
            int detail = string.IsNullOrEmpty(view.Detail) ? 0 : Snap(rowH * .8f, u);
            int height = Snap(skin.HeaderHeight + rows * rowH + detail + skin.Padding, u);
            int x = Snap(640 - width / 2f, u);
            int y = Snap(view.CenterY - height / 2f, u);
            y = Math.Max(skin.Header is ShellHeader.HangingSign ? 60 : 24, y);
            var panel = new Rectangle(x, y, width, height);
            Rectangle header;
            int titleW = Math.Min(width - 4 * u, Snap(Math.Max(220, width * .5f), u));
            switch (skin.Header)
            {
                case ShellHeader.HangingSign: header = new Rectangle(Snap(640 - titleW / 2f, u), y - 22 * u, titleW, 22 * u); break;
                case ShellHeader.Badge: header = new Rectangle(Snap(640 - titleW / 2f, u), y - 12 * u, titleW, 24 * u); break;
                case ShellHeader.Ribbon: header = new Rectangle(Snap(640 - titleW / 2f, u), y - 10 * u, titleW, 24 * u); break;
                case ShellHeader.Plaque: header = new Rectangle(Snap(640 - titleW / 2f, u), y - 10 * u, titleW, 22 * u); break;
                default: header = new Rectangle(x, y, width, skin.HeaderHeight); break;
            }
            int left = x + Snap(skin.Padding, u);
            return new ShellLayout(panel, header, y + Snap(skin.HeaderHeight, u), rowH, left, width - 2 * (left - x));
        }

        // ------------------------------------------------------------------ drawing

        private sealed class Ctx
        {
            public SpriteBatch Batch;
            public Texture2D White;
            public SpriteFont Font;
            public ShellSkin Skin;
            public int U;
            public void Rect(int x, int y, int w, int h, Color c) { if (w > 0 && h > 0 && c.A > 0) Batch.Draw(White, new Rectangle(x, y, w, h), Pre(c)); }
            public void Frame(Rectangle r, int t, Color c)
            {
                Rect(r.X, r.Y, r.Width, t, c); Rect(r.X, r.Bottom - t, r.Width, t, c);
                Rect(r.X, r.Y + t, t, r.Height - 2 * t, c); Rect(r.Right - t, r.Y + t, t, r.Height - 2 * t, c);
            }
            /// <summary>A rectangle with stair-stepped corners (radius in skin pixels).</summary>
            public void Rounded(Rectangle r, int radius, Color c)
            {
                if (radius <= 0) { Rect(r.X, r.Y, r.Width, r.Height, c); return; }
                for (int i = 0; i < radius; i++)
                {
                    int inset = Inset(radius, i) * U;
                    Rect(r.X + inset, r.Y + i * U, r.Width - 2 * inset, U, c);
                    Rect(r.X + inset, r.Bottom - (i + 1) * U, r.Width - 2 * inset, U, c);
                }
                Rect(r.X, r.Y + radius * U, r.Width, r.Height - 2 * radius * U, c);
            }
            /// <summary>A one-skin-pixel outline with cut corners (pairs with <see cref="Rounded"/> radius 3-4).</summary>
            public void RoundedOutline(Rectangle r, Color c)
            {
                int k = 3 * U;
                Rect(r.X + k, r.Y, r.Width - 2 * k, U, c);
                Rect(r.X + k, r.Bottom - U, r.Width - 2 * k, U, c);
                Rect(r.X, r.Y + k, U, r.Height - 2 * k, c);
                Rect(r.Right - U, r.Y + k, U, r.Height - 2 * k, c);
                foreach (var (cx, cy, dx, dy) in new[] { (r.X, r.Y, 1, 1), (r.Right - U, r.Y, -1, 1), (r.X, r.Bottom - U, 1, -1), (r.Right - U, r.Bottom - U, -1, -1) })
                {
                    Rect(cx + dx * U, cy + dy * 2 * U, U, U, c);
                    Rect(cx + dx * 2 * U, cy + dy * U, U, U, c);
                }
            }

            public static int Inset(int radius, int row)
            {
                float dy = radius - row - .5f;
                return (int)MathF.Ceiling(radius - MathF.Sqrt(Math.Max(0f, radius * radius - dy * dy)));
            }
            /// <summary>Draws a pixel mask ('#' = color a, '+' = color b) with its top-left at (x, y), one skin pixel per cell.</summary>
            public void Mask(string[] rows, int x, int y, Color a, Color b, int px = 0)
            {
                int p = px > 0 ? px : U;
                for (int j = 0; j < rows.Length; j++)
                    for (int i = 0; i < rows[j].Length; i++)
                    {
                        char ch = rows[j][i];
                        if (ch == '#') Rect(x + i * p, y + j * p, p, p, a);
                        else if (ch == '+') Rect(x + i * p, y + j * p, p, p, b);
                    }
            }

            public Vector2 Measure(string text, float scale, bool title = false)
            {
                text ??= string.Empty;
                if (UIFonts.PixelFace == null && Skin.Face != null)
                {
                    var size = Skin.Face.Measure(text);
                    int k = FaceMultiple(scale, title);
                    return new Vector2(size.X, size.Y) * (Skin.FacePixel * k);
                }
                return UIFonts.Measure(Font, text, scale);
            }

            private int FaceMultiple(float scale, bool title) => title ? 2 : Math.Max(1, (int)MathF.Round(scale / Skin.TextScale));

            public void Text(string text, float x, float y, float scale, Color color, float align = 0f, bool shadow = true, bool title = false)
            {
                if (string.IsNullOrEmpty(text) || color.A == 0) return;
                if (Skin.UpperCase) text = text.ToUpperInvariant();
                var size = Measure(text, scale, title);
                float px = MathF.Round(x - size.X * align), py = MathF.Round(y);
                if (shadow && Skin.TextShadow.A > 0) Draw(text, px + U, py + U, scale, Skin.TextShadow, title);
                Draw(text, px, py, scale, color, title);
            }

            private void Draw(string text, float x, float y, float scale, Color color, bool title)
            {
                if (UIFonts.PixelFace == null && Skin.Face != null)
                {
                    int perFontPixel = Math.Max(1, (int)MathF.Round(Skin.FacePixel * FaceMultiple(scale, title) * RenderResolution.Scale));
                    PixelFontRenderer.Draw(Batch, Skin.Face, text, new Vector2(x, y), Pre(color), perFontPixel, RenderResolution.Scale);
                    return;
                }
                UIFonts.DrawString(Batch, Font, text, new Vector2(x, y), Pre(color), scale);
            }
        }

        /// <summary>Draws the view. <paramref name="time"/> (seconds) animates the cursor.</summary>
        public static void Draw(SpriteBatch batch, SpriteFont font, ShellSkin skin, ShellMenuView view, float time)
        {
            if (batch == null || skin == null || view == null) return;
            var c = new Ctx { Batch = batch, White = WhitePixel.For(batch.GraphicsDevice), Font = font, Skin = skin, U = Math.Max(1, skin.Unit) };
            var layout = Layout(skin, view);
            int u = c.U;
            if (view.Backdrop) c.Rect(0, 0, 1280, 720, view.OverTitle ? skin.BackdropTitle : skin.Backdrop);

            Panel(c, layout.Panel);
            // No title (e.g. a title screen that draws its own logo): skip the header plate, else it shows as an empty bar.
            if (!string.IsNullOrWhiteSpace(view.Title)) HeaderArt(c, layout, view.Title);

            float textH = c.Measure("Ag", skin.TextScale).Y;
            for (int i = 0; i < view.Rows.Count; i++)
            {
                var row = view.Rows[i];
                var r = layout.Row(i);
                bool sel = i == view.Selected && row.Enabled && row.Kind != ShellRowKind.Label;
                var band = new Rectangle(r.X, r.Y + u, r.Width, r.Height - 2 * u);
                if (sel) Selection(c, band);
                float ty = r.Y + (r.Height - textH) / 2f;
                if (row.Kind == ShellRowKind.Label)
                {
                    c.Text(row.Label, r.X + 2 * u, ty, skin.TextScale * .85f, skin.TextDim, 0f, false);
                    c.Rect(r.X, r.Bottom - 2 * u, r.Width, u, skin.Detail);
                    continue;
                }
                var color = !row.Enabled ? Fade(skin.TextDim, .6f) : sel ? skin.SelectText : skin.Text;
                bool centered = view.CenteredRows || row.Centered;
                if (centered) c.Text(row.Label, r.Center.X, ty, skin.TextScale, color, .5f);
                else c.Text(row.Label, r.X + 6 * u, ty, skin.TextScale, color);
                if (sel && skin.Cursor != ShellCursor.None)
                {
                    float labelLeft = centered ? r.Center.X - c.Measure(skin.UpperCase ? row.Label.ToUpperInvariant() : row.Label, skin.TextScale).X / 2f : r.X + 6 * u;
                    Cursor(c, (int)labelLeft - 12 * u, r.Y + r.Height / 2, time);
                }
                if (!centered) Value(c, row, r, sel, ty, time);
            }

            if (!string.IsNullOrEmpty(view.Detail))
            {
                int y = layout.RowsTop + view.Rows.Count * layout.RowHeight;
                c.Text(view.Detail, 640, y + u * 3, skin.HintScale, skin.TextDim, .5f, false);
            }
            if (!string.IsNullOrEmpty(view.Hint))
            {
                float hy = Math.Min(690f, layout.Panel.Bottom + 16f);
                if (layout.Panel.Bottom > 640) hy = 690f;
                c.Text(view.Hint, 640, hy, skin.HintScale, skin.Hint, .5f);
            }
        }

        private static void Value(Ctx c, ShellViewRow row, Rectangle r, bool sel, float ty, float time)
        {
            var skin = c.Skin;
            int u = c.U;
            int right = r.Right - 6 * u;
            switch (row.Kind)
            {
                case ShellRowKind.Slider:
                {
                    int segs = 10, lit = (int)MathF.Round(Math.Clamp(row.Amount, 0f, 1f) * segs);
                    int size = 7 * u, gap = 2 * u, cy = r.Y + r.Height / 2;
                    int x0 = right - segs * (size + gap) + gap;
                    var on = sel ? skin.Accent : skin.Text;
                    if (skin.Slider == ShellSliderStyle.Bar)
                    {
                        int w = segs * (size + gap) - gap, h = 4 * u;
                        c.Rect(x0, cy - h / 2, w, h, skin.SliderOff);
                        c.Rect(x0, cy - h / 2, w * lit / segs, h, on);
                        for (int s = 1; s < segs; s++) c.Rect(x0 + s * (size + gap) - gap / 2 - u / 2, cy - h / 2, Math.Max(1, u / 2), h, Fade(skin.SliderOff, .8f));
                        int knob = x0 + w * lit / segs;
                        c.Rounded(new Rectangle(knob - 3 * u, cy - 5 * u, 6 * u, 10 * u), 2, skin.EdgeDark);
                        c.Rounded(new Rectangle(knob - 2 * u, cy - 4 * u, 4 * u, 8 * u), 1, on);
                    }
                    else
                        for (int s = 0; s < segs; s++)
                        {
                            var box = new Rectangle(x0 + s * (size + gap), cy - size / 2, size, size);
                            var col = s < lit ? on : skin.SliderOff;
                            if (skin.Slider == ShellSliderStyle.Dots) c.Rounded(box, 3, col);
                            else c.Rect(box.X, box.Y, box.Width, box.Height, col);
                        }
                    break;
                }
                case ShellRowKind.Toggle:
                {
                    bool onState = row.Amount >= .5f;
                    int w = 18 * u, h = 9 * u, cy = r.Y + r.Height / 2;
                    var pill = new Rectangle(right - w, cy - h / 2, w, h);
                    c.Rounded(pill, 4, skin.EdgeDark);
                    c.Rounded(new Rectangle(pill.X + u, pill.Y + u, pill.Width - 2 * u, pill.Height - 2 * u), 3, onState ? skin.Accent : skin.SliderOff);
                    int knobX = onState ? pill.Right - 8 * u : pill.X + u;
                    c.Rounded(new Rectangle(knobX, pill.Y + u, 7 * u, 7 * u), 3, skin.EdgeLight);
                    c.Text(onState ? "ON" : "OFF", pill.X - 4 * u, ty, skin.TextScale * .85f, sel ? skin.SelectText : skin.TextDim, 1f, false);
                    break;
                }
                case ShellRowKind.Choice:
                {
                    string v = row.Value ?? string.Empty;
                    var col = sel ? skin.SelectText : skin.Value;
                    if (sel)
                    {
                        float nudge = MathF.Round(MathF.Sin(time * 6f) * .5f + .5f) * u;
                        var vw = c.Measure(skin.UpperCase ? v.ToUpperInvariant() : v, skin.TextScale).X;
                        Arrow(c, right - (int)vw - 14 * u - (int)nudge, r.Y + r.Height / 2, -1, col);
                        Arrow(c, right - 4 * u + (int)nudge, r.Y + r.Height / 2, 1, col);
                        c.Text(v, right - 8 * u, ty, skin.TextScale, col, 1f);
                    }
                    else c.Text(v, right, ty, skin.TextScale, col, 1f);
                    break;
                }
                default:
                    if (!string.IsNullOrEmpty(row.Value)) c.Text(row.Value, right, ty, skin.TextScale * .9f, sel ? skin.SelectText : skin.TextDim, 1f);
                    break;
            }
        }

        private static void Arrow(Ctx c, int x, int cy, int dir, Color color)
        {
            int u = c.U;
            for (int i = 0; i < 4; i++)
            {
                int h = (4 - i) * 2 - 1;
                int col = dir > 0 ? x + i * u : x + (3 - i) * u;
                c.Rect(col, cy - h * u / 2 - u / 2, u, h * u, color);
            }
        }

        // ------------------------------------------------------------------ panel bodies

        private static void Panel(Ctx c, Rectangle p)
        {
            var s = c.Skin;
            int u = c.U;
            switch (s.Shape)
            {
                case ShellPanelShape.Wood:
                {
                    c.Rect(p.X + 3 * u, p.Y + 3 * u, p.Width, p.Height, s.Shadow);
                    // Plank frame: dark outline, wood fill with grain streaks, nails in the corners.
                    c.Rounded(p, 2, s.EdgeDark);
                    var wood = new Rectangle(p.X + u, p.Y + u, p.Width - 2 * u, p.Height - 2 * u);
                    c.Rounded(wood, 1, s.Edge);
                    for (int y = wood.Y + 2 * u, k = 0; y < wood.Bottom - u; y += 3 * u, k++)
                    {
                        int seed = (k * 37) % 11;
                        c.Rect(wood.X + (2 + seed) * u, y, wood.Width / 3, u, Fade(s.EdgeLight, .35f));
                        c.Rect(wood.X + wood.Width / 2 + seed * u, y + u, wood.Width / 4, u, Fade(s.EdgeDark, .25f));
                    }
                    int border = 6 * u;
                    var paper = new Rectangle(p.X + border, p.Y + border, p.Width - 2 * border, p.Height - 2 * border);
                    c.Rect(paper.X - u, paper.Y - u, paper.Width + 2 * u, paper.Height + 2 * u, Fade(s.EdgeDark, .8f));
                    c.Rect(paper.X, paper.Y, paper.Width, paper.Height, s.PanelFill);
                    c.Rect(paper.X, paper.Y, paper.Width, 2 * u, s.PanelFill2);
                    for (int y = paper.Y + 14 * u; y < paper.Bottom - 4 * u; y += 12 * u) c.Rect(paper.X + 4 * u, y, paper.Width - 8 * u, u, s.Detail);
                    foreach (var (nx, ny) in new[] { (p.X + 2 * u, p.Y + 2 * u), (p.Right - 4 * u, p.Y + 2 * u), (p.X + 2 * u, p.Bottom - 4 * u), (p.Right - 4 * u, p.Bottom - 4 * u) })
                    {
                        c.Rect(nx, ny, 2 * u, 2 * u, s.EdgeDark);
                        c.Rect(nx, ny, u, u, s.Accent);
                    }
                    break;
                }
                case ShellPanelShape.Bubble:
                {
                    c.Rounded(new Rectangle(p.X + 4 * u, p.Y + 4 * u, p.Width, p.Height), 6, s.Shadow);
                    c.Rounded(p, 6, s.EdgeDark);
                    var body = new Rectangle(p.X + u, p.Y + u, p.Width - 2 * u, p.Height - 2 * u);
                    c.Rounded(body, 5, s.Edge);
                    var inner = new Rectangle(body.X + 2 * u, body.Y + 2 * u, body.Width - 4 * u, body.Height - 4 * u);
                    c.Rounded(inner, 4, s.PanelFill);
                    // Soft two-band gradient and a glossy top line (late-90s 3D menu bevel).
                    c.Rounded(new Rectangle(inner.X, inner.Bottom - 10 * u, inner.Width, 10 * u), 4, s.PanelFill2);
                    c.Rect(inner.X + 4 * u, inner.Y + u, inner.Width - 8 * u, u, Fade(s.EdgeLight, .55f));
                    c.Rect(body.X + 5 * u, body.Bottom - u, body.Width - 10 * u, u, Fade(s.EdgeDark, .5f));
                    break;
                }
                case ShellPanelShape.Storybook:
                {
                    c.Rect(p.X + 3 * u, p.Y + 4 * u, p.Width, p.Height, s.Shadow);
                    // A page with scalloped top and bottom edges and a colored border.
                    int bump = 8 * u;
                    for (int x = p.X; x < p.Right; x += bump)
                    {
                        int w = Math.Min(bump, p.Right - x);
                        c.Rounded(new Rectangle(x, p.Y - 2 * u, w, 6 * u), 2, s.EdgeDark);
                        c.Rounded(new Rectangle(x, p.Bottom - 4 * u, w, 6 * u), 2, s.EdgeDark);
                        c.Rounded(new Rectangle(x + u, p.Y - u, w - 2 * u, 4 * u), 2, s.Edge);
                        c.Rounded(new Rectangle(x + u, p.Bottom - 3 * u, w - 2 * u, 4 * u), 2, s.Edge);
                    }
                    c.Rect(p.X, p.Y, p.Width, p.Height, s.EdgeDark);
                    c.Rect(p.X + u, p.Y + u, p.Width - 2 * u, p.Height - 2 * u, s.Edge);
                    var page = new Rectangle(p.X + 4 * u, p.Y + 3 * u, p.Width - 8 * u, p.Height - 6 * u);
                    c.Rect(page.X, page.Y, page.Width, page.Height, s.PanelFill);
                    c.Rect(page.X, page.Bottom - 6 * u, page.Width, 6 * u, s.PanelFill2);
                    // Dotted stitch inside the page edge.
                    for (int x = page.X + 3 * u; x < page.Right - 3 * u; x += 4 * u)
                    {
                        c.Rect(x, page.Y + 2 * u, 2 * u, u, s.Detail);
                        c.Rect(x, page.Bottom - 3 * u, 2 * u, u, s.Detail);
                    }
                    for (int y = page.Y + 5 * u; y < page.Bottom - 5 * u; y += 4 * u)
                    {
                        c.Rect(page.X + 2 * u, y, u, 2 * u, s.Detail);
                        c.Rect(page.Right - 3 * u, y, u, 2 * u, s.Detail);
                    }
                    break;
                }
                case ShellPanelShape.Framed:
                {
                    c.Rect(p.X + 3 * u, p.Y + 3 * u, p.Width, p.Height, s.Shadow);
                    c.Rect(p.X, p.Y, p.Width, p.Height, s.EdgeDark);
                    c.Rect(p.X + u, p.Y + u, p.Width - 2 * u, p.Height - 2 * u, s.PanelFill);
                    c.Rect(p.X + u, p.Bottom - 8 * u, p.Width - 2 * u, 7 * u, s.PanelFill2);
                    // Double gold border with corner studs.
                    c.Frame(new Rectangle(p.X + 2 * u, p.Y + 2 * u, p.Width - 4 * u, p.Height - 4 * u), u, s.Edge);
                    c.Frame(new Rectangle(p.X + 4 * u, p.Y + 4 * u, p.Width - 8 * u, p.Height - 8 * u), u, Fade(s.Edge, .6f));
                    foreach (var (cx, cy) in new[] { (p.X + 3 * u, p.Y + 3 * u), (p.Right - 3 * u, p.Y + 3 * u), (p.X + 3 * u, p.Bottom - 3 * u), (p.Right - 3 * u, p.Bottom - 3 * u) })
                    {
                        c.Mask(Diamond, cx - 3 * u, cy - 3 * u, s.EdgeLight, s.Edge);
                    }
                    // A thin ornament line under the header.
                    break;
                }
                default:
                    c.Rect(p.X, p.Y, p.Width, p.Height, s.PanelFill);
                    c.Frame(p, Math.Max(2, u), s.Edge);
                    break;
            }
        }

        private static readonly string[] Diamond = { "...#...", "..#+#..", ".#+++#.", "#+++++#", ".#+++#.", "..#+#..", "...#..." };

        private static void HeaderArt(Ctx c, ShellLayout layout, string title)
        {
            var s = c.Skin;
            int u = c.U;
            var h = layout.Header;
            float titleH = c.Measure("A", s.TitleScale, true).Y;
            switch (s.Header)
            {
                case ShellHeader.HangingSign:
                {
                    // Two ropes from above, a plank sign with a darker rim.
                    int ropeTop = h.Y - 14 * u;
                    foreach (int rx in new[] { h.X + 10 * u, h.Right - 12 * u })
                    {
                        c.Rect(rx, ropeTop, 2 * u, h.Y - ropeTop + 2 * u, s.TitleEdge);
                        c.Rect(rx, ropeTop, u, h.Y - ropeTop + 2 * u, s.Detail);
                    }
                    c.Rounded(h, 2, s.TitleEdge);
                    c.Rounded(new Rectangle(h.X + u, h.Y + u, h.Width - 2 * u, h.Height - 2 * u), 1, s.TitleBack);
                    c.Rect(h.X + 3 * u, h.Y + h.Height / 2, h.Width - 6 * u, u, Fade(s.TitleEdge, .35f));
                    c.Text(title, h.Center.X, h.Center.Y - titleH / 2f, s.TitleScale, s.Title, .5f, true, true);
                    break;
                }
                case ShellHeader.Badge:
                {
                    c.Rounded(new Rectangle(h.X + 2 * u, h.Y + 3 * u, h.Width, h.Height), 8, s.Shadow);
                    c.Rounded(h, 8, s.TitleEdge);
                    c.Rounded(new Rectangle(h.X + u, h.Y + u, h.Width - 2 * u, h.Height - 2 * u), 7, s.TitleBack);
                    c.Rect(h.X + 8 * u, h.Y + 2 * u, h.Width - 16 * u, u, Fade(s.EdgeLight, .5f));
                    c.Text(title, h.Center.X, h.Center.Y - titleH / 2f, s.TitleScale, s.Title, .5f, true, true);
                    break;
                }
                case ShellHeader.Ribbon:
                {
                    // Tails behind, folded corners, the band in front.
                    int tail = 12 * u;
                    var left = new Rectangle(h.X - tail + 2 * u, h.Y + 6 * u, tail, h.Height - 4 * u);
                    var right = new Rectangle(h.Right - 2 * u, h.Y + 6 * u, tail, h.Height - 4 * u);
                    foreach (var t in new[] { left, right })
                    {
                        c.Rect(t.X, t.Y, t.Width, t.Height, s.TitleEdge);
                        c.Rect(t.X + u, t.Y + u, t.Width - 2 * u, t.Height - 2 * u, Fade(s.TitleBack, .8f));
                    }
                    for (int i = 0; i < 4; i++) // V notches cut into the tail ends
                    {
                        c.Rect(left.X, left.Center.Y - (4 - i) * u, (i + 1) * u, u, Color.Transparent);
                    }
                    c.Rect(h.X, h.Y, h.Width, h.Height, s.TitleEdge);
                    c.Rect(h.X + u, h.Y + u, h.Width - 2 * u, h.Height - 2 * u, s.TitleBack);
                    c.Rect(h.X + u, h.Y + 2 * u, h.Width - 2 * u, u, Fade(s.EdgeLight, .45f));
                    c.Text(title, h.Center.X, h.Center.Y - titleH / 2f, s.TitleScale, s.Title, .5f, true, true);
                    break;
                }
                case ShellHeader.Plaque:
                {
                    // Notched plaque: corners cut, a rule each side of the title.
                    c.Rect(h.X + 2 * u, h.Y, h.Width - 4 * u, h.Height, s.TitleEdge);
                    c.Rect(h.X, h.Y + 2 * u, h.Width, h.Height - 4 * u, s.TitleEdge);
                    c.Rect(h.X + 3 * u, h.Y + u, h.Width - 6 * u, h.Height - 2 * u, s.TitleBack);
                    c.Rect(h.X + u, h.Y + 3 * u, h.Width - 2 * u, h.Height - 6 * u, s.TitleBack);
                    c.Frame(new Rectangle(h.X + 3 * u, h.Y + 3 * u, h.Width - 6 * u, h.Height - 6 * u), u, Fade(s.Edge, .5f));
                    c.Text(title, h.Center.X, h.Center.Y - titleH / 2f, s.TitleScale, s.Title, .5f, true, true);
                    break;
                }
                default:
                    c.Text(title, h.Center.X, h.Y + (s.HeaderHeight - titleH) / 2f, s.TitleScale, s.Title, .5f, true, true);
                    break;
            }
        }

        private static void Selection(Ctx c, Rectangle band)
        {
            var s = c.Skin;
            int u = c.U;
            switch (s.Shape)
            {
                case ShellPanelShape.Bubble:
                case ShellPanelShape.Storybook:
                    c.Rounded(new Rectangle(band.X + u, band.Y + u, band.Width - 2 * u, band.Height - 2 * u), 3, s.SelectFill);
                    c.RoundedOutline(band, s.SelectEdge);
                    break;
                case ShellPanelShape.Framed:
                    c.Rect(band.X, band.Y, band.Width, band.Height, s.SelectFill);
                    c.Rect(band.X, band.Y, band.Width, u, s.SelectEdge);
                    c.Rect(band.X, band.Bottom - u, band.Width, u, s.SelectEdge);
                    break;
                default:
                    c.Rect(band.X, band.Y, band.Width, band.Height, s.SelectFill);
                    if (s.SelectEdge.A > 0) c.Frame(band, u, s.SelectEdge);
                    break;
            }
        }

        private static readonly string[] LeafMask = { "...##", "..###", ".##+#", "##+##", "#+##.", "+##..", "+...." };
        private static readonly string[] FlowerMask = { ".#.#.", "#####", ".#+#.", "#####", ".#.#." };
        private static readonly string[] StarMask = { "..#..", "..#..", "#####", ".###.", ".#.#.", "#...#" };
        private static readonly string[] SwordMask = { "+......", ".+#....", "..###..", "...####", "..###..", ".+#....", "+......" };

        private static void Cursor(Ctx c, int x, int cy, float time)
        {
            var s = c.Skin;
            int u = c.U;
            int bob = (int)MathF.Round(MathF.Sin(time * 5f) * 1.5f) * u;
            string[] mask = s.Cursor switch
            {
                ShellCursor.Leaf => LeafMask,
                ShellCursor.Flower => FlowerMask,
                ShellCursor.Star => StarMask,
                ShellCursor.Sword => SwordMask,
                _ => null,
            };
            if (mask == null) return;
            int h = mask.Length * u;
            c.Mask(mask, x + bob + u, cy - h / 2 + u, Fade(s.CursorShade, .6f), Fade(s.CursorShade, .6f));
            c.Mask(mask, x + bob, cy - h / 2, s.CursorColor, s.CursorShade);
        }
    }
}
