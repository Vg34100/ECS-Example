using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering3D.Components
{
    /// <summary>Sky, sun, fill, ambient and distance fog of a 3D scene (one per world; renderers fall back to <see cref="Default"/>).</summary>
    public struct Render3DEnvironmentComponent
    {
        public Color SkyColor;
        public Color SunColor;
        public Color FillColor;
        public Color AmbientColor;
        public Vector3 SunDirection;
        public Color FogColor;
        public float FogStart;
        /// <summary>Fog is off when this is not past <see cref="FogStart"/>.</summary>
        public float FogEnd;

        public static Render3DEnvironmentComponent Default => new Render3DEnvironmentComponent
        {
            SkyColor = new Color(135, 205, 250),
            SunColor = new Color(255, 245, 225),
            FillColor = new Color(115, 128, 153),
            AmbientColor = new Color(115, 122, 140),
            SunDirection = new Vector3(-.5f, -1f, -.5f),
            FogColor = new Color(135, 205, 250),
            FogStart = 0f,
            FogEnd = 0f,
        };

        public static Render3DEnvironmentComponent Find(Core.World world)
        {
            foreach (var entity in world.Query<Render3DEnvironmentComponent>())
                return world.GetComponent<Render3DEnvironmentComponent>(entity);
            return Default;
        }
    }
}
