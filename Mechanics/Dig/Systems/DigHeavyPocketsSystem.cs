using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// HEAVY POCKETS (approved hook 3), shift levels only: carried gold and iron weigh you down. Each frame the load
    /// (DigReasonsRules.Load: gold + iron against the carry cap) sets the player's LoadSlow / LoadJumpLoss, which
    /// DigPlayerMotion applies (walk -30%, jump height -30% at a full satchel). Banking at a lift empties the satchel,
    /// so the next level starts light. Off (scenario heavy:off, dev key F8) = both stay 0, the old feel. Runs before
    /// DigPlayerSystem.
    /// </summary>
    public class DigHeavyPocketsSystem
    {
        private readonly DigReasonsPreference _preference;
        private KeyboardState _previous;

        public DigHeavyPocketsSystem(DigReasonsPreference preference = null) { _preference = preference; }

        public void Update(World world)
        {
            var keyboard = InputDevices.Keyboard();
            bool toggle = DevMode.Enabled && keyboard.IsKeyDown(Keys.F8) && _previous.IsKeyUp(Keys.F8);
            _previous = keyboard;
            bool shift = DigShiftSystem.TryGetLevel(world, out var levelEntity, out _);
            bool on = false;
            if (shift)
            {
                var sw = world.TryGetComponent<DigReasonsSwitchComponent>(levelEntity, out var s) ? s : new DigReasonsSwitchComponent { HeavyPockets = _preference?.HeavyPockets ?? true };
                if (toggle)
                {
                    sw.HeavyPockets = !sw.HeavyPockets;
                    if (_preference != null) _preference.HeavyPockets = sw.HeavyPockets;
                    DigFeedbackUtils.Announce(world, sw.HeavyPockets ? "HEAVY POCKETS ON" : "HEAVY POCKETS OFF");
                }
                world.AddComponent(levelEntity, sw);
                on = sw.HeavyPockets;
            }
            Apply(world, on);
        }

        /// <summary>Sets every player's load penalties (0 when off or outside a shift). Public for tests.</summary>
        public static void Apply(World world, bool on)
        {
            foreach (var e in world.Query<DigPlayerComponent>().ToList())
            {
                var p = world.GetComponent<DigPlayerComponent>(e);
                float load = on ? DigReasonsRules.Load(p) : 0f;
                float slow = on ? 1f - DigReasonsRules.SpeedFactor(load) : 0f;
                float jump = on ? 1f - DigReasonsRules.JumpSpeedFactor(load) : 0f;
                if (p.LoadSlow == slow && p.LoadJumpLoss == jump) continue;
                p.LoadSlow = slow;
                p.LoadJumpLoss = jump;
                world.AddComponent(e, p);
            }
        }

        public static bool IsOn(World world) =>
            DigShiftSystem.TryGetLevel(world, out var levelEntity, out _) && world.TryGetComponent<DigReasonsSwitchComponent>(levelEntity, out var s) && s.HeavyPockets;
    }
}
