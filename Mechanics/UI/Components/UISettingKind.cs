namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>How a row of the settings layout shows (and takes) its value.</summary>
    public enum UISettingKind
    {
        /// <summary>A named value with left/right arrows (e.g. WINDOWED / FULLSCREEN, 1.0x).</summary>
        Choice,
        /// <summary>On/off switch. Value 0 or 1.</summary>
        Toggle,
        /// <summary>Ten-step bar. Value 0..1.</summary>
        Slider,
        /// <summary>Opens another screen.</summary>
        Link
    }
}

namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>A small live preview drawn beside a settings row's description (the game feeds strength and age).</summary>
    public enum UISettingPreview
    {
        None,
        /// <summary>A ship glyph that shakes at the row's strength for a moment after a change (camera shake).</summary>
        Shake,
        /// <summary>A gamepad glyph with segmented buzz ticks that pulse at the row's strength (vibration).</summary>
        Pulse
    }
}
