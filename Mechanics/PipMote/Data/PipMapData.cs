using ECS_Base.Mechanics.WorldMap.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>
    /// Chapter 1's world map (1280x720 screen coordinates): Wren's house, seven levels, three secret levels opened by
    /// secret exits, Burr's shop and Thornback's arena. Requirement keys: a level id = that level cleared, <c>id*</c> = its
    /// secret exit used, <c>a|b</c> = either one (resolved by <see cref="Systems.PipMapSystem.IsCleared"/>).
    /// </summary>
    public static class PipMapData
    {
        public const string Home = "home", Shop = "shop", Boss = "1-B";

        /// <summary>Secret level id -> the level whose secret exit opens it.</summary>
        public static readonly (string Secret, string From)[] SecretExits = { ("S-1", "1-2"), ("S-2", "1-4"), ("S-3", "1-6") };

        public static WorldMapGraph Build()
        {
            var g = new WorldMapGraph();
            int home = g.Add(new WorldMapNode(Home, new Vector2(110, 500)));
            int l1 = g.Add(new WorldMapNode("1-1", new Vector2(240, 500)));
            int shop = g.Add(new WorldMapNode(Shop, new Vector2(240, 610), "1-1"));
            int l2 = g.Add(new WorldMapNode("1-2", new Vector2(370, 390), "1-1"));
            int s1 = g.Add(new WorldMapNode("S-1", new Vector2(440, 225), "1-2*"));
            int l3 = g.Add(new WorldMapNode("1-3", new Vector2(520, 440), "1-2"));
            int l4 = g.Add(new WorldMapNode("1-4", new Vector2(660, 330), "1-3|S-1"));
            int s2 = g.Add(new WorldMapNode("S-2", new Vector2(700, 560), "1-4*"));
            int l5 = g.Add(new WorldMapNode("1-5", new Vector2(800, 230), "1-4"));
            int l6 = g.Add(new WorldMapNode("1-6", new Vector2(930, 390), "1-5|S-2"));
            int s3 = g.Add(new WorldMapNode("S-3", new Vector2(1070, 250), "1-6*"));
            int l7 = g.Add(new WorldMapNode("1-7", new Vector2(1010, 530), "1-6"));
            int boss = g.Add(new WorldMapNode(Boss, new Vector2(1160, 580), "1-7"));
            g.Join(home, l1);
            g.Join(l1, shop);
            g.Join(l1, l2);
            g.Join(l2, l3);
            g.Join(l2, s1);
            g.Join(s1, l4);
            g.Join(l3, l4);
            g.Join(l4, l5);
            g.Join(l4, s2);
            g.Join(s2, l6);
            g.Join(l5, l6);
            g.Join(l6, s3);
            g.Join(l6, l7);
            g.Join(l7, boss);
            return g;
        }

        public static bool IsSecretLevel(string id) => id != null && id.StartsWith("S-");

        /// <summary>Resolves a requirement key (<c>id</c>, <c>id*</c>, <c>a|b</c>) against a save.</summary>
        public static bool Meets(string key, PipSaveData save, bool allOpen = false)
        {
            if (allOpen || key == Home || key == Shop) return true;
            if (key.Contains('|'))
            {
                foreach (var part in key.Split('|')) if (Meets(part, save, allOpen)) return true;
                return false;
            }
            if (key.EndsWith("*"))
            {
                string id = key.Substring(0, key.Length - 1);
                return save.Levels.TryGetValue(id, out var r) && r.SecretExit;
            }
            return save.IsCleared(key);
        }
    }
}
