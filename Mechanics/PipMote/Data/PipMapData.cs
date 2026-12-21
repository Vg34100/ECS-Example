using ECS_Base.Mechanics.WorldMap.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>Chapter 1's world map (1280x720 screen coordinates): Wren's house, six levels, Burr's shop, the den.</summary>
    public static class PipMapData
    {
        public const string Home = "home", Shop = "shop";

        public static WorldMapGraph Build()
        {
            var g = new WorldMapGraph();
            int home = g.Add(new WorldMapNode(Home, new Vector2(170, 520)));
            int l1 = g.Add(new WorldMapNode("1-1", new Vector2(320, 520)));
            int l2 = g.Add(new WorldMapNode("1-2", new Vector2(450, 400), "1-1"));
            int shop = g.Add(new WorldMapNode(Shop, new Vector2(450, 560), "1-1"));
            int l3 = g.Add(new WorldMapNode("1-3", new Vector2(600, 300), "1-2"));
            int l4 = g.Add(new WorldMapNode("1-4", new Vector2(770, 380), "1-3"));
            int l5 = g.Add(new WorldMapNode("1-5", new Vector2(900, 250), "1-4"));
            int l6 = g.Add(new WorldMapNode("1-6", new Vector2(1040, 360), "1-5"));
            int boss = g.Add(new WorldMapNode("1-7", new Vector2(1120, 520), "1-6"));
            g.Join(home, l1);
            g.Join(l1, l2);
            g.Join(l1, shop);
            g.Join(l2, l3);
            g.Join(l3, l4);
            g.Join(l4, l5);
            g.Join(l5, l6);
            g.Join(l6, boss);
            return g;
        }
    }
}
