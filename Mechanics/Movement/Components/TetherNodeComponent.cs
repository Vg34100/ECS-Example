using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Components
{
    public struct TetherNodeComponent
    {
        public float Radius;
        public float LaunchForce;

        public TetherNodeComponent(float radius = 110f, float launchForce = 850f)
        {
            Radius = radius;
            LaunchForce = launchForce;
        }
    }

    public struct TetherStateComponent
    {
        public bool IsLatched;
        public int TetherNodeEntityId;
        public Vector2 PullOffset;
        public float MaxStretch;
        public float LaunchMultiplier;

        public TetherStateComponent(int nodeEntityId, float maxStretch = 85f, float launchMultiplier = 11.5f)
        {
            IsLatched = true;
            TetherNodeEntityId = nodeEntityId;
            PullOffset = Vector2.Zero;
            MaxStretch = maxStretch;
            LaunchMultiplier = launchMultiplier;
        }

        public float TensionRatio => MathHelper.Clamp(PullOffset.Length() / MaxStretch, 0f, 1f);
    }

    public struct SlingshotLaunchBoostComponent
    {
        public float TimeRemaining;

        public SlingshotLaunchBoostComponent(float duration = 0.30f)
        {
            TimeRemaining = duration;
        }
    }
}
