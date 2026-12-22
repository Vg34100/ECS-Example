using System.Runtime.CompilerServices;
using ECS_Base.Mechanics.Core;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Terrain3D.Data
{
    /// <summary>
    /// The terrain of a world (at most one). Shared 3D systems ask <see cref="For"/> once per update and then
    /// <see cref="Height"/> per body: a world without terrain is flat ground at height 0, so flat games are unchanged.
    /// Stored per world instance (not a static field), so parallel tests and restarts never share it.
    /// </summary>
    public static class TerrainGround
    {
        private static readonly ConditionalWeakTable<World, TerrainHeightField> Fields = new ConditionalWeakTable<World, TerrainHeightField>();

        public static void Attach(World world, TerrainHeightField field)
        {
            Fields.Remove(world);
            if (field != null) Fields.Add(world, field);
        }

        public static TerrainHeightField For(World world) =>
            world != null && Fields.TryGetValue(world, out var field) ? field : null;

        /// <summary>Ground height under (x, z), 0 without terrain.</summary>
        public static float Height(TerrainHeightField field, float x, float z) => field?.HeightAt(x, z) ?? 0f;

        public static float Height(TerrainHeightField field, Vector3 p) => field?.HeightAt(p.X, p.Z) ?? 0f;

        /// <summary>One-off lookup (finds the field each call: use <see cref="For"/> in loops).</summary>
        public static float Height(World world, Vector3 p) => Height(For(world), p);

        /// <summary><paramref name="p"/> with Y set to the ground plus <paramref name="above"/>.</summary>
        public static Vector3 OnGround(TerrainHeightField field, Vector3 p, float above = 0f) =>
            new Vector3(p.X, Height(field, p) + above, p.Z);
    }
}
