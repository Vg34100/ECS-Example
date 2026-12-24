using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Presentation
{
    /// <summary>The three changeling hero designs (round 4 CHANGELING pitch).</summary>
    public enum TdChangelingDesign : byte { Fern, Soot, Burl }

    /// <summary>
    /// The changeling hero drawn in code at any scale (1 = in the world, ~12 px tall; bigger for the lineup and portraits),
    /// with idle and walk animation, plus the creature shapes it takes (each keeps one mark of the hero so you can tell it
    /// is you). Programmer shapes, but each design has its own silhouette, colors and way of moving.
    /// FERN: a moss sprite with moth-feather ears (curious, skittish). SOOT: a little fox made of shadow (quiet, sly).
    /// BURL: a seedling hiding behind a carved bark mask (stubborn, brave).
    /// </summary>
    public static class TdChangelingArt
    {
        public static readonly TdChangelingDesign[] All = { TdChangelingDesign.Fern, TdChangelingDesign.Soot, TdChangelingDesign.Burl };

        public static string Name(TdChangelingDesign d) => d switch { TdChangelingDesign.Soot => "SOOT", TdChangelingDesign.Burl => "BURL", _ => "FERN" };

        public static string Kind(TdChangelingDesign d) => d switch
        {
            TdChangelingDesign.Soot => "a little fox made of shadow",
            TdChangelingDesign.Burl => "a seedling behind a carved bark mask",
            _ => "a moss sprite with moth-feather ears",
        };

        public static string Personality(TdChangelingDesign d) => d switch
        {
            TdChangelingDesign.Soot => "Quiet and sly. Keeps to the shade, flickers at the edges, curls its tail when it is thinking.",
            TdChangelingDesign.Burl => "Stubborn and brave. Never takes the mask off, so nobody knows its real face. Waddles everywhere.",
            _ => "Curious and skittish. Its ears flatten when it is scared and flutter when it is happy.",
        };

        public static string Id(TdChangelingDesign d) => "changeling-" + Name(d).ToLowerInvariant();

        public static TdChangelingDesign Parse(string text) => (text ?? "").ToLowerInvariant() switch
        {
            "b" or "soot" or "fox" => TdChangelingDesign.Soot,
            "c" or "burl" or "mask" or "seedling" => TdChangelingDesign.Burl,
            _ => TdChangelingDesign.Fern,
        };

        /// <summary>Main color of a design (HUD chips, trails).</summary>
        public static Color Accent(TdChangelingDesign d) => d switch
        {
            TdChangelingDesign.Soot => new Color(40, 36, 52),
            TdChangelingDesign.Burl => new Color(226, 206, 160),
            _ => new Color(120, 180, 90),
        };

        private struct Pen
        {
            public TdPaint P; public Vector2 C; public float S; public bool Faded;
            public Color F(Color c) => Faded ? Grey(c) : c;
            public void R(float x, float y, float w, float h, Color c) => P.Rect(MathF.Round(C.X + x * S), MathF.Round(C.Y + y * S), MathF.Max(1f, MathF.Round(w * S)), MathF.Max(1f, MathF.Round(h * S)), F(c));
            public void E(float x, float y, float rx, float ry, Color c) => P.Ellipse(new Vector2(C.X + x * S, C.Y + y * S), rx * S, ry * S, F(c));
            public void D(float x, float y, float r, Color c) => P.Disc(new Vector2(C.X + x * S, C.Y + y * S), r * S, F(c));
            public void L(float x0, float y0, float x1, float y1, Color c, float t = 1f) => P.Line(new Vector2(C.X + x0 * S, C.Y + y0 * S), new Vector2(C.X + x1 * S, C.Y + y1 * S), F(c), MathF.Max(1f, t * S));
        }

        private static Color Grey(Color c)
        {
            int l = (c.R * 30 + c.G * 59 + c.B * 11) / 100;
            l = (int)(l * 0.8f + 40);
            return new Color(Math.Min(255, l), Math.Min(255, l), Math.Min(255, l + 8), c.A);
        }

        /// <summary>
        /// Draws a design centered on <paramref name="c"/> (body center). <paramref name="walk"/> is the walk clock (0 =
        /// standing: idle animation), <paramref name="scale"/> world pixels per art pixel.
        /// </summary>
        public static void Draw(TdPaint p, TdChangelingDesign d, Vector2 c, Vector2 facing, float walk, float time, float scale = 1f, bool faded = false, string expression = null)
        {
            var pen = new Pen { P = p, C = c, S = scale, Faded = faded };
            if (facing.LengthSquared() < 0.01f) facing = Vector2.UnitY;
            switch (d)
            {
                case TdChangelingDesign.Soot: Soot(pen, facing, walk, time, expression); break;
                case TdChangelingDesign.Burl: Burl(pen, facing, walk, time, expression); break;
                default: Fern(pen, facing, walk, time, expression); break;
            }
        }

        // ------------------------------------------------------------------ FERN: moss sprite, moth-feather ears

        private static void Fern(Pen pen, Vector2 f, float walk, float time, string face)
        {
            bool moving = walk > 0f;
            float hop = moving ? -MathF.Abs(MathF.Sin(walk * 9f)) * 2f : 0f;
            float breathe = moving ? 0f : MathF.Sin(time * 2.2f) * 0.35f;
            bool scared = face is "scared" or "sad";
            float flutter = scared ? 0f : MathF.Sin(time * (moving ? 18f : 5f)) * (moving ? 0.9f : 0.5f);
            var moss = new Color(110, 176, 84);
            var mossDark = new Color(70, 128, 60);
            var ear = new Color(236, 222, 196);
            var earVein = new Color(196, 170, 150);
            pen.E(0, 6, 5, 1.6f, new Color(0, 0, 0, 80));
            float y = hop;
            // feather ears: up and out (flat back along the head when scared)
            float earUp = scared ? 2f : 0f;
            for (int side = -1; side <= 1; side += 2)
            {
                float tipX = side * (scared ? 6.5f : 5.5f + flutter), tipY = y - (scared ? 4f : 9.5f) + earUp * 0.5f;
                pen.L(side * 1.8f, y - 3.5f, tipX, tipY, ear, 2.2f);
                pen.L(side * 2.4f, y - 3.2f, tipX + side * 0.8f, tipY + 2.2f, ear, 1.6f);
                pen.L(side * 1.8f, y - 3.5f, tipX, tipY, earVein, 0.6f);
            }
            // body: round moss with a lighter cap
            pen.E(0, y + 1.5f + breathe * 0.3f, 5.2f, 4.6f + breathe, moss);
            pen.E(0, y - 0.6f, 4f, 2.4f, new Color(140, 204, 104));
            pen.R(-4, y + 4.5f, 8, 1, mossDark);
            for (int i = 0; i < 4; i++) pen.R(-3.5f + i * 2.2f, y - 2.2f + (i % 2) * 0.6f, 0.8f, 0.8f, new Color(170, 220, 130));
            // legs
            float step = moving ? MathF.Sin(walk * 9f) * 1f : 0f;
            pen.R(-2.5f, y + 5.5f - step * 0.5f, 1.2f, 1.6f, new Color(90, 70, 50));
            pen.R(1.3f, y + 5.5f + step * 0.5f, 1.2f, 1.6f, new Color(90, 70, 50));
            // eyes (amber glow), none from behind
            if (f.Y < -0.3f) { pen.R(-1, y + 1, 2, 1, mossDark); return; }
            float ex = MathF.Round(f.X * 1.6f);
            var eye = new Color(255, 196, 80);
            if (face == "happy") { pen.R(-2.6f + ex, y + 0.8f, 1.6f, 0.6f, new Color(60, 40, 20)); pen.R(1f + ex, y + 0.8f, 1.6f, 0.6f, new Color(60, 40, 20)); }
            else
            {
                float eh = face is "surprised" or "scared" ? 2.2f : 1.6f;
                if (f.X > -0.6f) { pen.R(1f + ex, y, 1.6f, eh, eye); pen.R(1.4f + ex, y + 0.3f, 0.6f, 0.6f, Color.White); }
                if (f.X < 0.6f) { pen.R(-2.6f + ex, y, 1.6f, eh, eye); pen.R(-2.2f + ex, y + 0.3f, 0.6f, 0.6f, Color.White); }
                pen.D(ex, y + 0.8f, 4f, eye * 0.08f);
            }
        }

        // ------------------------------------------------------------------ SOOT: shadow fox

        private static void Soot(Pen pen, Vector2 f, float walk, float time, string face)
        {
            bool moving = walk > 0f;
            var ink = new Color(34, 30, 46);
            var inkHi = new Color(66, 60, 90);
            float side = MathF.Abs(f.X) > 0.4f ? MathF.Sign(f.X) : 0f;
            float trot = moving ? MathF.Sin(walk * 14f) : 0f;
            float tailSway = moving ? trot * 1.5f : MathF.Sin(time * 1.6f) * 1.2f;
            pen.E(0, 5.5f, 6, 1.4f, new Color(0, 0, 0, 90));
            // flickering edge wisps rising off the body
            for (int i = 0; i < 4; i++)
            {
                float t = (time * 0.9f + i * 0.27f) % 1f;
                pen.R(-4 + i * 2.5f + MathF.Sin(time * 3 + i) * 0.8f, -3 - t * 6f, 0.9f, 0.9f, ink * (1f - t));
            }
            float bob = moving ? -MathF.Abs(trot) * 0.6f : 0f;
            if (side == 0f)
            {
                // front / back view: compact body, ears up, tail curling to one side
                pen.L(3, 3 + bob, 6 + tailSway, -1 + bob, ink, 2.6f);
                pen.D(6.5f + tailSway, -1.8f + bob, 1.3f, new Color(240, 236, 230));
                pen.E(0, 2.4f + bob, 3.6f, 3.2f, ink);
                pen.E(0, -1.6f + bob, 3f, 2.6f, ink);
                pen.L(-2.2f, -2.5f + bob, -2.8f, -6.4f + bob, ink, 1.8f); pen.L(2.2f, -2.5f + bob, 2.8f, -6.4f + bob, ink, 1.8f);
                pen.R(-2.9f, -5.8f + bob, 0.8f, 1.6f, inkHi); pen.R(2.1f, -5.8f + bob, 0.8f, 1.6f, inkHi);
                float l = moving ? trot : 0f;
                pen.R(-2.2f, 5 + l * 0.6f + bob, 1.2f, 1.4f, ink); pen.R(1, 5 - l * 0.6f + bob, 1.2f, 1.4f, ink);
                if (f.Y >= -0.3f) Eyes(pen, -1.6f, 1.2f, -1.6f + bob, face, new Color(250, 248, 240));
                return;
            }
            // side view: long low body, snout forward, tail streaming back
            float s = side;
            pen.L(-s * 3.5f, 1 + bob, -s * (8.5f + tailSway * 0.4f), -2.5f + tailSway * 0.5f + bob, ink, 2.8f);
            pen.D(-s * (9f + tailSway * 0.4f), -3f + tailSway * 0.5f + bob, 1.4f, new Color(240, 236, 230));
            pen.E(0, 1.8f + bob, 5f, 2.8f, ink);
            pen.E(s * 4f, -1.2f + bob, 2.6f, 2.3f, ink);
            pen.L(s * 5.5f, -0.6f + bob, s * 8f, 0.4f + bob, ink, 1.8f); // snout
            pen.L(s * 3.6f, -2.6f + bob, s * 3.2f, -6.2f + bob, ink, 1.8f); pen.L(s * 5f, -2.4f + bob, s * 5.6f, -5.8f + bob, ink, 1.6f);
            for (int leg = 0; leg < 4; leg++)
            {
                float lx = (leg < 2 ? 2.8f : -2.8f) * s + (leg % 2 == 0 ? 0.8f : -0.8f);
                float ph = moving ? MathF.Sin(walk * 14f + leg * MathF.PI * 0.5f) : 0f;
                pen.R(lx - 0.5f, 3.6f + bob, 1, 2 - ph * 0.6f, ink);
            }
            if (face == "happy") pen.R(s * 4.6f - 0.6f, -1.8f + bob, 1.4f, 0.5f, new Color(250, 248, 240));
            else pen.R(s * 4.6f - 0.4f, -2f + bob, 1.2f, face is "surprised" or "scared" ? 1.4f : 0.8f, new Color(250, 248, 240));
        }

        private static void Eyes(Pen pen, float lx, float rx, float y, string face, Color c)
        {
            if (face == "happy") { pen.R(lx - 0.3f, y + 0.3f, 1.4f, 0.5f, c); pen.R(rx - 0.3f, y + 0.3f, 1.4f, 0.5f, c); return; }
            float h = face is "surprised" or "scared" ? 1.5f : 0.8f;
            pen.R(lx, y, 1.1f, h, c); pen.R(rx, y, 1.1f, h, c);
        }

        // ------------------------------------------------------------------ BURL: masked seedling

        private static void Burl(Pen pen, Vector2 f, float walk, float time, string face)
        {
            bool moving = walk > 0f;
            float tilt = moving ? MathF.Sin(walk * 8f) * 0.9f : 0f; // waddle
            float sway = MathF.Sin(time * (moving ? 7f : 1.8f)) * (moving ? 1.2f : 0.7f);
            var seed = new Color(150, 100, 60);
            var seedDark = new Color(110, 72, 44);
            var mask = new Color(226, 206, 160);
            var leaf = new Color(110, 190, 80);
            pen.E(0, 6, 5, 1.5f, new Color(0, 0, 0, 80));
            // root feet
            float step = moving ? MathF.Sin(walk * 8f) : 0f;
            pen.L(-2, 4, -3.5f, 6.2f - step * 0.6f, seedDark, 1.2f);
            pen.L(2, 4, 3.5f, 6.2f + step * 0.6f, seedDark, 1.2f);
            // seed body (teardrop)
            pen.E(tilt * 0.4f, 1.8f, 4.4f, 4.4f, seed);
            pen.E(tilt * 0.6f, -1.2f, 3.2f, 3f, seed);
            pen.R(-3.5f + tilt * 0.4f, 4.6f, 7, 1, seedDark);
            // sprout
            pen.L(tilt, -3.6f, tilt + sway * 0.5f, -7.2f, new Color(80, 150, 60), 1.1f);
            pen.E(tilt + sway * 0.5f - 2f, -7.6f, 2f, 1f, leaf);
            pen.E(tilt + sway * 0.5f + 2f, -8.2f, 2f, 1f, TdPaint.Shade(leaf, 1.15f));
            if (f.Y < -0.3f) { pen.R(-1.8f + tilt, 0.5f, 3.6f, 0.6f, new Color(120, 80, 50)); pen.L(-3 + tilt, -0.5f, 3 + tilt, -0.5f, new Color(90, 60, 40), 0.6f); return; }
            // the mask: pale oval, carved eyes, a red stripe; turns with facing
            float mx = tilt * 0.5f + f.X * 1.4f;
            pen.E(mx, 0.6f, 3.4f, 3.6f, mask);
            pen.R(mx - 3f, -0.4f, 6f, 0.6f, new Color(190, 70, 60));
            var hole = new Color(30, 22, 18);
            if (face == "happy") { pen.R(mx - 2.1f, 1, 1.3f, 0.5f, hole); pen.R(mx + 0.8f, 1, 1.3f, 0.5f, hole); }
            else
            {
                float eh = face is "surprised" or "scared" ? 1.8f : 1.3f;
                pen.R(mx - 2f, 0.8f, 1.2f, eh, hole); pen.R(mx + 0.8f, 0.8f, 1.2f, eh, hole);
                pen.R(mx - 1.7f, 1.1f, 0.5f, 0.5f, new Color(255, 230, 150)); pen.R(mx + 1.1f, 1.1f, 0.5f, 0.5f, new Color(255, 230, 150));
            }
            pen.R(mx - 0.4f, 3f, 0.8f, 0.6f, new Color(160, 130, 100));
        }

        // ------------------------------------------------------------------ taken shapes

        /// <summary>
        /// The changeling in a creature's shape ("HOP" = mossling, "SPARK" = wisp, "SHELL" = shellback), with the design's
        /// mark: FERN keeps its feather ears, SOOT its shadow wisps, BURL its little mask.
        /// </summary>
        public static void DrawShape(TdPaint p, TdChangelingDesign d, string trait, Vector2 c, Vector2 facing, float walk, float time, float scale = 1f)
        {
            var pen = new Pen { P = p, C = c, S = scale };
            bool moving = walk > 0f;
            switch (trait)
            {
                case "SPARK":
                {
                    float bob = MathF.Sin(time * 5f) * 1.2f;
                    pen.D(0, bob, 9f, new Color(255, 240, 150) * 0.12f);
                    pen.D(0, bob, 4.5f, new Color(255, 230, 130));
                    pen.D(0, bob - 0.6f, 2.6f, new Color(255, 252, 220));
                    for (int i = 0; i < 3; i++)
                    {
                        float a = time * 4f + i * 2.1f;
                        pen.R(MathF.Cos(a) * 5.5f, bob + MathF.Sin(a) * 5.5f, 1, 1, new Color(255, 250, 200));
                    }
                    Mark(pen, d, bob - 4f, time);
                    break;
                }
                case "SHELL":
                {
                    var shell = new Color(110, 140, 170);
                    pen.E(0, 5.5f, 6, 1.6f, new Color(0, 0, 0, 80));
                    pen.E(0, 1, 6, 5, shell);
                    pen.E(0, 0, 4.5f, 3.5f, TdPaint.Shade(shell, 1.2f));
                    pen.L(-4, 0, 4, 0, TdPaint.Shade(shell, 0.7f), 0.6f);
                    Mark(pen, d, -4.5f, time);
                    break;
                }
                default: // HOP: mossling
                {
                    float squash = moving ? MathF.Abs(MathF.Sin(walk * 10f)) : MathF.Abs(MathF.Sin(time * 3f)) * 0.5f;
                    var body = new Color(110, 190, 80);
                    pen.E(0, 5, 5, 1.5f, new Color(0, 0, 0, 80));
                    pen.E(0, 1 + squash, 5 + squash * 0.6f, 4.5f - squash * 0.5f, body);
                    pen.R(-3, 0, 2, 2, Color.Black); pen.R(1, 0, 2, 2, Color.Black);
                    pen.R(-4, -3 + squash, 3, 1, TdPaint.Shade(body, 1.3f));
                    Mark(pen, d, -3.5f + squash, time);
                    break;
                }
            }
        }

        private static void Mark(Pen pen, TdChangelingDesign d, float top, float time)
        {
            switch (d)
            {
                case TdChangelingDesign.Fern:
                    pen.L(-1.5f, top, -4.5f, top - 4f + MathF.Sin(time * 6f) * 0.6f, new Color(236, 222, 196), 1.4f);
                    pen.L(1.5f, top, 4.5f, top - 4f - MathF.Sin(time * 6f) * 0.6f, new Color(236, 222, 196), 1.4f);
                    break;
                case TdChangelingDesign.Soot:
                    for (int i = 0; i < 3; i++)
                    {
                        float t = (time * 1.1f + i * 0.33f) % 1f;
                        pen.R(-2 + i * 2, top - t * 5f, 1, 1, new Color(34, 30, 46) * (1f - t));
                    }
                    break;
                case TdChangelingDesign.Burl:
                    pen.E(0, top + 0.5f, 2.2f, 1.6f, new Color(226, 206, 160));
                    pen.R(-1.2f, top + 0.2f, 0.8f, 0.8f, new Color(30, 22, 18)); pen.R(0.5f, top + 0.2f, 0.8f, 0.8f, new Color(30, 22, 18));
                    break;
            }
        }
    }
}
