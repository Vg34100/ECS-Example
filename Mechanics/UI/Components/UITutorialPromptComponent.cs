using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>
    /// A small coaching panel (title, one or two lines of body text, step pips, a progress line and a "done" tick).
    /// Drawn by <see cref="Systems.UIOverlayPanelSystem"/>; filled by whoever owns the content (e.g. the Tutorial mechanic).
    /// </summary>
    public struct UITutorialPromptComponent
    {
        public Rectangle Bounds;
        public string Title;
        public string Body;
        /// <summary>Small text in the bottom-right corner, e.g. "[TAB] SKIP".</summary>
        public string Hint;
        /// <summary>Zero-based index of the current step among <see cref="StepCount"/> pips (-1 = no pip highlighted).</summary>
        public int Step;
        public int StepCount;
        /// <summary>0..1 progress of the current step, drawn as a line along the bottom edge.</summary>
        public float Progress;
        /// <summary>The current step is complete: draws a tick and the done colour.</summary>
        public bool Done;
        public bool Visible;
        public Color Accent;
        public Color DoneColor;

        public UITutorialPromptComponent(Rectangle bounds)
        {
            Bounds = bounds;
            Title = string.Empty; Body = string.Empty; Hint = string.Empty;
            Step = -1; StepCount = 0; Progress = 0f; Done = false; Visible = false;
            Accent = new Color(137, 218, 255);
            DoneColor = new Color(83, 220, 112);
        }
    }
}
