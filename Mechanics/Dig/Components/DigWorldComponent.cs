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
        Granite = 9,
        /// <summary>MAGMA DEEP hazard: solid, burns on touch, only bombs clear it.</summary>
        Magma = 10,
        /// <summary>MAGMA DEEP ore: worth the most gold; hard (drill needs a hardened bit).</summary>
        Crystal = 11,
        /// <summary>GEM pocket ore (every biome): worth the most per cell, hard, placed off the route (DigPocketPlanner).</summary>
        Gem = 12,
        /// <summary>TOPSOIL signature ore (DigOres): pays twice the biome's gold.</summary>
        Copper = 13,
        /// <summary>STONE CAVERNS signature ore (DigOres): pays twice the biome's gold.</summary>
        Cobalt = 14,
        /// <summary>MAGMA DEEP signature ore (DigOres): pays twice the biome's gold.</summary>
        Emberite = 15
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
        /// <summary>Chunks the collapse pass must look at next tick (cells changed in or next to them). Separate from the render dirty flags.</summary>
        public bool[] SettleChunks;
        /// <summary>
        /// Dig progress per cell in dig points (DigMaterials.Toughness), allocated on the first hit. Reset whenever the
        /// cell changes (DigWorldUtils.SetCell). Read it to draw cracks: damage / toughness = how broken.
        /// </summary>
        public byte[] CellDamage;
        /// <summary>Indices of cells that took damage (may hold stale entries whose damage went back to 0): the crack overlay walks this, never the whole map.</summary>
        public System.Collections.Generic.List<int> DamagedCells;
        /// <summary>Shift levels are one biome top to bottom; null = depth bands (DIVE, CONTRACT, title).</summary>
        public ECS_Base.Mechanics.Dig.Data.DigBiome FixedBiome;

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
            SettleChunks = new bool[ChunkColumns * ChunkRows];
            Array.Fill(SettleChunks, true);
        }

        /// <summary>A cell changed at (x, y): the collapse pass re-checks the chunks around it (support reaches 4 cells).</summary>
        public void MarkSettle(int x, int y)
        {
            if (SettleChunks == null || SettleChunks.Length != ChunkColumns * ChunkRows)
                SettleChunks = new bool[ChunkColumns * ChunkRows];
            int c0 = Math.Clamp((x - 4) / ChunkSize, 0, ChunkColumns - 1), c1 = Math.Clamp((x + 4) / ChunkSize, 0, ChunkColumns - 1);
            int r0 = Math.Clamp((y - 4) / ChunkSize, 0, ChunkRows - 1), r1 = Math.Clamp((y + 1) / ChunkSize, 0, ChunkRows - 1);
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                    SettleChunks[r * ChunkColumns + c] = true;
        }

        public int Index(int x, int y) => (y * Width) + x;

        public int DamageAt(int x, int y)
        {
            if (CellDamage == null || x < 0 || y < 0 || x >= Width || y >= Height) return 0;
            return CellDamage[Index(x, y)];
        }

        /// <summary>Sets a cell's dig progress (allocates the damage map on first use).</summary>
        public void SetDamage(int x, int y, int damage)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return;
            if (CellDamage == null || CellDamage.Length != Width * Height) CellDamage = new byte[Width * Height];
            DamagedCells ??= new System.Collections.Generic.List<int>();
            int index = Index(x, y);
            byte value = (byte)Math.Clamp(damage, 0, 255);
            if (CellDamage[index] == 0 && value > 0)
            {
                DamagedCells.Add(index);
                if (DamagedCells.Count >= 4096 && DamagedCells.Count % 1024 == 0) CompactDamagedCells();
            }
            CellDamage[index] = value;
        }

        /// <summary>Drops stale entries (cells whose damage is back to 0).</summary>
        public void CompactDamagedCells()
        {
            if (DamagedCells == null || CellDamage == null) return;
            var damage = CellDamage;
            DamagedCells.RemoveAll(i => damage[i] == 0);
        }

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
