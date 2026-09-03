using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct CrumblingPlatformComponent
    {
        public float DelayBeforeCrumble;
        public float Timer;
        public bool IsSteppedOn;
        public bool IsCrumbled;
        public float RespawnTimer;
        public float RespawnDelay;

        public CrumblingPlatformComponent(float delayBeforeCrumble = 0.45f, float respawnDelay = 3.5f)
        {
            DelayBeforeCrumble = delayBeforeCrumble;
            Timer = 0f;
            IsSteppedOn = false;
            IsCrumbled = false;
            RespawnDelay = respawnDelay;
            RespawnTimer = 0f;
        }
    }
}
