using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Presentation
{
    public enum TdHair : byte { None, Short, Long, Bun, Hood, Cap, Wild, Braids }

    [Flags]
    public enum TdFaceExtra : byte { None = 0, Beard = 1, Ribbon = 2, Glasses = 4, Freckles = 8, Scarf = 16, Wrinkles = 32 }

    /// <summary>How a person's portrait looks (round 4): colors, hair style, extras.</summary>
    public readonly struct TdPortraitLook
    {
        public readonly Color Skin, Hair, Cloth;
        public readonly TdHair Style;
        public readonly TdFaceExtra Extras;
        public TdPortraitLook(Color skin, Color hair, Color cloth, TdHair style, TdFaceExtra extras = TdFaceExtra.None)
        { Skin = skin; Hair = hair; Cloth = cloth; Style = style; Extras = extras; }
    }

    /// <summary>
    /// Dialogue portraits drawn in code on a 16x16 grid (round 4): people from a look table, plus special faces (creatures,
    /// the Hush warden, the changeling designs, the beast, signs). Expressions change eyes, brows and mouth:
    /// neutral, happy, sad, scared, angry, surprised, tired. A "-faded" suffix greys the portrait (the Hush took it).
    /// </summary>
    public static class TdPortraits
    {
        private static readonly Color Skin1 = new Color(240, 200, 160), Skin2 = new Color(206, 160, 120), Skin3 = new Color(150, 104, 76);

        public static readonly Dictionary<string, TdPortraitLook> People = new Dictionary<string, TdPortraitLook>
        {
            [TdWorld.ElderId] = new TdPortraitLook(Skin2, new Color(220, 220, 230), new Color(150, 110, 200), TdHair.Bun, TdFaceExtra.Wrinkles),
            [TdWorld.FisherId] = new TdPortraitLook(Skin1, new Color(90, 70, 50), new Color(70, 130, 190), TdHair.Cap, TdFaceExtra.Beard),
            [TdWorld.ScoutId] = new TdPortraitLook(Skin2, new Color(200, 110, 50), new Color(200, 150, 60), TdHair.Short, TdFaceExtra.Freckles),
            [TdWorld.ShopkeeperId] = new TdPortraitLook(Skin3, new Color(40, 30, 30), new Color(200, 90, 90), TdHair.Short, TdFaceExtra.Glasses),
            [TdWorld.HermitId] = new TdPortraitLook(Skin1, new Color(170, 170, 170), new Color(120, 120, 120), TdHair.Wild, TdFaceExtra.Beard | TdFaceExtra.Wrinkles),
            ["ansel"] = new TdPortraitLook(Skin2, new Color(200, 200, 205), new Color(70, 80, 110), TdHair.Short, TdFaceExtra.Beard | TdFaceExtra.Wrinkles),
            ["moll"] = new TdPortraitLook(Skin1, new Color(150, 80, 50), new Color(220, 170, 90), TdHair.Bun, TdFaceExtra.Freckles),
            ["tamsin"] = new TdPortraitLook(Skin1, new Color(150, 80, 50), new Color(110, 170, 120), TdHair.Braids, TdFaceExtra.Ribbon | TdFaceExtra.Freckles),
            ["reeve"] = new TdPortraitLook(Skin3, new Color(60, 50, 40), new Color(150, 60, 60), TdHair.Cap, TdFaceExtra.Beard),
            ["dilly"] = new TdPortraitLook(Skin2, new Color(240, 200, 90), new Color(110, 150, 220), TdHair.Wild, TdFaceExtra.Freckles),
            ["gran"] = new TdPortraitLook(Skin1, new Color(235, 235, 240), new Color(140, 120, 160), TdHair.Hood, TdFaceExtra.Wrinkles | TdFaceExtra.Glasses),
            ["hob"] = new TdPortraitLook(Skin3, new Color(90, 90, 90), new Color(120, 90, 60), TdHair.Cap, TdFaceExtra.Beard | TdFaceExtra.Wrinkles),
            ["vey"] = new TdPortraitLook(Skin2, new Color(40, 40, 60), new Color(90, 150, 140), TdHair.Long, TdFaceExtra.Scarf),
            ["kit"] = new TdPortraitLook(Skin1, new Color(200, 120, 60), new Color(220, 200, 80), TdHair.Short, TdFaceExtra.Freckles),
        };

        /// <summary>Is there a face for this id (people, or one of the special faces)?</summary>
        public static bool Has(string id) => id != null && (People.ContainsKey(id) || Special(id));

        private static bool Special(string id) => id is "warden" or "hush" or "mossling" or "beast" or "sign" or "lamp" || id.StartsWith("changeling-");

        /// <summary>Draws the portrait into a square box (top-left, side in pixels).</summary>
        public static void Draw(TdPaint p, string id, string expression, Vector2 topLeft, float side, float time)
        {
            if (id == null) return;
            expression ??= "neutral";
            bool faded = expression.EndsWith("-faded");
            if (faded) expression = expression.Substring(0, expression.Length - 6);
            var g = new Grid(p, topLeft, side / 16f, faded);
            if (People.TryGetValue(id, out var look)) { Person(g, look, expression, time); return; }
            if (id.StartsWith("changeling-"))
            {
                // The changeling designs draw themselves (scaled world art), centered low in the box.
                var design = TdChangelingArt.Parse(id.Substring("changeling-".Length));
                TdChangelingArt.Draw(p, design, topLeft + new Vector2(side / 2f, side * 0.62f), Vector2.UnitY, 0f, time, side / 18f, faded, expression);
                return;
            }
            switch (id)
            {
                case "warden": case "hush": Warden(g, expression, time, id == "hush"); break;
                case "mossling": Mossling(g, expression, time); break;
                case "beast": Beast(g, expression, time); break;
                case "lamp": Lamp(g, time); break;
                case "sign": Sign(g); break;
            }
        }

        // ------------------------------------------------------------------ grid painter

        private readonly struct Grid
        {
            public readonly TdPaint P;
            public readonly Vector2 O;
            public readonly float S;
            public readonly bool Faded;
            public Grid(TdPaint p, Vector2 o, float s, bool faded) { P = p; O = o; S = s; Faded = faded; }

            public void R(float x, float y, float w, float h, Color c)
            {
                if (Faded) c = Grey(c);
                P.Rect(MathF.Round(O.X + x * S), MathF.Round(O.Y + y * S), MathF.Round(w * S), MathF.Round(h * S), c);
            }

            public static Color Grey(Color c)
            {
                int l = (c.R * 30 + c.G * 59 + c.B * 11) / 100;
                l = (int)(l * 0.8f + 40);
                return new Color(Math.Min(255, l), Math.Min(255, l), Math.Min(255, l + 8), c.A);
            }
        }

        // ------------------------------------------------------------------ people

        private static void Person(Grid g, TdPortraitLook look, string face, float time)
        {
            var skinDark = TdPaint.Shade(look.Skin, 0.82f);
            // shoulders
            g.R(2, 13, 12, 3, look.Cloth);
            g.R(3, 12, 10, 1, look.Cloth);
            g.R(2, 15, 12, 1, TdPaint.Shade(look.Cloth, 0.75f));
            if ((look.Extras & TdFaceExtra.Scarf) != 0) { g.R(4, 12, 8, 2, new Color(220, 90, 70)); g.R(10, 13, 2, 3, new Color(200, 70, 60)); }
            // neck + head
            g.R(7, 11, 2, 2, skinDark);
            g.R(4, 4, 8, 8, look.Skin);
            g.R(5, 3, 6, 1, look.Skin);
            g.R(3, 6, 1, 3, look.Skin); g.R(12, 6, 1, 3, look.Skin); // ears
            g.R(4, 11, 8, 1, skinDark);
            // hair
            var hair = look.Hair;
            switch (look.Style)
            {
                case TdHair.Short: g.R(4, 2, 8, 2, hair); g.R(3, 3, 2, 3, hair); g.R(11, 3, 2, 3, hair); g.R(5, 4, 3, 1, hair); break;
                case TdHair.Long: g.R(4, 2, 8, 2, hair); g.R(3, 3, 2, 9, hair); g.R(11, 3, 2, 9, hair); g.R(5, 4, 6, 1, hair); break;
                case TdHair.Bun: g.R(4, 2, 8, 2, hair); g.R(3, 3, 2, 3, hair); g.R(11, 3, 2, 3, hair); g.R(6, 0, 4, 2, hair); break;
                case TdHair.Cap: g.R(3, 2, 10, 2, hair); g.R(2, 4, 12, 1, TdPaint.Shade(hair, 0.8f)); break;
                case TdHair.Wild: g.R(3, 1, 10, 3, hair); g.R(2, 2, 2, 5, hair); g.R(12, 2, 2, 5, hair); g.R(5, 0, 2, 1, hair); g.R(9, 0, 2, 1, hair); break;
                case TdHair.Braids: g.R(4, 2, 8, 2, hair); g.R(3, 3, 2, 3, hair); g.R(11, 3, 2, 3, hair); g.R(2, 6, 2, 6, hair); g.R(12, 6, 2, 6, hair); break;
                case TdHair.Hood: g.R(3, 1, 10, 3, look.Cloth); g.R(2, 3, 2, 10, look.Cloth); g.R(12, 3, 2, 10, look.Cloth); g.R(4, 4, 8, 1, hair); break;
            }
            if ((look.Extras & TdFaceExtra.Ribbon) != 0) { g.R(11, 2, 3, 2, new Color(220, 70, 90)); g.R(13, 1, 1, 1, new Color(220, 70, 90)); g.R(13, 4, 1, 1, new Color(220, 70, 90)); }
            if ((look.Extras & TdFaceExtra.Wrinkles) != 0) { g.R(5, 5, 1, 0.5f, skinDark); g.R(10, 5, 1, 0.5f, skinDark); }
            if ((look.Extras & TdFaceExtra.Freckles) != 0) { g.R(5, 8.5f, 0.5f, 0.5f, skinDark); g.R(6, 9, 0.5f, 0.5f, skinDark); g.R(10, 8.5f, 0.5f, 0.5f, skinDark); g.R(9.5f, 9, 0.5f, 0.5f, skinDark); }
            if ((look.Extras & TdFaceExtra.Beard) != 0) { g.R(4, 9, 8, 3, look.Hair); g.R(5, 12, 6, 1, look.Hair); }
            Face(g, face, time, look.Skin, (look.Extras & TdFaceExtra.Beard) != 0);
            if ((look.Extras & TdFaceExtra.Glasses) != 0) { g.R(5, 6.5f, 2.5f, 0.5f, new Color(60, 50, 40)); g.R(8.5f, 6.5f, 2.5f, 0.5f, new Color(60, 50, 40)); g.R(5, 6.5f, 0.5f, 2, new Color(60, 50, 40)); g.R(10.5f, 6.5f, 0.5f, 2, new Color(60, 50, 40)); }
        }

        /// <summary>Eyes, brows and mouth for a face whose eyes sit on row 7.</summary>
        private static void Face(Grid g, string face, float time, Color skin, bool beard)
        {
            var ink = new Color(30, 24, 30);
            bool blink = (int)(time * 10f) % 37 == 0;
            Color mouth = beard ? new Color(120, 60, 50) : new Color(150, 70, 70);
            switch (face)
            {
                case "happy":
                    g.R(5.5f, 7, 2, 0.6f, ink); g.R(8.5f, 7, 2, 0.6f, ink); // closed smiling eyes
                    g.R(6, 9.5f, 4, 0.6f, mouth); g.R(5.5f, 9, 0.6f, 0.6f, mouth); g.R(9.9f, 9, 0.6f, 0.6f, mouth);
                    break;
                case "sad":
                    g.R(6, 7, 1, 1.4f, ink); g.R(9, 7, 1, 1.4f, ink);
                    g.R(5.5f, 5.8f, 1.5f, 0.5f, ink); g.R(9, 5.8f, 1.5f, 0.5f, ink); g.R(6.5f, 5.4f, 0.5f, 0.5f, ink); g.R(9, 5.4f, 0.5f, 0.5f, ink);
                    g.R(6.5f, 10, 3, 0.6f, mouth); g.R(6, 10.4f, 0.6f, 0.6f, mouth); g.R(9.4f, 10.4f, 0.6f, 0.6f, mouth);
                    break;
                case "scared":
                    g.R(5.6f, 6.6f, 1.6f, 1.8f, Color.White); g.R(8.8f, 6.6f, 1.6f, 1.8f, Color.White);
                    g.R(6.1f, 7.2f, 0.8f, 0.8f, ink); g.R(9.1f, 7.2f, 0.8f, 0.8f, ink);
                    g.R(5.5f, 5.6f, 2, 0.5f, ink); g.R(8.5f, 5.6f, 2, 0.5f, ink);
                    g.R(7, 9.6f, 2, 1.2f, new Color(70, 30, 30));
                    break;
                case "angry":
                    g.R(6, 7.2f, 1, 1, ink); g.R(9, 7.2f, 1, 1, ink);
                    g.R(5.5f, 6.2f, 1.5f, 0.5f, ink); g.R(9, 6.2f, 1.5f, 0.5f, ink); g.R(6.8f, 6.6f, 0.6f, 0.5f, ink); g.R(8.6f, 6.6f, 0.6f, 0.5f, ink);
                    g.R(6.5f, 10, 3, 0.6f, mouth);
                    break;
                case "surprised":
                    g.R(5.8f, 6.6f, 1.4f, 1.8f, ink); g.R(8.8f, 6.6f, 1.4f, 1.8f, ink);
                    g.R(5.5f, 5.2f, 2, 0.5f, ink); g.R(8.5f, 5.2f, 2, 0.5f, ink);
                    g.R(7.2f, 9.4f, 1.6f, 1.6f, new Color(70, 30, 30));
                    break;
                case "tired":
                    g.R(5.5f, 7.4f, 2, 0.5f, ink); g.R(8.5f, 7.4f, 2, 0.5f, ink);
                    g.R(7, 10, 2, 0.5f, mouth);
                    break;
                default:
                    if (blink) { g.R(5.5f, 7.4f, 2, 0.5f, ink); g.R(8.5f, 7.4f, 2, 0.5f, ink); }
                    else { g.R(6, 7, 1, 1.4f, ink); g.R(9, 7, 1, 1.4f, ink); }
                    g.R(6.5f, 9.8f, 3, 0.6f, mouth);
                    break;
            }
        }

        // ------------------------------------------------------------------ special faces

        private static void Warden(Grid g, string face, float time, bool small)
        {
            // A hood of fog with a cold light inside; the edges drift.
            var fog = new Color(200, 205, 215);
            var deep = new Color(60, 64, 80);
            for (int i = 0; i < 6; i++)
            {
                float w = MathF.Sin(time * 2f + i) * 0.6f;
                g.R(2 + w, 4 + i * 2, 12 - w * 2, 2, TdPaint.Shade(fog, 0.85f + i * 0.02f));
            }
            g.R(4, 2, 8, 3, fog); g.R(5, 1, 6, 1, fog);
            g.R(5, 4, 6, 7, deep);
            var eye = face == "angry" ? new Color(255, 120, 110) : new Color(190, 230, 255);
            float pulse = 0.7f + 0.3f * MathF.Sin(time * 5f);
            g.R(6, 7, 1.2f, 1.2f, eye * pulse); g.R(8.8f, 7, 1.2f, 1.2f, eye * pulse);
            if (small) g.R(7, 9.5f, 2, 0.5f, eye * 0.5f);
        }

        private static void Mossling(Grid g, string face, float time)
        {
            var body = new Color(110, 190, 80);
            float bob = MathF.Sin(time * 4f) * 0.4f;
            g.R(3, 6 + bob, 10, 8, body);
            g.R(4, 5 + bob, 8, 1, body); g.R(2, 8 + bob, 1, 5, body); g.R(13, 8 + bob, 1, 5, body);
            g.R(4, 6 + bob, 3, 1, TdPaint.Shade(body, 1.25f));
            g.R(5, 9 + bob, 2, 2, Color.Black); g.R(9, 9 + bob, 2, 2, Color.Black);
            g.R(5.5f, 9.2f + bob, 0.6f, 0.6f, Color.White); g.R(9.5f, 9.2f + bob, 0.6f, 0.6f, Color.White);
            if (face == "happy") g.R(7, 12 + bob, 2, 0.6f, new Color(40, 70, 30));
            if (face == "sad") { g.R(4.5f, 11 + bob, 0.6f, 1.2f, new Color(140, 200, 255)); }
        }

        private static void Beast(Grid g, string face, float time)
        {
            // The great beast's eye and brow, too big for the box.
            var hide = new Color(120, 104, 90);
            g.R(0, 0, 16, 16, hide);
            g.R(0, 2, 16, 3, TdPaint.Shade(hide, 0.8f));
            float lid = face == "tired" ? 2.5f : 1f + MathF.Max(0f, MathF.Sin(time * 0.7f)) * 0.8f;
            g.R(3, 6, 10, 6, new Color(60, 50, 44));
            g.R(4, 7, 8, 4, new Color(230, 190, 90));
            g.R(7, 7, 2, 4, new Color(30, 20, 14));
            g.R(3, 6, 10, lid, TdPaint.Shade(hide, 0.9f));
            g.R(2, 13, 12, 1, TdPaint.Shade(hide, 0.75f));
        }

        private static void Lamp(Grid g, float time)
        {
            float fl = MathF.Sin(time * 9f) * 0.4f;
            g.R(7, 9, 2, 7, new Color(60, 56, 64));
            g.R(4, 3, 8, 7, new Color(70, 64, 72));
            g.R(5, 4, 6, 5, new Color(255, 200, 90));
            g.R(6.5f, 5 + fl, 3, 3, new Color(255, 245, 200));
            g.R(5, 2, 6, 1, new Color(90, 84, 92));
        }

        private static void Sign(Grid g)
        {
            g.R(2, 3, 12, 8, new Color(150, 110, 70));
            g.R(2, 3, 12, 1, new Color(180, 140, 90));
            g.R(7, 11, 2, 5, new Color(110, 80, 50));
            g.R(4, 5, 8, 0.6f, new Color(90, 60, 40)); g.R(4, 7, 6, 0.6f, new Color(90, 60, 40));
        }
    }
}
