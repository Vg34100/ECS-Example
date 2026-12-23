using System;
using ECS_Base.Mechanics.Hike.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>
    /// Landmarks: big set pieces you can see from a distance and name on the map (programmer shapes, drawn behind the
    /// actors). One per name in <see cref="HikeContent.LandmarkName"/>.
    /// </summary>
    public static class HikeLandmarkPainter
    {
        public static void Draw(HikeShapes s, HikeMarkerSpot spot, string name, HikeGame game)
        {
            var f = spot.Foot;
            float time = game.Time;
            switch (name)
            {
                case "THE TAPROOT":
                {
                    var root = new Color(110, 78, 54);
                    s.Rect(f.X - 9f, f.Y - 120f, 18f, 120f, root);
                    s.Rect(f.X - 9f, f.Y - 120f, 4f, 120f, HikeShapes.Lighten(root, .12f));
                    for (int i = 0; i < 5; i++)
                    {
                        float y = f.Y - 20f - i * 22f;
                        int side = i % 2 == 0 ? 1 : -1;
                        s.Line(new Vector2(f.X, y), new Vector2(f.X + side * (26f + i * 4f), y + 18f), 4f, root);
                    }
                    s.Ellipse(f + new Vector2(0, -2f), 26f, 6f, HikeShapes.Darken(root, .2f));
                    break;
                }
                case "THE GREAT FOSSIL":
                {
                    var bone = new Color(226, 214, 186);
                    s.Line(f + new Vector2(-70f, -40f), f + new Vector2(70f, -46f), 4f, bone);
                    for (int i = 0; i < 9; i++)
                    {
                        float x = -60f + i * 15f;
                        float h = 34f - Math.Abs(i - 4) * 4f;
                        s.Line(f + new Vector2(x, -42f), f + new Vector2(x - 6f, -42f + h), 2.5f, bone);
                        s.Line(f + new Vector2(x, -42f), f + new Vector2(x - 6f, -42f - h * .6f), 2f, bone * .85f);
                    }
                    s.Ellipse(f + new Vector2(84f, -48f), 16f, 11f, bone);
                    s.Circ(f + new Vector2(88f, -51f), 3.5f, new Color(60, 50, 44));
                    bool done = game.Progress.Has(HikeFlags.FossilsDone);
                    s.Ellipse(f + new Vector2(100f, -42f), 8f, 4f, done ? bone : new Color(80, 70, 60) * .5f);
                    break;
                }
                case "THE WRECK":
                {
                    var wood = new Color(110, 80, 56);
                    s.Rect(f.X - 40f, f.Y - 18f, 80f, 14f, wood);
                    s.Tri(new Vector2(f.X + 46f, f.Y - 11f), 14f, 12f, wood, MathF.PI / 2f);
                    for (int i = 0; i < 6; i++) s.Rect(f.X - 38f + i * 13f, f.Y - 18f, 2f, 14f, HikeShapes.Darken(wood, .3f));
                    s.Line(f + new Vector2(-6f, -18f), f + new Vector2(-14f, -70f), 3f, HikeShapes.Darken(wood, .1f));
                    s.Tri(f + new Vector2(-10f, -48f), 20f, 18f, new Color(220, 210, 190) * .8f, .15f);
                    break;
                }
                case "THE DROWNED ARCH":
                case "THE OLD ANCHOR":
                {
                    if (name == "THE OLD ANCHOR")
                    {
                        var iron = new Color(90, 80, 76);
                        s.Rect(f.X - 2f, f.Y - 40f, 4f, 36f, iron);
                        s.Rect(f.X - 10f, f.Y - 36f, 20f, 3f, iron);
                        s.Circ(f + new Vector2(0, -44f), 5f, iron);
                        s.Line(f + new Vector2(-16f, -12f), f + new Vector2(0, -4f), 4f, iron);
                        s.Line(f + new Vector2(16f, -12f), f + new Vector2(0, -4f), 4f, iron);
                        break;
                    }
                    var stone = new Color(110, 140, 150);
                    s.Rect(f.X - 40f, f.Y - 60f, 12f, 60f, stone);
                    s.Rect(f.X + 28f, f.Y - 60f, 12f, 60f, stone);
                    s.Ellipse(f + new Vector2(0, -62f), 44f, 12f, stone);
                    s.Ellipse(f + new Vector2(0, -58f), 28f, 6f, new Color(30, 60, 76));
                    break;
                }
                case "THE STANDING STONES":
                {
                    var stone = new Color(140, 134, 140);
                    float[] hs = { 34f, 46f, 40f, 28f };
                    for (int i = 0; i < hs.Length; i++)
                    {
                        float x = f.X - 42f + i * 28f;
                        s.Rect(x - 6f, f.Y - hs[i], 12f, hs[i], HikeShapes.Darken(stone, i * .05f));
                        s.Rect(x - 6f, f.Y - hs[i], 3f, hs[i], HikeShapes.Lighten(stone, .12f));
                    }
                    s.Rect(f.X - 20f, f.Y - 50f, 42f, 6f, stone);
                    break;
                }
                case "THE LIGHTHOUSE":
                {
                    var wall = new Color(236, 232, 226);
                    var red = new Color(196, 66, 56);
                    for (int i = 0; i < 5; i++)
                    {
                        float y = f.Y - (i + 1) * 22f;
                        float w = 30f - i * 2.5f;
                        s.Rect(f.X - w / 2f, y, w, 22f, i % 2 == 0 ? wall : red);
                    }
                    s.Rect(f.X - 14f, f.Y - 128f, 28f, 18f, new Color(60, 66, 80));
                    bool lit = game.Progress.Has(HikeFlags.LensesDone);
                    var lamp = f + new Vector2(0, -119f);
                    s.Rect(f.X - 10f, f.Y - 126f, 20f, 14f, lit ? new Color(255, 236, 160) : new Color(90, 100, 110));
                    s.Tri(new Vector2(f.X, f.Y - 128f), 34f, 14f, red);
                    if (lit)
                    {
                        // The beam sweeps; brighter at night.
                        float tod = game.TimeOfDay;
                        float night = tod > .72f || tod < .26f ? 1f : .25f;
                        float a = MathF.Sin(time * .9f);
                        var dir = new Vector2(MathF.Cos(a * 1.2f) * (a >= 0 ? 1 : -1), MathF.Sin(a * 1.2f) * .15f);
                        for (int i = 1; i <= 22; i++)
                            s.Circ(lamp + dir * (i * 34f), 5f + i * 2.6f, new Color(255, 240, 180) * (.22f * night * (1f - i / 23f)));
                        s.Circ(lamp, 22f, new Color(255, 236, 160) * (.5f * night));
                    }
                    break;
                }
                case "THE WIND CHIMES":
                {
                    s.Line(f + new Vector2(-22f, -60f), f + new Vector2(22f, -60f), 2f, new Color(120, 90, 60));
                    for (int i = 0; i < 5; i++)
                    {
                        float x = -18f + i * 9f;
                        float sway = MathF.Sin(time * 2f + i * .9f) * 3f;
                        float len = 16f + (i % 3) * 7f;
                        s.Line(f + new Vector2(x, -60f), f + new Vector2(x + sway, -60f + len), 1f, new Color(200, 200, 200));
                        s.Rect(f.X + x + sway - 1.5f, f.Y - 60f + len, 3f, 10f, new Color(186, 196, 214));
                    }
                    break;
                }
                case "THE OLD CART":
                {
                    var wood = new Color(120, 86, 56);
                    s.Rect(f.X - 22f, f.Y - 24f, 44f, 16f, wood);
                    s.Rect(f.X - 22f, f.Y - 24f, 44f, 3f, HikeShapes.Lighten(wood, .15f));
                    s.Circ(f + new Vector2(-13f, -7f), 7f, new Color(70, 64, 60));
                    s.Circ(f + new Vector2(13f, -7f), 7f, new Color(70, 64, 60));
                    s.Ellipse(f + new Vector2(0, -26f), 16f, 5f, new Color(150, 140, 130));
                    break;
                }
                default:
                {
                    var stone = new Color(150, 146, 150);
                    s.Rect(f.X - 8f, f.Y - 40f, 16f, 40f, stone);
                    s.Tri(new Vector2(f.X, f.Y - 40f), 16f, 10f, stone);
                    break;
                }
            }
        }
    }
}
