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

        /// <summary>The start-shift hub: on the workshop list the shop prompts (choose, buy, back to the title); on the
        /// row under it choose (any direction), confirm (CHANGE on START AT), back.</summary>
        public static UIKeyHint[] Hub(bool pad, bool onShopItem, bool onStartAt = false) =>
            onShopItem ? Shop(pad, "TITLE")
            : new[] { new UIKeyHint(pad ? PadDPad : "WASD", "CHOOSE"), Confirm(pad, onStartAt ? "CHANGE START" : "SELECT"), Back(pad, "TITLE") };

        /// <summary>Use / talk / buy in the world (shop counter, lift, relay): F, pad X.</summary>
        public static UIKeyHint Interact(bool pad, string action = "USE") => new UIKeyHint(pad ? PadX : "F", action);

        /// <summary>Every shop (hub workshop, nooks, stations, DIVE, CONTRACT): choose, buy, leave. In-run shops also
        /// take the interact key as buy (it opened them), not shown to keep one prompt set.</summary>
        public static UIKeyHint[] Shop(bool pad, string back = "LEAVE") =>
            new[] { Choose(pad), Confirm(pad, "BUY"), Back(pad, back) };

        /// <summary>The CLOCK OUT / GO DEEPER panel at a lift.</summary>
        public static UIKeyHint[] LiftPanel(bool pad) => Menu(pad, "CHOOSE", "CLOSE");

        /// <summary>DIVE perk cards: sideways to choose, confirm to pick (the cards also show their number key and
        /// take a click, see <see cref="PerkKey"/>).</summary>
        public static UIKeyHint[] Perks(bool pad) => new[] { ChooseSideways(pad, "CHOOSE"), Confirm(pad, "PICK") };

        /// <summary>The number key of perk card <paramref name="index"/> (0-2) on the keyboard; none on a pad.</summary>
        public static string PerkKey(bool pad, int index) => pad ? null : (index + 1).ToString();

        public static bool IsPadButton(string key) => key == PadA || key == PadB || key == PadX || key == PadY;
    }
}
