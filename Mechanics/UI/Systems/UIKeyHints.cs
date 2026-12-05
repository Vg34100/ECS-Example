using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.UI.Components;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// The one format for key prompts: a drawn keycap plus an action word, labelled for the device the player is
    /// using right now (<see cref="InputDeviceTracker"/>). Menus build rows from these instead of writing
    /// "[ENTER / A] SELECT" strings, so keyboard players see keys and pad players see buttons.
    /// </summary>
    public static class UIKeyHints
    {
        /// <summary>Keycap tokens drawn as arrow glyphs.</summary>
        public const string UpDown = "@UPDOWN", LeftRight = "@LEFTRIGHT", Arrows = "@ARROWS";

        public static bool Gamepad => InputDeviceTracker.IsGamepad;

        public static string ConfirmKey => Gamepad ? "A" : "ENTER";
        public static string BackKey => Gamepad ? "B" : "ESC";
        /// <summary>Vertical navigation: arrow glyphs on keyboard, the d-pad on a pad.</summary>
        public static string VerticalKey => Gamepad ? "D-PAD" : UpDown;
        public static string HorizontalKey => Gamepad ? "D-PAD" : LeftRight;

        public static UIKeyHint Confirm(string action = "SELECT") => new UIKeyHint(ConfirmKey, action);
        public static UIKeyHint Back(string action = "BACK") => new UIKeyHint(BackKey, action);
        public static UIKeyHint Vertical(string action = "SELECT") => new UIKeyHint(VerticalKey, action);
        public static UIKeyHint Horizontal(string action) => new UIKeyHint(HorizontalKey, action);
        public static UIKeyHint Key(string keyboard, string gamepad, string action) => new UIKeyHint(Gamepad ? gamepad : keyboard, action);

        public static UIKeyHint[] Row(params UIKeyHint[] hints) => hints;

        /// <summary>Plain-text form, e.g. for logs: "[ENTER] SELECT   [ESC] BACK".</summary>
        public static string Format(UIKeyHint[] hints)
        {
            if (hints == null || hints.Length == 0) return string.Empty;
            var parts = new string[hints.Length];
            for (int i = 0; i < hints.Length; i++) parts[i] = hints[i].ToString();
            return string.Join("   ", parts);
        }

        /// <summary>Reads "[TAB] SKIP" (or plain "SKIP") into a hint, so older prompt strings draw as keycaps too.</summary>
        public static UIKeyHint Parse(string text)
        {
            text = (text ?? string.Empty).Trim();
            if (text.StartsWith("[") && text.IndexOf(']') > 1)
            {
                int close = text.IndexOf(']');
                return new UIKeyHint(text.Substring(1, close - 1).Trim(), text.Substring(close + 1).Trim());
            }
            return new UIKeyHint(string.Empty, text);
        }

        public static bool IsGlyph(string key) => key == UpDown || key == LeftRight || key == Arrows;
    }
}
