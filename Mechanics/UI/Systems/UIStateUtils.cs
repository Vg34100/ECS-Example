using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.UI.Components;

namespace ECS_Base.Mechanics.UI.Systems
{
    public static class UIStateUtils
    {
        public static bool IsGameplayBlocked(World world)
        {
            foreach (var entity in world.Query<UIModalStateComponent>())
            {
                var modal = world.GetComponent<UIModalStateComponent>(entity);
                if (modal.IsOpen && modal.BlocksGameplay)
                    return true;
            }

            foreach (var entity in world.Query<UIScreenComponent>())
                if (world.GetComponent<UIScreenComponent>(entity).Visible)
                    return true;

            return false;
        }
    }
}
