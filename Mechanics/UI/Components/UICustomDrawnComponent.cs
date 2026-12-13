namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>
    /// Tag: the shared UI systems skip drawing this entity's HUD/menu components (resource display, tool palette,
    /// context prompt, selection menu, segmented bar). The data stays where game systems read and write it; the
    /// prototype draws it in its own visual style. Opt-in: untagged entities draw exactly as before.
    /// </summary>
    public struct UICustomDrawnComponent
    {
    }
}
