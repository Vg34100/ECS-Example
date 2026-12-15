using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>License pieces of the run HUD (kept apart so the HUD variants stay small).</summary>
    public sealed partial class DigHudRenderer
    {
        /// <summary>A belt slot whose tool has no license yet: dark, the tool as a faint outline, a stamped LOCK
        /// plate across it. Placeholder until a padlock sprite is drawn.</summary>
        private void LockedSlot(Rectangle slot, DigBeltTool tool)
        {
            _ui.Rect(slot, DigUiPalette.Edge);
            _ui.Rect(new Rectangle(slot.X + 2, slot.Y + 2, slot.Width - 4, slot.Height - 4), new Color(18, 18, 22));
            _ui.Icon(tool.Icon, "tool-" + tool.Name, new Vector2(slot.Center.X - 12, slot.Center.Y - 12), 3, DigArtMath.Mix(tool.Main, Color.Black, 0.82f));
            var plate = new Rectangle(slot.X + 4, slot.Center.Y - 7, slot.Width - 8, 14);
            _ui.Rect(plate, DigUiPalette.Edge);
            _ui.Rect(new Rectangle(plate.X + 1, plate.Y + 1, plate.Width - 2, plate.Height - 2), DigUiPalette.HazardDark);
            _ui.TextCentered("LOCK", plate.Center.ToVector2(), DigUiPalette.Dim, 1, shadow: false);
        }
    }
}
