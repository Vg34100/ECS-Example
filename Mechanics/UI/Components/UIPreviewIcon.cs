using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>How the glyphs of a <see cref="UIPreviewIcon"/> are arranged inside the icon box.</summary>
    public enum UIIconLayout
    {
        /// <summary>One glyph filling the box (Count is ignored).</summary>
        Single,
        /// <summary>Count glyphs side by side; the lead glyph (if any) comes first.</summary>
        Row,
        /// <summary>Count glyphs stacked top to bottom, overlapping slightly (stacked arrows).</summary>
        Column,
        /// <summary>Count glyphs in a row, each one larger than the last.</summary>
        Growing,
        /// <summary>Count horizontal bars stacked vertically, each one longer than the last (left aligned, after the lead).</summary>
        Bars,
        /// <summary>Lead glyph in the middle, Count small glyphs evenly spaced around it.</summary>
        Orbit,
        /// <summary>Count copies of the glyph at the centre, turned by one of <see cref="UIPreviewIcon.Slots"/> steps each (ring segments).</summary>
        Radial,
        /// <summary>Lead glyph in the middle, Count rings around it, each one wider.</summary>
        Concentric
    }

    /// <summary>
    /// A rank-aware menu icon: a shape repeated, scaled or arranged by a count. Prototypes fill it (e.g. one glyph per
    /// upgrade rank); <see cref="Systems.UIOverlayPanelSystem"/> draws it with its smooth preview masks.
    /// </summary>
    public struct UIPreviewIcon
    {
        public UIPreviewShape Shape;
        public int Count;
        public UIIconLayout Layout;
        /// <summary>Overall size multiplier (1 = the icon box).</summary>
        public float Scale;
        /// <summary>Radians applied to every repeated glyph (e.g. turn a triangle to point right).</summary>
        public float Rotation;
        /// <summary>Optional extra glyph: drawn first in Row/Bars, in the middle for Orbit/Radial/Concentric.</summary>
        public UIPreviewShape LeadShape;
        /// <summary>Partial fill from the bottom (0..1); 0 or 1 draws the glyph solid. The rest is drawn dim.</summary>
        public float Fill;
        /// <summary>Radial only: how many segment positions make a full circle (defaults to Count).</summary>
        public int Slots;
        /// <summary>Optional big glyph drawn faintly behind the whole icon with a thin ring (an "evolved"/transformed mark). None = no halo.</summary>
        public UIPreviewShape Halo;

        public UIPreviewIcon(UIPreviewShape shape, int count = 1, UIIconLayout layout = UIIconLayout.Row, float scale = 1f, float rotation = 0f,
            UIPreviewShape leadShape = UIPreviewShape.None, float fill = 0f, int slots = 0)
        {
            Shape = shape; Count = count; Layout = layout; Scale = scale; Rotation = rotation;
            LeadShape = leadShape; Fill = fill; Slots = slots;
        }

        public static UIPreviewIcon Single(UIPreviewShape shape) => new UIPreviewIcon(shape, 1, UIIconLayout.Single);

        /// <summary>True when there is something to draw.</summary>
        public readonly bool IsSet => Shape != UIPreviewShape.None && Count > 0;
    }

    /// <summary>One placed glyph of an icon, in box units: the box spans -1..1 on both axes.</summary>
    public struct UIPreviewGlyph
    {
        public UIPreviewShape Shape;
        public Vector2 Offset;
        /// <summary>Drawn size of the glyph's square mask cell (2 = the whole box). Bars use X as their length.</summary>
        public Vector2 Size;
        public float Rotation;
        public float Fill;
        public UIPreviewGlyph(UIPreviewShape shape, Vector2 offset, Vector2 size, float rotation = 0f, float fill = 0f)
        { Shape = shape; Offset = offset; Size = size; Rotation = rotation; Fill = fill; }
    }

    /// <summary>Pure layout math for <see cref="UIPreviewIcon"/> (no graphics, so it is unit-testable).</summary>
    public static class UIPreviewIconLayout
    {
        /// <summary>Hard cap on repeated glyphs, so a bad count can't flood a card.</summary>
        public const int MaxGlyphs = 12;

        /// <summary>
        /// Fraction of a glyph's square cell its ink really covers horizontally (narrow shapes pack closer in a row)
        /// or vertically (flat shapes stack closer in a column).
        /// </summary>
        public static float InkWidth(UIPreviewShape shape) => shape switch
        {
            UIPreviewShape.Capsule => .5f,
            UIPreviewShape.Slash => .62f,
            UIPreviewShape.Hook => .32f,
            UIPreviewShape.Fork => .8f,
            _ => 1f
        };

        public static float InkHeight(UIPreviewShape shape) => shape switch
        {
            UIPreviewShape.Chevron => .55f,
            UIPreviewShape.Bar => .3f,
            _ => 1f
        };

        /// <summary>Box size of the halo glyph and of its ring (2 = the icon box): a little larger than the icon itself.</summary>
        public const float HaloSize = 2.5f, HaloRingSize = 2.8f;

        /// <summary>The halo behind an icon (big faint glyph, then a thin ring around everything), or none.</summary>
        public static List<UIPreviewGlyph> HaloGlyphs(UIPreviewIcon icon)
        {
            var glyphs = new List<UIPreviewGlyph>(2);
            if (icon.Halo == UIPreviewShape.None) return glyphs;
            glyphs.Add(new UIPreviewGlyph(icon.Halo, Vector2.Zero, new Vector2(HaloSize)));
            glyphs.Add(new UIPreviewGlyph(UIPreviewShape.ThinRing, Vector2.Zero, new Vector2(HaloRingSize)));
            return glyphs;
        }

        public static List<UIPreviewGlyph> Glyphs(UIPreviewIcon icon)
        {
            var glyphs = new List<UIPreviewGlyph>();
            if (!icon.IsSet) return glyphs;
            int count = Math.Clamp(icon.Count, 1, MaxGlyphs);
            float scale = icon.Scale > 0f ? icon.Scale : 1f;
            float fill = icon.Fill;
            bool lead = icon.LeadShape != UIPreviewShape.None;
            switch (icon.Layout)
            {
                case UIIconLayout.Single:
                    glyphs.Add(new UIPreviewGlyph(icon.Shape, Vector2.Zero, new Vector2(2f * scale), icon.Rotation, fill));
                    break;
                case UIIconLayout.Row:
                case UIIconLayout.Growing:
                {
                    // Cell weights: Growing makes glyph k (1-based) k+1 units tall; Row keeps every glyph equal.
                    var weights = new List<(UIPreviewShape shape, float weight, float rotation)>();
                    if (lead) weights.Add((icon.LeadShape, 1f, 0f));
                    for (int i = 0; i < count; i++)
                        weights.Add((icon.Shape, icon.Layout == UIIconLayout.Growing ? (i + 2f) / (count + 1f) : 1f, icon.Rotation));
                    const float gap = .14f; // gap between cells, relative to the cell height
                    float inkTotal = 0f;
                    foreach (var w in weights) inkTotal += w.weight * InkWidth(w.shape) + gap * w.weight;
                    inkTotal -= gap * weights[^1].weight;
                    // Height of a weight-1 cell: fit the row into the box width, but never taller than the single glyph size.
                    float unit = Math.Min(1.45f, 1.92f / inkTotal) * scale;
                    float x = -inkTotal * unit / 2f;
                    foreach (var w in weights)
                    {
                        float size = unit * w.weight;
                        float ink = size * InkWidth(w.shape);
                        glyphs.Add(new UIPreviewGlyph(w.shape, new Vector2(x + ink / 2f, 0f), new Vector2(size), w.rotation, fill));
                        x += ink + gap * size;
                    }
                    break;
                }
                case UIIconLayout.Column:
                {
                    float ink = InkHeight(icon.Shape);
                    float unit = Math.Min(1.45f, 1.92f / (count * ink + (count - 1) * .06f)) * scale;
                    float step = unit * (ink + .06f);
                    float y = -step * (count - 1) / 2f;
                    for (int i = 0; i < count; i++)
                        glyphs.Add(new UIPreviewGlyph(icon.Shape, new Vector2(0f, y + i * step), new Vector2(unit), icon.Rotation, fill));
                    break;
                }
                case UIIconLayout.Bars:
                {
                    float left = -.92f * scale;
                    if (lead)
                    {
                        float leadSize = .8f * scale;
                        glyphs.Add(new UIPreviewGlyph(icon.LeadShape, new Vector2(left + leadSize / 2f, 0f), new Vector2(leadSize), 0f, fill));
                        left += leadSize + .14f * scale;
                    }
                    float available = .92f * scale - left;
                    float thickness = Math.Min(.34f, 1.6f / (count * 1.7f)) * scale;
                    float step = thickness * 1.7f;
                    float y = -step * (count - 1) / 2f;
                    for (int i = 0; i < count; i++)
                    {
                        float length = available * (i + 1f) / count;
                        // Left aligned: bars grow to the right.
                        glyphs.Add(new UIPreviewGlyph(icon.Shape, new Vector2(left + length / 2f, y + i * step), new Vector2(length, thickness)));
                    }
                    break;
                }
                case UIIconLayout.Orbit:
                {
                    if (lead) glyphs.Add(new UIPreviewGlyph(icon.LeadShape, Vector2.Zero, new Vector2(1.0f * scale), 0f, fill));
                    float radius = .78f * scale;
                    float size = Math.Min(.42f, 2.6f / Math.Max(4, count)) * scale;
                    for (int i = 0; i < count; i++)
                    {
                        float angle = -MathF.PI / 2f + MathF.Tau * i / count;
                        glyphs.Add(new UIPreviewGlyph(icon.Shape, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius, new Vector2(size), angle + MathF.PI / 2f + icon.Rotation));
                    }
                    break;
                }
                case UIIconLayout.Radial:
                {
                    int slots = Math.Max(count, icon.Slots > 0 ? icon.Slots : count);
                    if (lead) glyphs.Add(new UIPreviewGlyph(icon.LeadShape, Vector2.Zero, new Vector2(.9f * scale), 0f, fill));
                    for (int i = 0; i < count; i++)
                        glyphs.Add(new UIPreviewGlyph(icon.Shape, Vector2.Zero, new Vector2(2f * scale), icon.Rotation + MathF.Tau * i / slots));
                    break;
                }
                case UIIconLayout.Concentric:
                {
                    float inner = lead ? .5f : .7f;
                    if (lead) glyphs.Add(new UIPreviewGlyph(icon.LeadShape, Vector2.Zero, new Vector2(inner * scale), 0f, fill));
                    for (int i = 0; i < count; i++)
                    {
                        float size = MathHelper.Lerp(inner + .45f, 2f, count == 1 ? 1f : i / (count - 1f)) * scale;
                        glyphs.Add(new UIPreviewGlyph(icon.Shape, Vector2.Zero, new Vector2(size), icon.Rotation));
                    }
                    break;
                }
            }
            return glyphs;
        }
    }
}
