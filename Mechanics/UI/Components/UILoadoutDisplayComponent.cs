using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>
    /// Small reusable icon card for an equipped combat slot: icon, keycap + slot label, item name and an optional
    /// recharge readout (fill, seconds left, a short READY pulse). The game feeds it every frame; the readout math
    /// lives in <see cref="Systems.UICooldownReadout"/>.
    /// </summary>
    public struct UILoadoutDisplayComponent
    {
        public Rectangle Bounds;
        public UIPreviewShape Shape;
        public Color Accent;
        /// <summary>Item name ("SPREAD SHOT"). Compact cards don't draw it.</summary>
        public string Label;
        /// <summary>Slot name drawn small and dim ("PRIMARY").</summary>
        public string Hint;
        /// <summary>Key or button drawn as a keycap in front of <see cref="Hint"/> ("LMB", "RT"). Empty: no keycap.</summary>
        public string KeyLabel;
        public bool Visible;
        /// <summary>Small square card (keycap, icon, recharge bar; no name), e.g. a dash indicator.</summary>
        public bool Compact;

        /// <summary>Seconds until the slot can be used again (0 = ready).</summary>
        public float CooldownRemaining;
        /// <summary>Length of the current recharge (set by <see cref="Systems.UICooldownReadout.Feed"/>).</summary>
        public float CooldownTotal;
        /// <summary>The recharge fill is only drawn for recharges at least this long (rapid fire does not flicker the card).</summary>
        public float ShowFillAbove;
        /// <summary>Seconds-left text is only drawn for recharges at least this long (short ones just fill).</summary>
        public float ShowSecondsAbove;
        /// <summary>1 the frame the slot comes back, fading to 0 (READY pulse).</summary>
        public float ReadyPulse;
        /// <summary>Reduced Flashing: the READY pulse is a steady tag, no flash or ring.</summary>
        public bool CalmPulse;
        /// <summary>
        /// Charges for slots with more than one use (e.g. two ability charges): <see cref="Charges"/> ready of
        /// <see cref="ChargesMax"/>, drawn as segmented pips; <see cref="ChargeBonus"/> adds one bonus pip. ChargesMax 1 or less
        /// and no bonus: no pips.
        /// </summary>
        public int Charges, ChargesMax;
        public bool ChargeBonus;

        public UILoadoutDisplayComponent(Rectangle bounds, string hint)
        {
            Bounds = bounds; Shape = UIPreviewShape.None; Accent = Color.White; Label = string.Empty; Hint = hint; KeyLabel = string.Empty;
            Visible = true; Compact = false; CooldownRemaining = 0f; CooldownTotal = 0f; ShowFillAbove = .3f; ShowSecondsAbove = 1f; ReadyPulse = 0f; CalmPulse = false; Charges = 0; ChargesMax = 0; ChargeBonus = false;
        }
    }
}
