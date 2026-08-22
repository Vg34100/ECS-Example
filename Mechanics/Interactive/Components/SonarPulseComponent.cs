using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct SonarPulseComponent
    {
        public Vector2 Origin;
        public float CurrentRadius;
        public float MaxRadius;
        public float ExpandSpeed;
        public Color WaveColor;

        public SonarPulseComponent(Vector2 origin, float maxRadius = 320f, float expandSpeed = 480f)
        {
            Origin = origin;
            CurrentRadius = 10f;
            MaxRadius = maxRadius;
            ExpandSpeed = expandSpeed;
            WaveColor = new Color(80, 230, 255, 220);
        }
    }

    public struct ResonanceGateComponent
    {
        public bool IsOpen;
        public float TriggerRadius;

        public ResonanceGateComponent(float triggerRadius = 260f)
        {
            IsOpen = false;
            TriggerRadius = triggerRadius;
        }
    }
}
