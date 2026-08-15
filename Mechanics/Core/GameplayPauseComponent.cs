namespace ECS_Base.Mechanics.Core
{
    /// <summary>World-level pause gate owned by modal UI; reusable gameplay systems consult it before simulating.</summary>
    public struct GameplayPauseComponent
    {
        public bool IsPaused;
        public GameplayPauseComponent(bool isPaused = false) { IsPaused = isPaused; }
    }

    public static class GameplayPause
    {
        public static bool IsActive(World world)
        {
            foreach (var entity in world.Query<GameplayPauseComponent>())
                return world.GetComponent<GameplayPauseComponent>(entity).IsPaused;
            return false;
        }
    }
}
