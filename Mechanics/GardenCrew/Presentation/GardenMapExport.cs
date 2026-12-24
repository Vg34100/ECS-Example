using System.Collections.Generic;
using System.IO;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.MapExport.Data;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Presentation
{
    /// <summary>
    /// The whole garden as one PNG (headless: <c>ECS-Base.exe garden --export-map &lt;dir&gt;</c>, or tests with
    /// GARDEN_MAP_EXPORT=&lt;dir&gt;): the map screen's colors with everything visited and every crossing open, region
    /// names, dial pieces (gold) and treasures (white), the nest, and the round-4 puzzle pieces.
    /// </summary>
    public static class GardenMapExport
    {
        public const int PixelsPerMeter = 7;

        public static string[] Export(string directory)
        {
            Directory.CreateDirectory(directory);
            var field = GardenMap.BuildTerrain(true, true, true);
            var all = GardenSaveStore.NewGame();
            foreach (GardenArea a in System.Enum.GetValues(typeof(GardenArea))) all.Visit(a);
            int w = (int)((GardenMap.Max.X - GardenMap.Min.X) * PixelsPerMeter), h = (int)((GardenMap.Max.Y - GardenMap.Min.Y) * PixelsPerMeter);
            // A margin round the garden so names near the edge aren't cut off.
            const int Pad = 110, Top = 40;
            var ground = new CpuImage(w, h, Color.Black);
            var px = GardenMapView.Pixels(field, all, w, h);
            System.Array.Copy(px, ground.Pixels, px.Length);
            var img = new CpuImage(w + Pad * 2, h + Top + Pad / 2, new Color(28, 34, 30));
            img.Paste(ground, Pad, Top);
            var rect = new Rectangle(Pad, Top, w, h);
            Vector2 M(float x, float z) => Terrain3D.Presentation.TerrainMapImage.ToMap(field, new Vector2(x, z), rect);

            // Decks (bridge, hose, roots) drawn as planks.
            foreach (var d in field.Decks)
            {
                var a = M(d.Min.X, d.Min.Y); var b = M(d.Max.X, d.Max.Y);
                img.FillRect((int)a.X, (int)a.Y, (int)(b.X - a.X), (int)(b.Y - a.Y), d.Id == GardenMap.HoseDeck ? new Color(70, 150, 70) : new Color(150, 110, 70));
            }
            // Sprinkler circle, valve, hose hook.
            var s = M(GardenMap.Sprinkler.X, GardenMap.Sprinkler.Y);
            for (int i = 0; i < 64; i++)
            {
                float t0 = i / 64f * MathHelper.TwoPi, t1 = (i + 1) / 64f * MathHelper.TwoPi;
                float r = GardenMap.SprinklerRadius * PixelsPerMeter;
                img.Line(s.X + System.MathF.Cos(t0) * r, s.Y + System.MathF.Sin(t0) * r, s.X + System.MathF.Cos(t1) * r, s.Y + System.MathF.Sin(t1) * r, new Color(150, 200, 255));
            }
            img.FillCircle(s.X, s.Y, 5, new Color(150, 200, 255));
            var v = M(GardenMap.SprinklerValve.X, GardenMap.SprinklerValve.Z);
            img.FillCircle(v.X, v.Y, 6, new Color(200, 50, 40));
            var hk = M(GardenMap.HoseHook.X, GardenMap.HoseHook.Z);
            img.FillRect((int)hk.X - 4, (int)hk.Y - 4, 8, 8, new Color(70, 150, 70));
            // Nest.
            var n = M(GardenRules.NestPosition.X, GardenRules.NestPosition.Z);
            img.FillRect((int)n.X - 9, (int)n.Y - 9, 18, 18, new Color(60, 40, 24));
            img.FillRect((int)n.X - 6, (int)n.Y - 6, 12, 12, new Color(236, 196, 118));
            // Treasures.
            foreach (var t in GardenTreasures.All)
            {
                var p = M(t.Position.X, t.Position.Z);
                img.FillCircle(p.X, p.Y, t.IsDialPiece ? 9 : 6, Color.Black);
                img.FillCircle(p.X, p.Y, t.IsDialPiece ? 7 : 4, t.IsDialPiece ? new Color(250, 214, 88) : new Color(230, 230, 236));
            }
            // Names: regions, then the puzzle pieces and treasures.
            var plate = new Color(0, 0, 0, 150);
            foreach (var r in GardenMap.Regions)
            {
                if (r.Area == GardenArea.Camp) continue;
                var p = M(r.Label.X, r.Label.Y);
                img.LabelAvoiding(r.Name, (int)p.X, (int)p.Y - 30, 3, new Color(255, 244, 210), plate);
            }
            img.LabelAvoiding("NEST", (int)n.X, (int)n.Y + 14, 2, new Color(236, 196, 118), plate);
            img.LabelAvoiding("SPRINKLER", (int)s.X, (int)s.Y + 12, 2, new Color(170, 210, 255), plate);
            img.LabelAvoiding("VALVE", (int)v.X, (int)v.Y + 10, 2, new Color(255, 160, 150), plate);
            img.LabelAvoiding("HOSE", (int)hk.X, (int)hk.Y + 10, 2, new Color(150, 220, 150), plate);
            var roots = M((GardenMap.RootsMin.X + GardenMap.RootsMax.X) / 2f, GardenMap.RootsMin.Y);
            img.LabelAvoiding("ROOTS", (int)roots.X, (int)roots.Y - 20, 2, new Color(220, 190, 150), plate);
            foreach (var t in GardenTreasures.All)
            {
                var p = M(t.Position.X, t.Position.Z);
                img.LabelAvoiding(t.Name, (int)p.X, (int)p.Y + 12, 2, t.IsDialPiece ? new Color(250, 214, 88) : new Color(230, 230, 236), plate);
            }
            img.Label("GARDEN CREW - ROUND 4 (ALL CROSSINGS OPEN)", img.Width / 2, 10, 3, Color.White, plate);
            string path = Path.Combine(directory, "garden-map.png");
            PngWriter.Write(img, path);
            return new[] { path };
        }
    }
}
