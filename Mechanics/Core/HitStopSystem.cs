namespace ECS_Base.Mechanics.Core
{
    public class HitStopSystem
    {
        private static float _freezeTimer = 0f;

        public static bool IsHitStopActive => _freezeTimer > 0f;

        public static void TriggerHitStop(float durationSeconds)
        {
            _freezeTimer = durationSeconds;
        }

        public void Update(float deltaTime)
        {
            if (_freezeTimer > 0f)
            {
                _freezeTimer -= deltaTime;
                if (_freezeTimer < 0f) _freezeTimer = 0f;
            }
        }
    }
}
