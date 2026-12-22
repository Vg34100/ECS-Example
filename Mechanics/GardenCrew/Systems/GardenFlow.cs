using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.GardenCrew.Components;

namespace ECS_Base.Mechanics.GardenCrew.Systems
{
    /// <summary>Screen helpers: every gameplay system is suspended unless the game is on the Playing screen.</summary>
    public static class GardenFlow
    {
        public static GardenScreen Screen(World world)
        {
            foreach (var e in world.Query<GardenFlowComponent>())
                return world.GetComponent<GardenFlowComponent>(e).Screen;
            return GardenScreen.Playing;
        }

        public static bool IsPlaying(World world) => Screen(world) == GardenScreen.Playing;

        public static bool IsSuspended(World world) => !IsPlaying(world);

        public static void Set(World world, GardenScreen screen, GardenScreen? returnTo = null)
        {
            foreach (var e in world.Query<GardenFlowComponent>())
            {
                var flow = world.GetComponent<GardenFlowComponent>(e);
                if (returnTo.HasValue) flow.ReturnTo = returnTo.Value;
                flow.Screen = screen;
                flow.ScreenTime = 0f;
                world.AddComponent(e, flow);
                GameplayPauseSync(world, screen);
                return;
            }
            var created = world.CreateEntity();
            world.AddComponent(created, new GardenFlowComponent { Screen = screen, ReturnTo = returnTo ?? GardenScreen.Playing });
            GameplayPauseSync(world, screen);
        }

        private static void GameplayPauseSync(World world, GardenScreen screen)
        {
            bool paused = screen != GardenScreen.Playing;
            foreach (var e in world.Query<GameplayPauseComponent>())
            {
                world.AddComponent(e, new GameplayPauseComponent(paused));
                return;
            }
            world.AddComponent(world.CreateEntity(), new GameplayPauseComponent(paused));
        }
    }
}
