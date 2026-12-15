using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    /// <summary>A magma light (one per magma pool / pocket). It only shines while the magma touches open air.</summary>
    public struct DigMagmaLightComponent
    {
        public float Radius;
    }
}

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Magma lights (2026-12-15). Off-route MAGMA DEEP pockets are buried in solid rock; their light used to punch a
    /// hole in the darkness anyway, so a pocket nobody had dug to showed as a big bright orange disc floating in the
    /// black rock. Now a magma light shines only while open air is within <see cref="ExposedReach"/> of it (re-checked
    /// every <see cref="RefreshSeconds"/>, so digging toward a pocket lights it up); buried magma stays a faint shape
    /// under the darkness like the rest of the rock.
    /// </summary>
    public static class DigMagmaLights
    {
        public const float Radius = 26f;
        /// <summary>Open air this close (px) to the light point counts as exposed (pockets have radius 5-10).</summary>
        public const int ExposedReach = 14;
        public const float RefreshSeconds = 0.4f;

        public static void Spawn(World world, Vector2 at)
        {
            var glow = world.CreateEntity();
            world.AddComponent(glow, new PositionComponent(at.X, at.Y));
            world.AddComponent(glow, new DigMagmaLightComponent { Radius = Radius });
            // Starts dark: the first refresh lights the exposed ones.
            world.AddComponent(glow, new LightSourceComponent(0f, 0.75f, 0.2f));
        }

        /// <summary>Is any open (empty) cell within <paramref name="reach"/> px of (x, y)?</summary>
        public static bool NearAir(in DigWorldComponent map, int x, int y, int reach)
        {
            for (int dy = -reach; dy <= reach; dy += 2)
                for (int dx = -reach; dx <= reach; dx += 2)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < map.Width && ny < map.Height && map.Cells[ny * map.Width + nx] == (byte)DigCellType.Empty) return true;
                }
            return false;
        }

        /// <summary>Turns each magma light on or off by whether its magma is exposed.</summary>
        public static void Refresh(World world, in DigWorldComponent map)
        {
            foreach (var e in world.Query<DigMagmaLightComponent, LightSourceComponent, PositionComponent>())
            {
                var at = world.GetComponent<PositionComponent>(e).Value;
                float want = NearAir(map, (int)at.X, (int)at.Y, ExposedReach) ? world.GetComponent<DigMagmaLightComponent>(e).Radius : 0f;
                var light = world.GetComponent<LightSourceComponent>(e);
                if (light.Radius == want) continue;
                light.Radius = want;
                world.AddComponent(e, light);
            }
        }
    }
}
