using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    public enum HikeRoof : byte { Gable, Hip, LeanTo, Thatch }

    /// <summary>The four kinds of shop stall (round 4 shops): counter, awning and wares differ.</summary>
    public enum HikeStallKind : byte { TrailGoods, FishingGear, Maps, Hats }

    /// <summary>One building's look (programmer shapes, whole pixels).</summary>
    public struct HikeHouseStyle
    {
        public int Width, Height;
        public Color Wall, Trim, Roof;
        public HikeRoof RoofKind;
        /// <summary>Shingle / plank rows on the roof.</summary>
        public bool Shingles;
        public bool Chimney, Porch, Planter, Fence, Stilts, PostBox, Logs;
        public int Windows;
        /// <summary>-1 door on the left, 0 center, +1 right.</summary>
        public int DoorSide;
        /// <summary>Hanging sign color (A = 0: none).</summary>
        public Color Sign;
    }

    /// <summary>
    /// Village buildings (round 4, replaces the round 1 boxes): gable, hip, lean-to and thatched roofs with shingle rows,
    /// chimneys with a little smoke, framed windows that glow warm at night, doors, porches and steps, planters, fences,
    /// and a few houses with nobody in them so the village reads as a village. Plus <see cref="Stall"/> for the shops.
    /// </summary>
    public static class HikeHousePainter
    {
        static readonly Color Wood = new Color(112, 78, 50), WoodLight = new Color(150, 108, 70), Ink = new Color(40, 30, 32);
        static readonly Color GlassDay = new Color(120, 160, 190), GlassNight = new Color(255, 206, 120);

        // ------------------------------------------------------------------ styles per NPC (marker char) and decor

        public static HikeHouseStyle RangerHut => new HikeHouseStyle
        {
            Width = 38, Height = 26, Wall = new Color(132, 96, 64), Trim = new Color(86, 60, 40), Roof = new Color(76, 112, 66),
            RoofKind = HikeRoof.Gable, Shingles = true, Chimney = true, Porch = true, Windows = 1, DoorSide = -1, Logs = true,
            Sign = new Color(90, 140, 80),
        };

        public static HikeHouseStyle Kitchen => new HikeHouseStyle
        {
            Width = 42, Height = 28, Wall = new Color(222, 196, 156), Trim = new Color(140, 96, 60), Roof = new Color(176, 82, 60),
            RoofKind = HikeRoof.Hip, Shingles = true, Chimney = true, Planter = true, Windows = 2, DoorSide = 0,
        };

        public static HikeHouseStyle MailHut => new HikeHouseStyle
        {
            Width = 34, Height = 24, Wall = new Color(186, 168, 134), Trim = new Color(96, 82, 70), Roof = new Color(70, 90, 140),
            RoofKind = HikeRoof.LeanTo, Shingles = true, Windows = 1, DoorSide = 1, PostBox = true, Porch = true,
        };

        public static HikeHouseStyle TailorTreehouse => new HikeHouseStyle
        {
            Width = 34, Height = 24, Wall = new Color(150, 116, 88), Trim = new Color(96, 70, 52), Roof = new Color(168, 136, 76),
            RoofKind = HikeRoof.Thatch, Windows = 1, DoorSide = 0, Stilts = true, Sign = new Color(170, 100, 190),
        };

        public static HikeHouseStyle DecorCottage => new HikeHouseStyle
        {
            Width = 36, Height = 24, Wall = new Color(200, 178, 146), Trim = new Color(120, 90, 66), Roof = new Color(150, 130, 84),
            RoofKind = HikeRoof.Thatch, Chimney = true, Windows = 2, DoorSide = 1, Fence = true,
        };

        public static HikeHouseStyle DecorTall => new HikeHouseStyle
        {
            Width = 32, Height = 36, Wall = new Color(170, 150, 124), Trim = new Color(104, 80, 62), Roof = new Color(92, 84, 110),
            RoofKind = HikeRoof.Gable, Shingles = true, Chimney = true, Windows = 2, DoorSide = -1, Planter = true,
        };

        public static HikeHouseStyle DecorShed => new HikeHouseStyle
        {
            Width = 22, Height = 18, Wall = new Color(126, 92, 62), Trim = new Color(84, 60, 42), Roof = new Color(96, 110, 84),
            RoofKind = HikeRoof.LeanTo, Shingles = true, DoorSide = 0, Logs = true,
        };

        /// <summary>How lit the windows are (0 day .. 1 night), from the time of day (0..1).</summary>
        public static float Lamps(float time01)
        {
            if (time01 >= .74f || time01 < .24f) return 1f;
            if (time01 >= .68f) return (time01 - .68f) / .06f;
            if (time01 < .30f) return 1f - (time01 - .24f) / .06f;
            return 0f;
        }

        // ------------------------------------------------------------------ the village

        /// <summary>Draws every building by its NPC marker, plus the decor houses (behind everything else in the world).</summary>
        public static void DrawAll(HikeShapes s, HikeGame game)
        {
            float lamps = Lamps(game.DisplayTimeOfDay);
            float time = game.Time;
            var t = game.Terrain;
            Vector2? marla = null, nettle = null, wren = null;
            foreach (var spot in t.Markers)
            {
                if (spot.Kind != HikeMarker.Npc) continue;
                var f = spot.Foot;
                switch (spot.Char)
                {
                    case '1': House(s, Ground(t, f.X + 34), RangerHut, lamps, time); break;
                    case '2': marla = f; Stall(s, f, HikeStallKind.TrailGoods, time, lamps); break;
                    case '3': nettle = f; House(s, Ground(t, f.X - 32), Kitchen, lamps, time); break;
                    case '5': House(s, HikeWorldBuilder.FloorBelow(t, f + new Vector2(-38, 0)), TailorTreehouse, lamps, time); break;
                    case '9': wren = f; House(s, Ground(t, f.X - 30), MailHut, lamps, time); break;
                    case '6':
                        s.Rect(f.X - 30, f.Y - 8, 12, 8, new Color(110, 80, 60));
                        s.Circ(f + new Vector2(-24, -10), 3f, new Color(110, 110, 120));
                        break;
                    case '4': Stall(s, f + new Vector2(30, 0), HikeStallKind.FishingGear, time, lamps); break;
                    case '0': Stall(s, f, HikeStallKind.Maps, time, lamps); break;
                    case '&': Stall(s, f, HikeStallKind.Hats, time, lamps); break;
                    case 'a':
                        // The bell post (empty until the bell is back).
                        s.Rect(f.X + 18, f.Y - 40, 3, 40, new Color(110, 80, 56)); s.Rect(f.X + 8, f.Y - 40, 22, 3, new Color(110, 80, 56));
                        if (game.Progress.Has(HikeFlags.BellDelivered))
                        {
                            float sw = MathF.Sin(time * 2f) * 2f;
                            s.Ellipse(new Vector2(f.X + 12 + sw, f.Y - 31), 4.5f, 5f, new Color(214, 170, 60));
                        }
                        break;
                    case 'b':
                        // Two hives.
                        for (int i = 0; i < 2; i++)
                        {
                            float hx = f.X - 34 + i * 16;
                            s.Rect(hx, f.Y - 4, 12, 4, new Color(110, 80, 56));
                            for (int k = 0; k < 3; k++) s.Rect(hx - 1 + k, f.Y - 8 - k * 4, 14 - k * 2, 4, k % 2 == 0 ? new Color(236, 200, 110) : new Color(214, 176, 90));
                        }
                        break;
                }
            }
            // Houses with nobody in them (placed beside the village NPCs, standing on the real ground).
            if (marla.HasValue) House(s, Ground(t, marla.Value.X + 4.2f * HikeTerrain.TileSize), DecorCottage, lamps, time);
            if (nettle.HasValue) House(s, Ground(t, nettle.Value.X - 3.6f * HikeTerrain.TileSize), DecorTall, lamps, time);
            if (wren.HasValue) House(s, Ground(t, wren.Value.X + 2.4f * HikeTerrain.TileSize), DecorShed, lamps, time);
        }

        private static readonly Dictionary<(HikeTerrain, int), float> GroundCache = new Dictionary<(HikeTerrain, int), float>();

        /// <summary>The floor under x at the village (looked up once per terrain and x).</summary>
        private static Vector2 Ground(HikeTerrain t, float x)
        {
            int ix = (int)x;
            lock (GroundCache)
            {
                if (!GroundCache.TryGetValue((t, ix), out float y))
                {
                    // Search down from a little above the highest village floor.
                    y = HikeWorldBuilder.FloorBelow(t, new Vector2(ix, VillageTop(t))).Y;
                    if (GroundCache.Count > 256) GroundCache.Clear();
                    GroundCache[(t, ix)] = y;
                }
                return new Vector2(ix, y);
            }
        }

        private static float VillageTop(HikeTerrain t)
        {
            foreach (var m in t.Markers) if (m.Kind == HikeMarker.Npc && m.Char == '2') return m.Foot.Y - 3 * HikeTerrain.TileSize;
            return 0f;
        }

        // ------------------------------------------------------------------ one house

        /// <summary>A house standing on <paramref name="f"/> (bottom center).</summary>
        public static void House(HikeShapes s, Vector2 f, HikeHouseStyle h, float lamps, float time)
        {
            f = new Vector2(MathF.Round(f.X), MathF.Round(f.Y));
            int w = h.Width, hh = h.Height;
            float lift = h.Stilts ? 12f : 0f;
            float left = f.X - w / 2f, top = f.Y - lift - hh;

            if (h.Stilts)
            {
                // Posts, a cross brace and a little ladder.
                s.Rect(left + 2, f.Y - lift, 3, lift, Wood);
                s.Rect(left + w - 5, f.Y - lift, 3, lift, Wood);
                s.Line(new Vector2(left + 3, f.Y - 1), new Vector2(left + w - 4, f.Y - lift + 1), 1f, Wood);
                for (int i = 0; i < 3; i++) s.Rect(f.X - 4, f.Y - 3 - i * 4, 8, 1, WoodLight);
                s.Rect(f.X - 5, f.Y - lift, 1, lift, Wood); s.Rect(f.X + 4, f.Y - lift, 1, lift, Wood);
                s.Rect(left - 3, f.Y - lift, w + 6, 3, h.Trim);
            }

            if (h.Fence)
            {
                float fx = left - 18;
                s.Rect(fx, f.Y - 7, 16, 1, WoodLight); s.Rect(fx, f.Y - 4, 16, 1, WoodLight);
                for (int i = 0; i < 4; i++) { s.Rect(fx + i * 5, f.Y - 9, 2, 9, WoodLight); s.Rect(fx + i * 5, f.Y - 10, 2, 1, Wood); }
            }

            // Chimney behind the roof.
            float chimX = left + w * .72f;
            if (h.Chimney)
            {
                s.Rect(chimX, top - 16, 6, 18, new Color(120, 104, 98));
                s.Rect(chimX - 1, top - 17, 8, 2, new Color(96, 84, 80));
                for (int i = 0; i < 4; i++)
                {
                    float k = (time * .35f + i * .25f) % 1f;
                    float r = 1.5f + k * 3.5f;
                    var at = new Vector2(chimX + 3 + MathF.Sin(k * 5f + i) * 2f + k * 8f, top - 19 - k * 26f);
                    s.Circ(at, r, new Color(220, 220, 225) * (.45f * (1f - k)));
                }
            }

            // Walls: planks with a darker base, corner posts.
            s.Rect(left, top, w, hh, h.Wall);
            for (int y = 4; y < hh; y += 5) s.Rect(left, top + y, w, 1, Shade(h.Wall, .1f));
            s.Rect(left, top + hh - 3, w, 3, Shade(h.Wall, .25f));
            s.Rect(left, top, 2, hh, h.Trim); s.Rect(left + w - 2, top, 2, hh, h.Trim);

            // Door.
            float doorX = h.DoorSide < 0 ? left + 5 : h.DoorSide > 0 ? left + w - 15 : f.X - 5;
            s.Rect(doorX - 1, top + hh - 16, 12, 16, h.Trim);
            s.Rect(doorX, top + hh - 15, 10, 15, Shade(h.Wall, .5f));
            s.Rect(doorX + 4, top + hh - 15, 1, 15, Shade(h.Wall, .62f));
            s.Rect(doorX + 7, top + hh - 8, 2, 2, new Color(220, 190, 90));
            if (lamps > 0f) s.Rect(doorX + 2, top + hh - 13, 6, 3, GlassNight * (.5f * lamps));

            // Windows (away from the door).
            int count = Math.Max(0, h.Windows);
            for (int i = 0; i < count; i++)
            {
                float wx = count == 1
                    ? (h.DoorSide <= 0 ? left + w - 14 : left + 5)
                    : (i == 0 ? left + 4 : left + w - 13);
                if (Math.Abs(wx + 4.5f - (doorX + 5)) < 10f) wx = doorX + (h.DoorSide < 0 ? 14 : -13);
                Window(s, wx, top + 6, h.Trim, lamps, time + i);
            }

            // Hanging sign by the door.
            if (h.Sign.A > 0)
            {
                float sx = h.DoorSide < 0 ? doorX + 12 : doorX - 9;
                s.Rect(sx + 3, top + hh - 20, 1, 3, Wood);
                s.Rect(sx, top + hh - 17, 7, 5, h.Sign);
                s.Rect(sx, top + hh - 17, 7, 1, Shade(h.Sign, -.3f));
            }

            Roof(s, left, top, w, h, lamps);

            if (h.Porch)
            {
                // A step and a little awning on two posts over the door.
                s.Rect(doorX - 3, f.Y - lift - 2, 16, 2, WoodLight);
                s.Rect(doorX - 4, f.Y - lift - 4, 18, 2, Wood);
                s.Rect(doorX - 4, top + hh - 20, 18, 3, Shade(h.Roof, .1f));
                s.Rect(doorX - 4, top + hh - 17, 1, 13, Wood); s.Rect(doorX + 13, top + hh - 17, 1, 13, Wood);
            }
            else if (!h.Stilts) s.Rect(doorX - 2, f.Y - 2, 14, 2, new Color(150, 140, 130));

            if (h.Planter)
            {
                float px = h.DoorSide <= 0 ? left + w - 14 : left + 4;
                s.Rect(px, top + 17, 10, 3, Wood);
                for (int i = 0; i < 3; i++)
                {
                    s.Rect(px + 1 + i * 3, top + 14, 2, 3, new Color(80, 140, 70));
                    s.Rect(px + 1 + i * 3, top + 13, 2, 2, i == 1 ? new Color(240, 200, 80) : new Color(230, 100, 110));
                }
            }

            if (h.Logs)
            {
                float lx = h.DoorSide < 0 ? left + w + 2 : left - 14;
                for (int r = 0; r < 2; r++)
                    for (int i = 0; i < 3 - r; i++)
                    {
                        var c = new Vector2(lx + 2 + i * 4 + r * 2, f.Y - 2 - r * 4);
                        s.Circ(c, 2.2f, Wood); s.Circ(c, 1.2f, new Color(200, 160, 110));
                    }
            }

            if (h.PostBox)
            {
                float bx = left + w + 4;
                s.Rect(bx + 3, f.Y - 9, 2, 9, Wood);
                s.Rect(bx, f.Y - 17, 8, 9, new Color(200, 60, 50));
                s.Rect(bx, f.Y - 18, 8, 2, new Color(160, 40, 36));
                s.Rect(bx + 2, f.Y - 14, 4, 1, Ink);
            }
        }

        private static void Window(HikeShapes s, float x, float y, Color trim, float lamps, float seed)
        {
            var glass = Color.Lerp(GlassDay, GlassNight, lamps);
            if (lamps > 0f) s.Circ(new Vector2(x + 4.5f, y + 4.5f), 10f, GlassNight * (.18f * lamps));
            s.Rect(x - 1, y - 1, 11, 11, trim);
            s.Rect(x, y, 9, 9, glass);
            s.Rect(x + 4, y, 1, 9, trim);
            s.Rect(x, y + 4, 9, 1, trim);
            if (lamps < .5f) s.Rect(x + 1, y + 1, 2, 2, new Color(220, 240, 250));
            s.Rect(x - 2, y + 10, 13, 2, Shade(trim, -.2f));
        }

        private static void Roof(HikeShapes s, float left, float top, int w, HikeHouseStyle h, float lamps)
        {
            var roof = h.Roof;
            int over = 4;
            switch (h.RoofKind)
            {
                case HikeRoof.Gable:
                case HikeRoof.Hip:
                {
                    // Rows narrowing to the ridge (stair-stepped, pixel friendly). Hip roofs keep a flat ridge.
                    int rows = h.RoofKind == HikeRoof.Gable ? (w + over * 2) / 4 : (w + over * 2) / 6;
                    float rowH = h.RoofKind == HikeRoof.Gable ? 2f : 3f;
                    for (int r = 0; r < rows; r++)
                    {
                        float inset = h.RoofKind == HikeRoof.Gable ? r * 2f : r * 3f;
                        float rw = w + over * 2 - inset * 2;
                        if (rw < 4) break;
                        var c = h.Shingles && r % 2 == 1 ? Shade(roof, .12f) : roof;
                        s.Rect(left - over + inset, top - (r + 1) * rowH, rw, rowH, c);
                        if (h.Shingles)
                            for (float x = left - over + inset + (r % 2) * 3 + 2; x < left - over + inset + rw - 2; x += 6)
                                s.Rect(x, top - (r + 1) * rowH, 1, rowH, Shade(roof, .25f));
                    }
                    s.Rect(left - over, top - 2, w + over * 2, 2, Shade(roof, .3f));
                    if (h.RoofKind == HikeRoof.Gable)
                    {
                        // A round attic window in the gable.
                        float cx = left + w / 2f;
                        float gy = top - rows * rowH * .35f;
                        s.Circ(new Vector2(cx, gy), 3f, h.Trim);
                        s.Circ(new Vector2(cx, gy), 2f, Color.Lerp(GlassDay, GlassNight, lamps));
                    }
                    break;
                }
                case HikeRoof.LeanTo:
                {
                    // One slope, high on the left: rows of planks.
                    int rows = 6;
                    for (int r = 0; r < rows; r++)
                    {
                        float rw = w + over * 2 - r * (w / (float)rows) * .9f;
                        s.Rect(left - over, top - (r + 1) * 2, rw, 2, h.Shingles && r % 2 == 1 ? Shade(roof, .12f) : roof);
                    }
                    s.Rect(left - over, top - 2, w + over * 2, 2, Shade(roof, .3f));
                    break;
                }
                case HikeRoof.Thatch:
                {
                    // A rounded straw mound with a ragged hem and darker straw lines.
                    int rows = 7;
                    for (int r = 0; r < rows; r++)
                    {
                        float k = r / (float)rows;
                        float rw = (w + over * 2 + 2) * MathF.Sqrt(1f - k * k);
                        var c = r % 2 == 0 ? roof : Shade(roof, .08f);
                        s.Rect(left + w / 2f - rw / 2f, top - (r + 1) * 3, rw, 3, c);
                    }
                    for (float x = left - over; x < left + w + over; x += 3)
                        s.Rect(x, top - 1, 2, 2 + ((int)x % 2), Shade(roof, .2f));
                    for (int i = 0; i < 5; i++)
                        s.Rect(left + 3 + i * (w / 5f), top - 12 + (i % 2) * 3, 1, 5, Shade(roof, .22f));
                    break;
                }
            }
        }

        private static Color Shade(Color c, float amount) => amount >= 0f ? HikeShapes.Darken(c, amount) : HikeShapes.Lighten(c, -amount);

        // ------------------------------------------------------------------ shop stalls

        /// <summary>A market stall standing on <paramref name="f"/>: posts, a striped awning, a counter and wares by kind.</summary>
        public static void Stall(HikeShapes s, Vector2 f, HikeStallKind kind, float time, float lamps = 0f)
        {
            f = new Vector2(MathF.Round(f.X), MathF.Round(f.Y));
            (Color a, Color b) = kind switch
            {
                HikeStallKind.FishingGear => (new Color(60, 120, 180), new Color(236, 240, 244)),
                HikeStallKind.Maps => (new Color(90, 130, 80), new Color(232, 220, 180)),
                HikeStallKind.Hats => (new Color(170, 90, 170), new Color(246, 220, 120)),
                _ => (new Color(220, 80, 70), new Color(244, 236, 220)),
            };
            const int W = 48;
            float left = f.X - W / 2f;
            // Back board and posts.
            s.Rect(left + 2, f.Y - 30, W - 4, 20, Shade(WoodLight, .35f));
            s.Rect(left + 1, f.Y - 34, 3, 34, Wood);
            s.Rect(left + W - 4, f.Y - 34, 3, 34, Wood);
            // Awning: stripes with a scalloped hem, swaying a hair.
            float sway = MathF.Round(MathF.Sin(time * 1.5f + f.X) * .6f);
            for (int i = 0; i < 6; i++)
            {
                var c = i % 2 == 0 ? a : b;
                s.Rect(left - 2 + i * 9, f.Y - 40, 9, 7, c);
                s.Circ(new Vector2(left + 2.5f + i * 9, f.Y - 33 + sway), 4.5f, c);
            }
            s.Rect(left - 2, f.Y - 41, 54, 2, Shade(a, .3f));
            // Wares on the back board / counter.
            switch (kind)
            {
                case HikeStallKind.TrailGoods:
                    for (int i = 0; i < 3; i++)
                    {
                        s.Rect(left + 8 + i * 9, f.Y - 24, 6, 8, new Color(200, 140, 70) * .95f);
                        s.Rect(left + 8 + i * 9, f.Y - 25, 6, 2, new Color(150, 110, 70));
                        s.Rect(left + 9 + i * 9, f.Y - 21, 4, 3, i == 1 ? new Color(220, 70, 80) : new Color(240, 200, 80));
                    }
                    s.Ellipse(new Vector2(f.X + 12, f.Y - 14), 6f, 3f, new Color(214, 160, 90));
                    s.Ellipse(new Vector2(f.X + 6, f.Y - 14), 4f, 2.5f, new Color(194, 140, 76));
                    break;
                case HikeStallKind.FishingGear:
                    s.Line(new Vector2(left + 6, f.Y - 10), new Vector2(left + 18, f.Y - 38), 1.5f, Wood);
                    s.Line(new Vector2(left + 18, f.Y - 38), new Vector2(left + 22, f.Y - 24), 1f, new Color(230, 230, 230) * .7f);
                    for (int x = 0; x < 3; x++)
                        for (int y = 0; y < 3; y++) s.Rect(f.X - 4 + x * 4, f.Y - 28 + y * 4, 3, 1, new Color(210, 200, 170));
                    for (int i = 0; i < 2; i++)
                    {
                        var fish = new Vector2(f.X + 12 + i * 7, f.Y - 22 + MathF.Sin(time * 2f + i) * .5f);
                        s.Rect(fish.X, fish.Y - 6, 1, 4, Ink);
                        s.Ellipse(fish, 2f, 4f, new Color(150, 180, 200));
                        s.Tri(fish + new Vector2(0, 3f), 4f, 3f, new Color(120, 150, 170), MathF.PI);
                    }
                    break;
                case HikeStallKind.Maps:
                    s.Rect(left + 7, f.Y - 28, 16, 12, new Color(236, 222, 184));
                    s.Line(new Vector2(left + 9, f.Y - 20), new Vector2(left + 14, f.Y - 25), 1f, new Color(120, 90, 60));
                    s.Line(new Vector2(left + 14, f.Y - 25), new Vector2(left + 20, f.Y - 21), 1f, new Color(120, 90, 60));
                    s.Rect(left + 18, f.Y - 24, 2, 2, new Color(200, 60, 50));
                    for (int i = 0; i < 3; i++)
                    {
                        s.Rect(f.X + 4 + i * 5, f.Y - 15, 4, 5, new Color(230, 214, 170));
                        s.Rect(f.X + 4 + i * 5, f.Y - 13, 4, 1, new Color(180, 60, 50));
                    }
                    break;
                case HikeStallKind.Hats:
                    for (int i = 0; i < 3; i++)
                    {
                        float hx = left + 11 + i * 13;
                        s.Rect(hx, f.Y - 28, 1, 3, Wood);
                        var hat = i switch { 0 => new Color(200, 70, 60), 1 => new Color(80, 120, 170), _ => new Color(220, 190, 90) };
                        s.Rect(hx - 6, f.Y - 22, 13, 2, Shade(hat, .2f));
                        s.Rect(hx - 3, f.Y - 27, 7, 5, hat);
                        s.Rect(hx - 3, f.Y - 24, 7, 1, Shade(hat, -.3f));
                    }
                    break;
            }
            // Counter (front).
            s.Rect(left, f.Y - 12, W, 4, WoodLight);
            s.Rect(left, f.Y - 8, W, 8, Wood);
            for (int x = 4; x < W; x += 8) s.Rect(left + x, f.Y - 8, 1, 8, Shade(Wood, .25f));
            if (lamps > 0f)
            {
                // A lantern on the post at night.
                s.Rect(left + W - 5, f.Y - 31, 1, 3, Ink);
                s.Rect(left + W - 7, f.Y - 28, 5, 5, GlassNight * (.6f + .4f * lamps));
                s.Circ(new Vector2(left + W - 4.5f, f.Y - 25.5f), 10f, GlassNight * (.2f * lamps));
            }
        }
    }
}
