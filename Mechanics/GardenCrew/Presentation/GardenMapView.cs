using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.Terrain3D.Data;
using ECS_Base.Mechanics.Terrain3D.Presentation;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Presentation
{
    /// <summary>
    /// Colors of the map screen: grass by height, worn paths, rock faces, the shed's concrete and floor, water; places
    /// the keeper has not walked into yet are drawn faded (the shape of the land shows, the details don't).
    /// </summary>
    public static class GardenMapView
    {
        public static Color[] Pixels(TerrainHeightField field, GardenProgress progress, int width, int height) =>
            TerrainMapImage.Build(field, width, height, (x, z, h) => ColorAt(field, progress, x, z, h), contour: 1f);

        public static Color ColorAt(TerrainHeightField field, GardenProgress progress, float x, float z, float h)
        {
            Color c;
            if (field.WaterDepthAt(x, z) > .02f)
                c = Color.Lerp(new Color(110, 170, 220), new Color(50, 96, 160), MathHelper.Clamp(field.WaterDepthAt(x, z) / 1.4f, 0f, 1f));
            else
                switch ((GardenSurface)field.SurfaceAt(x, z))
                {
                    case GardenSurface.Path:
                    case GardenSurface.PathEdge: c = new Color(214, 176, 120); break;
                    case GardenSurface.Rock: c = new Color(150, 146, 140); break;
                    case GardenSurface.Gravel: c = new Color(176, 170, 150); break;
                    case GardenSurface.Concrete: c = new Color(170, 172, 176); break;
                    case GardenSurface.Planks: c = new Color(150, 112, 80); break;
                    case GardenSurface.Soil: c = new Color(120, 92, 66); break;
                    case GardenSurface.Moss: c = new Color(120, 170, 70); break;
                    case GardenSurface.Clover: c = new Color(90, 170, 90); break;
                    default: c = Color.Lerp(new Color(86, 150, 70), new Color(170, 200, 110), MathHelper.Clamp(h / 7f, 0f, 1f)); break;
                }
            if (progress != null && !progress.HasVisited(GardenMap.RegionAt(new Vector3(x, h, z)).Area))
            {
                float g = (c.R + c.G + c.B) / 3f / 255f;
                c = Color.Lerp(new Color(g * .5f, g * .52f, g * .5f), c, .25f);
            }
            return c;
        }
    }
}
