using ECS_Base.Mechanics.Dig.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>
    /// The prison terminal look of Dig's front screens and shops (2026-12-15 pick: the terminal theme with a calm
    /// palette): muted green-grey phosphor on near-black, thin rule lines, no bezel. Orange is kept for the one focused
    /// element on screen; currency numbers keep their ore colours.
    /// </summary>
    public static class DigTerminal
    {
        public static readonly Color Back = new Color(11, 14, 13);
        public static readonly Color Panel = new Color(16, 20, 18);
        public static readonly Color Raised = new Color(24, 30, 27);
        public static readonly Color Line = new Color(44, 56, 51);
        public static readonly Color LineBright = new Color(74, 92, 84);
        public static readonly Color Text = new Color(178, 196, 182);
        public static readonly Color Dim = new Color(104, 122, 112);
        public static readonly Color Bright = new Color(224, 234, 224);
        public static readonly Color Good = new Color(124, 204, 164);
        public static readonly Color Bad = new Color(214, 112, 92);
        /// <summary>The focused element only.</summary>
        public static readonly Color Focus = DigUiPalette.Orange;

        public static Color Currency(DigShopCurrency currency) => currency switch
        {
            DigShopCurrency.Gold => DigUiPalette.Gold,
            DigShopCurrency.Iron => DigUiPalette.Iron,
            DigShopCurrency.Gem => DigClarityRules.Gem,
            _ => Good,
        };

        /// <summary>A terminal panel: dark fill, a thin rule frame, an optional title with a rule under it.</summary>
        public static void PanelBox(DigUiPainter ui, Rectangle r, string title = null, float alpha = 1f)
        {
            ui.Rect(r, Panel * alpha);
            ui.Frame(r, Line * alpha, 1);
            if (string.IsNullOrEmpty(title)) return;
            ui.Text(title, new Vector2(r.X + 14, r.Y + 12), Dim * alpha, 2, false);
        }

        /// <summary>A menu row: plain text; the focused row gets the orange marker, frame and bright text.</summary>
        public static void Row(DigUiPainter ui, Rectangle r, string label, bool focused, bool enabled = true, float alpha = 1f, int scale = 3)
        {
            string text = label.ToUpperInvariant();
            int s = DigUiPainter.FitScale(text, r.Width - 40, scale);
            if (focused)
            {
                ui.Rect(r, Raised * alpha);
                ui.Frame(r, Focus * alpha, 2);
                ui.Rect(new Rectangle(r.X + 8, r.Y + 8, 6, r.Height - 16), Focus * alpha);
            }
            Color ink = focused ? Bright : enabled ? Text : Dim;
            ui.Text(text, new Vector2(r.X + 26, r.Center.Y - s * 7 / 2f), ink * alpha, s, false);
        }

        /// <summary>A button-like row (START SHIFT): framed even when not focused.</summary>
        public static void Button(DigUiPainter ui, Rectangle r, string label, bool focused, bool enabled = true, float alpha = 1f, int scale = 3)
        {
            ui.Rect(r, (focused ? Raised : Panel) * alpha);
            ui.Frame(r, (focused ? Focus : LineBright) * alpha, 2);
            string text = label.ToUpperInvariant();
            int s = DigUiPainter.FitScale(text, r.Width - 24, scale);
            ui.TextCentered(text, r.Center.ToVector2(), (focused ? Bright : enabled ? Text : Dim) * alpha, s, false);
        }

        /// <summary>A thin progress rule (debt): a dim track and a lit part.</summary>
        public static void Rule(DigUiPainter ui, Rectangle r, float fraction, Color lit, float alpha = 1f)
        {
            ui.Rect(r, Line * alpha);
            ui.Rect(new Rectangle(r.X, r.Y, (int)(r.Width * MathHelper.Clamp(fraction, 0f, 1f)), r.Height), lit * alpha);
        }
    }
}
