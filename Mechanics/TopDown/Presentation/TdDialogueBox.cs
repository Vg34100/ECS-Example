using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dialogue.Data;
using ECS_Base.Mechanics.Dialogue.Presentation;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.TopDown.Presentation
{
    /// <summary>
    /// The dialogue box (round 4): a framed panel, a portrait with the speaker's expression, a name plate in the speaker's
    /// color, rich text typed out (shake, wave, colored and erased words), page pips, and a bouncing arrow once the page is
    /// done. Draws inside the HUD batch (RenderResolution.Matrix, UIFonts).
    /// </summary>
    public sealed class TdDialogueBox
    {
        private const float W = 1280f, H = 720f;
        private const float TextScale = 1.25f, LineHeight = 34f;
        private static readonly Color Paper = new Color(244, 236, 214), Frame = new Color(206, 172, 112), FrameDark = new Color(120, 92, 58),
            Fill = new Color(26, 22, 32, 240), Gold = new Color(255, 214, 110);

        /// <summary>Name plate color per portrait id (others gold).</summary>
        public static readonly Dictionary<string, Color> PlateColors = new Dictionary<string, Color>
        {
            ["ansel"] = new Color(130, 150, 200), ["moll"] = new Color(230, 170, 90), ["tamsin"] = new Color(130, 200, 140),
            ["warden"] = new Color(190, 200, 230), ["hush"] = new Color(170, 176, 190), ["lamp"] = new Color(255, 210, 110),
            ["reeve"] = new Color(200, 100, 90), ["dilly"] = new Color(240, 200, 90), ["gran"] = new Color(180, 150, 210),
            ["mossling"] = new Color(140, 210, 100), ["hob"] = new Color(190, 150, 100), ["vey"] = new Color(110, 190, 180),
            ["kit"] = new Color(240, 200, 80), ["beast"] = new Color(200, 170, 130), ["sign"] = new Color(190, 150, 100),
            ["changeling-fern"] = new Color(150, 210, 110), ["changeling-soot"] = new Color(150, 140, 200), ["changeling-burl"] = new Color(226, 206, 160),
        };

        /// <summary>Named colors usable in {c:name} tags.</summary>
        public static Color? NamedColor(string name) => name switch
        {
            "gold" or "yellow" => Gold,
            "red" => new Color(240, 110, 100),
            "blue" => new Color(130, 180, 250),
            "green" => new Color(140, 220, 120),
            "grey" or "gray" or "hush" => new Color(170, 172, 182),
            "warm" or "orange" => new Color(250, 170, 90),
            "lamp" => new Color(255, 226, 140),
            "pink" => new Color(240, 150, 180),
            _ => null,
        };

        private readonly TdPaint _p;
        private readonly SpriteFont _font;
        private TdDialogue _laidFor;
        private int _laidPage = -1;
        private List<PlacedGlyph> _layout;
        private int _lines;

        public TdDialogueBox(TdPaint paint, SpriteFont font) { _p = paint; _font = font; }

        public void Draw(SpriteBatch batch, TdDialogue d, float clock)
        {
            if (d == null || d.Pages == null || d.Page >= d.Pages.Length) return;
            d.EnsureTyping();
            int page = d.Page;
            string portrait = d.PortraitOf(page);
            bool hasFace = TdPortraits.Has(portrait);
            float x = 100, w = W - 200, h = 196, y = H - h - 22;

            // frame: dark fill, double border, corner studs
            _p.Rect(x + 6, y + 8, w, h, new Color(0, 0, 0, 110));
            _p.Rect(x, y, w, h, Fill);
            _p.Outline(x, y, w, h, FrameDark, 5f);
            _p.Outline(x + 3, y + 3, w - 6, h - 6, Frame, 2f);
            foreach (var (cx, cy) in new[] { (x, y), (x + w, y), (x, y + h), (x + w, y + h) })
            {
                _p.Rect(cx - 7, cy - 7, 14, 14, FrameDark);
                _p.Rect(cx - 4, cy - 4, 8, 8, Frame);
            }

            float textX = x + 30;
            if (hasFace)
            {
                float side = 148, px = x + 24, py = y + (h - side) / 2f;
                _p.Rect(px - 6, py - 6, side + 12, side + 12, FrameDark);
                _p.Rect(px - 3, py - 3, side + 6, side + 6, Frame);
                _p.Rect(px, py, side, side, new Color(48, 44, 58));
                _p.Rect(px, py + side * 0.62f, side, side * 0.38f, new Color(40, 36, 48));
                TdPortraits.Draw(_p, portrait, d.ExpressionOf(page), new Vector2(px, py), side, clock);
                textX = px + side + 30;
            }

            // name plate on the top edge
            string name = d.NameOf(page);
            if (!string.IsNullOrEmpty(name))
            {
                var plate = portrait != null && PlateColors.TryGetValue(portrait, out var pc) ? pc : Gold;
                var size = UIFonts.Measure(_font, name, 1.1f);
                float nx = textX - 12, ny = y - 22, nw = size.X + 30, nh = 38;
                _p.Rect(nx + 4, ny + 4, nw, nh, new Color(0, 0, 0, 120));
                _p.Rect(nx, ny, nw, nh, TdPaint.Shade(plate, 0.38f));
                _p.Outline(nx, ny, nw, nh, plate, 3f);
                UIFonts.DrawString(batch, _font, name, new Vector2(nx + 15, ny + 7), plate, 1.1f);
            }

            // text
            float textW = x + w - 36 - textX;
            if (_laidFor != d || _laidPage != page)
            {
                _laidFor = d;
                _laidPage = page;
                _layout = RichTextLayout.Wrap(d.Typer.Text, s => UIFonts.Measure(_font, s, TextScale).X, textW, out _lines);
            }
            RichTextDrawer.Draw(batch, _font, d.Typer.Text, _layout, d.Typer.Shown, new Vector2(textX, y + 34), TextScale, LineHeight, Paper,
                NamedColor, clock, _p.Pixel, new Color(0, 0, 0, 150));

            // page pips + "next" arrow
            int pages = d.Pages.Length;
            if (pages > 1)
                for (int i = 0; i < pages; i++)
                    _p.Rect(x + w - 30 - (pages - i) * 14, y + h - 22, 8, 8, i <= page ? Frame : new Color(70, 62, 70));
            if (d.Typer.Done)
            {
                float bounce = MathF.Abs(MathF.Sin(clock * 5f)) * 5f;
                float ax = x + w - 38, ay = y + h - 50 + bounce;
                bool last = page >= pages - 1;
                for (int r = 0; r < 7; r++)
                {
                    float half = last ? 6 - Math.Abs(r - 3) : 7 - r;
                    _p.Rect(ax - half, ay + r * 1.6f, half * 2, 1.6f, Gold);
                }
            }
        }
    }
}
