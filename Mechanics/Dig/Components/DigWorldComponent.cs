namespace ECS_Base.Mechanics.Dig.Components
{
    public enum DigCellType : byte
    {
        Empty = 0,
        Dirt = 1,
        Rock = 2,
        Gold = 3,
        Iron = 4,
        Bedrock = 5
    }

    public struct DigWorldComponent
    {
        public int Width;
        public int Height;
        public int SurfaceY;
        public byte[] Cells;
        public bool TextureDirty;
        public bool HasDirtyBounds;
        public int DirtyMinX;
        public int DirtyMinY;
        public int DirtyMaxX;
        public int DirtyMaxY;
        public float SettleTimer;
        public int Seed;

        public DigWorldComponent(int width, int height, int surfaceY, byte[] cells, int seed)
        {
            Width = width;
            Height = height;
            SurfaceY = surfaceY;
            Cells = cells;
            TextureDirty = true;
            HasDirtyBounds = true;
            DirtyMinX = 0;
            DirtyMinY = 0;
            DirtyMaxX = width - 1;
            DirtyMaxY = height - 1;
            SettleTimer = 0f;
            Seed = seed;
        }

        public int Index(int x, int y) => (y * Width) + x;

        public void MarkDirty(int x, int y)
        {
            if (!HasDirtyBounds)
            {
                DirtyMinX = x;
                DirtyMaxX = x;
                DirtyMinY = y;
                DirtyMaxY = y;
                HasDirtyBounds = true;
            }
            else
            {
                if (x < DirtyMinX) DirtyMinX = x;
                if (y < DirtyMinY) DirtyMinY = y;
                if (x > DirtyMaxX) DirtyMaxX = x;
                if (y > DirtyMaxY) DirtyMaxY = y;
            }
        }

        public void MarkDirtyRect(int minX, int minY, int maxX, int maxY)
        {
            if (!HasDirtyBounds)
            {
                DirtyMinX = minX;
                DirtyMinY = minY;
                DirtyMaxX = maxX;
                DirtyMaxY = maxY;
                HasDirtyBounds = true;
            }
            else
            {
                if (minX < DirtyMinX) DirtyMinX = minX;
                if (minY < DirtyMinY) DirtyMinY = minY;
                if (maxX > DirtyMaxX) DirtyMaxX = maxX;
                if (maxY > DirtyMaxY) DirtyMaxY = maxY;
            }
        }

        public void ClearDirtyBounds()
        {
            HasDirtyBounds = false;
        }
    }
}
