using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Playtest;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>Bots press tool actions through the bindings (DigControls), on the mouse-aimed first slot (LMB, RMB,
    /// SHIFT, Q, R, C): the bots aim with the mouse cursor.</summary>
    public static class DigBotTools
    {
        public static string ActionOf(DigToolType tool) => tool switch
        {
            DigToolType.Drill => DigControls.Drill,
            DigToolType.Grapple => DigControls.Grapple,
            DigToolType.Bomb => DigControls.Bomb,
            DigToolType.Scanner => DigControls.Scan,
            _ => DigControls.Dig,
        };

        /// <summary>Holds (or lets go of) the tool's action this frame.</summary>
        public static void Hold(BotInput input, DigToolType tool, bool down) => Hold(input, ActionOf(tool), down);

        public static void Hold(BotInput input, string action, bool down) => input.Hold(DigControls.Map.Get(action, 0), down);

        /// <summary>Lets go of every tool action (call at the start of a bot step).</summary>
        public static void ReleaseAll(BotInput input)
        {
            foreach (var action in DigControls.Actions) Hold(input, action, false);
        }
    }
}
