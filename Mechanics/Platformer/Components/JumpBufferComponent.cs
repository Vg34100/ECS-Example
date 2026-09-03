namespace ECS_Base.Mechanics.Platformer.Components
{
    public struct JumpBufferComponent
    {
        public float JumpBufferWindow;
        public float BufferWindow;
        public float TimeSinceJumpPressed;
        public bool JumpBuffered;

        public JumpBufferComponent(float bufferWindow = 0.15f)
        {
            JumpBufferWindow = bufferWindow;
            BufferWindow = bufferWindow;
            TimeSinceJumpPressed = 999f;
            JumpBuffered = false;
        }

        public bool IsBuffered => JumpBuffered && TimeSinceJumpPressed < JumpBufferWindow;
        public void Consume() => JumpBuffered = false;
    }
}
