using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelTerrain.Components
{
    /// <summary>
    /// A piece of pixel terrain that came loose and is falling as one rigid body: a <see cref="Width"/> x
    /// <see cref="Height"/> mask of cell values (0 = empty, anything else = the game's material byte) at a whole-pixel
    /// <see cref="TopLeft"/>, with a fall speed under gravity. While it moves it is NOT part of the solid grid (nothing
    /// stands on a moving body); the game stamps it back into its grid when <see cref="Systems.PixelBodies.Fall{TGrid}"/>
    /// reports a landing. Build it with <see cref="Systems.PixelBodies.FromCells"/>; after editing <see cref="Cells"/>
    /// call <see cref="Systems.PixelBodies.Refresh"/>.
    /// </summary>
    public struct DetachedPixelBodyComponent
    {
        public byte[] Cells;
        public int Width;
        public int Height;
        /// <summary>World pixel of mask (0, 0).</summary>
        public Point TopLeft;
        /// <summary>Sub-pixel fall left over from the last step.</summary>
        public float Remainder;
        /// <summary>Fall speed in px/s (down is positive).</summary>
        public float VelocityY;
        public float Gravity;
        public float MaxFallSpeed;
        /// <summary>Non-empty cells (kept by Refresh).</summary>
        public int Mass;
        /// <summary>Bumps whenever <see cref="Cells"/> change (renderers rebuild their texture).</summary>
        public int Version;
        /// <summary>Mask indices whose cell below (in the mask) is empty: the only cells that can hit the ground (kept by Refresh).</summary>
        public int[] BottomEdge;
        public float Age;
        /// <summary>Game flag: this body already hurt the player once.</summary>
        public bool HitPlayer;

        public readonly bool IsEmpty => Mass <= 0;

        public readonly Rectangle Bounds => new Rectangle(TopLeft.X, TopLeft.Y, Width, Height);

        public readonly byte At(int localX, int localY)
            => (uint)localX < (uint)Width && (uint)localY < (uint)Height ? Cells[localY * Width + localX] : (byte)0;
    }
}
