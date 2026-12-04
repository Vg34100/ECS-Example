using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Playtest
{
    /// <summary>Plays a prototype by writing to <see cref="BotInput"/>; it may read the world to decide.</summary>
    public interface IPlaytestBot
    {
        /// <param name="time">Game seconds since autoplay started.</param>
        void Step(World world, float time, float deltaTime, BotInput input);
    }

    /// <summary>
    /// Implemented by game configs that ship a bot. <paramref name="name"/> comes from --bot;
    /// <paramref name="scenario"/> from --scenario (prototype-defined setup, e.g. what to spawn; empty = none).
    /// </summary>
    public interface IPlaytestable
    {
        IPlaytestBot CreatePlaytestBot(string name, string scenario);
    }
}
