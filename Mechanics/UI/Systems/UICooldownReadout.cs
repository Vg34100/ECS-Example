using System;
using System.Globalization;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>Recharge readout for <see cref="UILoadoutDisplayComponent"/>: fill fraction, seconds text and the READY pulse.</summary>
    public static class UICooldownReadout
    {
        /// <summary>How long the READY pulse lasts.</summary>
        public const float ReadyPulseSeconds = .6f;

        /// <summary>Share of the recharge still to go: 1 just used, 0 ready (0 when there is no recharge).</summary>
        public static float Remaining01(float remaining, float total) =>
            total <= 0f || remaining <= 0f ? 0f : Math.Clamp(remaining / total, 0f, 1f);

        /// <summary>Charged share: 0 just used, 1 ready.</summary>
        public static float Charged01(float remaining, float total) => 1f - Remaining01(remaining, total);

        public static bool IsReady(float remaining) => remaining <= 0f;

        /// <summary>The dark icon well of a card: a square on the left, or the lower part of a compact card.</summary>
        public static Rectangle IconWell(Rectangle bounds, bool compact) => compact
            ? new Rectangle(bounds.X + 4, bounds.Y + 22, bounds.Width - 8, bounds.Height - 26)
            : new Rectangle(bounds.X + 5, bounds.Y + 5, bounds.Height - 10, bounds.Height - 10);

        /// <summary>Width reserved for the seconds readout at the right end of a full card's name line.</summary>
        public const int SecondsWidth = 34;

        /// <summary>
        /// Where the seconds-left number goes. Full cards: the right end of the name line, clear of the icon
        /// (the name is shortened to make room). Compact cards: the icon well itself (the icon is hidden while it shows).
        /// </summary>
        public static Rectangle SecondsBox(Rectangle bounds, bool compact) => compact
            ? IconWell(bounds, true)
            : new Rectangle(bounds.Right - 8 - SecondsWidth, bounds.Y + 27, SecondsWidth, 22);

        /// <summary>A card shows charge pips when it has more than one charge or a bonus charge.</summary>
        public static bool ShowsCharges(in UILoadoutDisplayComponent display) => display.ChargesMax > 1 || display.ChargeBonus;

        public const int ChargePipWidth = 9, ChargePipHeight = 5, ChargePipGap = 3;

        /// <summary>
        /// Charge pip <paramref name="pip"/> of <paramref name="count"/> (the bonus pip last). Full cards: a row at the right end of
        /// the hint line; compact cards: centred along the bottom of the icon well.
        /// </summary>
        public static Rectangle ChargePip(Rectangle bounds, bool compact, int pip, int count)
        {
            int row = count * ChargePipWidth + (count - 1) * ChargePipGap;
            int x = compact ? bounds.Center.X - row / 2 : bounds.Right - 8 - row;
            int y = compact ? bounds.Bottom - 11 : bounds.Y + 11;
            return new Rectangle(x + pip * (ChargePipWidth + ChargePipGap), y, ChargePipWidth, ChargePipHeight);
        }

        /// <summary>"7", "2.4", "0.3": whole seconds (rounded up) from 3 s, tenths below. Empty when ready.</summary>
        public static string SecondsText(float remaining)
        {
            if (remaining <= 0f) return string.Empty;
            if (remaining >= 3f) return ((int)MathF.Ceiling(remaining)).ToString(CultureInfo.InvariantCulture);
            float tenths = MathF.Ceiling(remaining * 10f) / 10f;
            return tenths.ToString("0.0", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Feeds one frame of a slot's recharge into the card. A jump up in <paramref name="remaining"/> starts a new
        /// recharge (its length is remembered as the total); reaching zero starts the READY pulse, but only for recharges of
        /// at least <paramref name="pulseAbove"/> seconds, so rapid fire does not pulse constantly.
        /// </summary>
        public static void Feed(ref UILoadoutDisplayComponent display, float remaining, float deltaTime, float pulseAbove = .5f)
        {
            remaining = Math.Max(0f, remaining);
            bool cameBack = display.CooldownRemaining > 0f && remaining <= 0f && display.CooldownTotal >= pulseAbove;
            if (remaining > display.CooldownRemaining + .0001f) display.CooldownTotal = remaining;
            display.CooldownRemaining = remaining;
            display.ReadyPulse = cameBack ? 1f : Math.Max(0f, display.ReadyPulse - Math.Max(0f, deltaTime) / ReadyPulseSeconds);
        }
    }
}
