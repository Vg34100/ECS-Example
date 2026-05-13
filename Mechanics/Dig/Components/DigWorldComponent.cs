using System;

namespace ECS_Base.Mechanics.Dig.Components
{
    public enum DigCellType : byte
    {
        Empty = 0,
        Dirt = 1,
        Rock = 2,
        Gold = 3,
        Iron = 4,
        Bedrock = 5,
        Stone = 6,
        Andesite = 7,
        Diorite = 8,
        Granite = 9
    }

    public enum DigWallType : byte
    {
        Empty = 0,
        Dirt = 1,
        Stone = 2,
        Andesite = 3,
        Diorite = 4,
        Granite = 5,
        Shop = 6
    }

    public struct DigWorldComponent
    {
        public const int ChunkSize = 64;
        public int Width;
        public int Height;
        public int SurfaceY;
        public byte[] Cells;
        public byte[] WallCells;
        public bool TextureDirty;
        public bool[] DirtyChunks;
        public int ChunkColumns;
        public int ChunkRows;
        public float SettleTimer;
        public int Seed;

        public DigWorldComponent(int width, int height, int surfaceY, byte[] cells, byte[] wallCells, int seed)
        {
            Width = width;
            Height = height;
            SurfaceY = surfaceY;
            Cells = cells;
            WallCells = wallCells;
            TextureDirty = true;
            ChunkColumns = (width + ChunkSize - 1) / ChunkSize;
            ChunkRows = (height + ChunkSize - 1) / ChunkSize;
            DirtyChunks = new bool[ChunkColumns * ChunkRows];
            Array.Fill(DirtyChunks, true);
            SettleTimer = 0f;
            Seed = seed;
        }

        public int Index(int x, int y) => (y * Width) + x;

        public void MarkChunkDirty(int x, int y)
        {
            EnsureDirtyChunks();
            int chunkX = Math.Clamp(x / ChunkSize, 0, ChunkColumns - 1);
            int chunkY = Math.Clamp(y / ChunkSize, 0, ChunkRows - 1);
            DirtyChunks[(chunkY * ChunkColumns) + chunkX] = true;
            TextureDirty = true;
        }

        public void MarkAllChunksDirty()
        {
            EnsureDirtyChunks();
            Array.Fill(DirtyChunks, true);
            TextureDirty = true;
        }

        public void ClearDirtyChunks()
        {
            EnsureDirtyChunks();
            Array.Fill(DirtyChunks, false);
            TextureDirty = false;
        }

        public void EnsureDirtyChunks()
        {
            int expectedColumns = (Width + ChunkSize - 1) / ChunkSize;
            int expectedRows = (Height + ChunkSize - 1) / ChunkSize;
            int expectedLength = expectedColumns * expectedRows;

            if (DirtyChunks != null && DirtyChunks.Length == expectedLength && ChunkColumns == expectedColumns && ChunkRows == expectedRows)
                return;

            ChunkColumns = expectedColumns;
            ChunkRows = expectedRows;
            DirtyChunks = new bool[expectedLength];
            Array.Fill(DirtyChunks, true);
            TextureDirty = true;
        }
    }
}
