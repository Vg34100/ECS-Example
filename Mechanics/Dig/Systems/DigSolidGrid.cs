using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.PixelTerrain.Data;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>Dig's cells as a PixelTerrain solid grid: any non-empty cell is solid, outside the map is solid (as DigWorldUtils.GetCell).</summary>
    public readonly struct DigSolidGrid : IPixelSolidGrid
    {
        private readonly byte[] _cells;
        private readonly int _width;
        private readonly int _height;

        public DigSolidGrid(in DigWorldComponent world)
        {
            _cells = world.Cells;
            _width = world.Width;
            _height = world.Height;
        }

        public bool IsSolid(int x, int y)
        {
            if ((uint)x >= (uint)_width || (uint)y >= (uint)_height) return true;
            return _cells[y * _width + x] != 0;
        }
    }
}
