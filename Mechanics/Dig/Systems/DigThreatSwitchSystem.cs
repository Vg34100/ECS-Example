using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>What a session chose for the creature set (kept on the config across level rebuilds).</summary>
    public sealed class DigThreatPreference
    {
        /// <summary>threat:classic (default until the user has tried the new set) or threat:new.</summary>
        public DigThreatMode Mode = DigThreatMode.Classic;
    }

    /// <summary>Dev key F2: switches the creature set between CLASSIC and NEW. Levels are built with it, so the switch shows from the next level.</summary>
    public class DigThreatSwitchSystem
    {
        private readonly DigThreatPreference _preference;
        private KeyboardState _previous;

        public DigThreatSwitchSystem(DigThreatPreference preference) { _preference = preference; }

        public void Update(World world)
        {
            var keyboard = InputDevices.Keyboard();
            bool toggle = DevMode.Enabled && keyboard.IsKeyDown(Keys.F2) && _previous.IsKeyUp(Keys.F2);
            _previous = keyboard;
            if (!toggle || _preference == null) return;
            _preference.Mode = _preference.Mode == DigThreatMode.New ? DigThreatMode.Classic : DigThreatMode.New;
            DigFeedbackUtils.Announce(world, _preference.Mode == DigThreatMode.New ? "NEW CREATURES FROM THE NEXT LEVEL" : "CLASSIC CREATURES FROM THE NEXT LEVEL");
        }
    }
}
