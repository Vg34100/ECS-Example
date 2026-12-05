namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Debounced pointer clicks for a screen that opens over gameplay (e.g. level-up cards): a click counts only if
    /// the button was pressed while the screen was open and accepting input, and released over the same target.
    /// A held fire button, or the click that closed another screen, can never pick something here.
    /// </summary>
    public struct UIClickGate
    {
        private int _armed; // target index + 1 (0 = nothing armed), so default(UIClickGate) is disarmed

        /// <summary>
        /// Feed one frame. <paramref name="enabled"/>: the screen is open and past its input lockout. <paramref name="hovered"/>:
        /// target under the pointer or -1. Returns the clicked target, or -1.
        /// </summary>
        public int Update(bool enabled, int hovered, bool pressed, bool released)
        {
            if (!enabled) { _armed = 0; return -1; }
            if (pressed) _armed = hovered >= 0 ? hovered + 1 : 0;
            if (!released) return -1;
            int clicked = _armed > 0 && hovered == _armed - 1 ? hovered : -1;
            _armed = 0;
            return clicked;
        }

        public bool IsArmed => _armed > 0;
    }
}
