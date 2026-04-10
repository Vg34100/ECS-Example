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
        public float SettleTimer;
        public int Seed;

        public DigWorldComponent(int width, int height, int surfaceY, byte[] cells, int seed)
        {
            Width = width;
            Height = height;
            SurfaceY = surfaceY;
            Cells = cells;
            TextureDirty = true;
            SettleTimer = 0f;
            Seed = seed;
        }

        public int Index(int x, int y) => (y * Width) + x;
    }
}
