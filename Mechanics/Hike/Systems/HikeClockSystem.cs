using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.DayCycle.Systems;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>Runs the shared day clock during play only (menus, talks and the map stop it); footage can speed it up.</summary>
    public sealed class HikeClockSystem
    {
        private readonly TimeOfDaySystem _clock = new TimeOfDaySystem(w => HikeGame.Of(w)?.IsPlaying == true);

        public void Update(World world, float dt)
        {
            var game = HikeGame.Of(world);
            if (game == null) return;
            _clock.Update(world, dt * game.DayLengthScale);
        }
    }
}
