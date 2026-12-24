using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    /// <summary>Round 4: Brim's hats on Moss's head (ids from <see cref="Data.HikeShops.HatList"/>).</summary>
    public static partial class HikeActorPainter
    {
        public static void Hat(HikeShapes s, Vector2 head, float face, string id)
        {
            var top = head + new Vector2(0f, -5f);
            switch (id)
            {
                case "straw":
                    s.Ellipse(top + new Vector2(0, 1f), 10f, 2.2f, new Color(214, 184, 100));
                    s.Ellipse(top + new Vector2(0, -2f), 5.5f, 3.5f, new Color(226, 198, 112));
                    s.Rect(top.X - 5.5f, top.Y - 1f, 11f, 1.5f, new Color(170, 60, 50));
                    break;
                case "beanie":
                    s.Ellipse(top + new Vector2(0, -1f), 6.5f, 4.5f, new Color(70, 110, 170));
                    s.Rect(top.X - 6.5f, top.Y + 1f, 13f, 2.5f, new Color(54, 88, 140));
                    s.Circ(top + new Vector2(0, -6f), 2f, new Color(236, 236, 230));
                    break;
                case "acorn":
                    s.Ellipse(top + new Vector2(0, -.5f), 7f, 4f, new Color(126, 88, 52));
                    s.Ellipse(top + new Vector2(0, -1.5f), 5.5f, 2.5f, new Color(150, 108, 64));
                    s.Rect(top.X - .75f, top.Y - 7f, 1.5f, 3f, new Color(90, 64, 40));
                    break;
                case "flowers":
                    for (int i = -2; i <= 2; i++)
                    {
                        var c = (i & 1) == 0 ? new Color(240, 140, 170) : new Color(250, 230, 120);
                        s.Circ(top + new Vector2(i * 2.6f, 1f - (2 - System.Math.Abs(i)) * .6f), 1.8f, c);
                    }
                    break;
                case "keeper":
                    s.Ellipse(top + new Vector2(face * 3f, 1.5f), 6f, 1.6f, new Color(40, 70, 60));
                    s.Ellipse(top + new Vector2(0, -1.5f), 6f, 3.8f, new Color(56, 96, 80));
                    s.Circ(top + new Vector2(face * 1f, -2f), 1.3f, new Color(240, 200, 80));
                    break;
            }
        }
    }
}
