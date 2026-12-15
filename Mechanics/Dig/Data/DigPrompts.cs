using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.UI.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// Dig's control prompts, following the device used last (shared <see cref="InputDeviceTracker"/>): keyboard keys
    /// on keyboard/mouse, pad buttons on a controller. Pure data (UIKeyHint key + action); DigUiPainter.Prompts draws
    /// them in Dig's pixel style (keycaps, round face buttons, a d-pad cross). Pad tokens: A, B, X, Y, DPAD, START.
    /// Pass <c>pad</c> explicitly in tests; screens use the tracker.
    /// </summary>
    public static class DigPrompts
    {
        public const string PadA = "A", PadB = "B", PadX = "X", PadY = "Y", PadDPad = "DPAD", PadStart = "START";

        public static bool Pad => InputDeviceTracker.IsGamepad;

        public static UIKeyHint Choose(bool pad, string action = "CHOOSE") => new UIKeyHint(pad ? PadDPad : "W/S", action);
        public static UIKeyHint ChooseSideways(bool pad, string action) => new UIKeyHint(pad ? PadDPad : "A/D", action);
        public static UIKeyHint Confirm(bool pad, string action = "CONFIRM") => new UIKeyHint(pad ? PadA : "ENTER", action);
        public static UIKeyHint Back(bool pad, string action = "BACK") => new UIKeyHint(pad ? PadB : "ESC", action);

        /// <summary>A list menu: choose, confirm, and (if given) back.</summary>
        public static UIKeyHint[] Menu(bool pad, string confirm = "CONFIRM", string back = null) =>
            back == null
                ? new[] { Choose(pad), Confirm(pad, confirm) }
                : new[] { Choose(pad), Confirm(pad, confirm), Back(pad, back) };

        /// <summary>A single "press to go on" prompt.</summary>
        public static UIKeyHint[] Continue(bool pad, string action = "CONTINUE") => new[] { Confirm(pad, action) };

        /// <summary>The start-shift hub: choose, buy/confirm, sideways on START AT, back to the title.</summary>
        public static UIKeyHint[] Hub(bool pad, bool onStartAt) =>
            onStartAt
                ? new[] { Choose(pad), ChooseSideways(pad, "START AT"), Back(pad, "TITLE") }
                : new[] { Choose(pad), Confirm(pad, "SELECT"), Back(pad, "TITLE") };

        public static bool IsPadButton(string key) => key == PadA || key == PadB || key == PadX || key == PadY;
    }
}
