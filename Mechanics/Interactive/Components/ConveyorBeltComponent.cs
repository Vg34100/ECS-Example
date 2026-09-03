using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct ConveyorBeltComponent
    {
        public float BeltSpeed; // Positive = Right, Negative = Left
        public int Width;
        public int Height;

        public ConveyorBeltComponent(float beltSpeed = 220f, int width = 200, int height = 24)
        {
            BeltSpeed = beltSpeed;
            Width = width;
            Height = height;
        }
    }
}
