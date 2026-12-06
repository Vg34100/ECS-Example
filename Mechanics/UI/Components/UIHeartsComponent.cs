using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Components
{
    /// <summary>
    /// Draws a row of hearts for health (Zelda-style). With <see cref="MaxRowWidth"/> set the readout never gets wider
    /// than that: it shrinks the pips, wraps them into rows, and finally turns into a bar plus a number
    /// (<see cref="Systems.UIHealthPipLayout"/>).
    /// </summary>
    public struct UIHeartsComponent
    {
        /// <summary>Top-left position in screen space</summary>
        public Vector2 Position;

        /// <summary>Target entity ID that owns StatsComponent</summary>
        public int TargetEntityId;

        /// <summary>Health units per heart (2 = half-hearts)</summary>
        public int UnitsPerHeart;

        /// <summary>Pixel size of a heart (width and height)</summary>
        public int HeartSize;

        /// <summary>Pixels between hearts</summary>
        public int HeartSpacing;

        /// <summary>Color for filled heart</summary>
        public Color FillColor;

        /// <summary>Color for empty heart</summary>
        public Color EmptyColor;

        /// <summary>Color for heart outline</summary>
        public Color OutlineColor;
        public bool Visible;

        /// <summary>Widest the readout may get (0 = one row of full-size pips however many there are).</summary>
        public float MaxRowWidth;
        /// <summary>Smallest pip a single row shrinks to before it wraps (0 = no shrinking).</summary>
        public int MinPipSize;
        /// <summary>Wrapped rows: the largest and smallest pip size tried (0 = <see cref="MinPipSize"/>).</summary>
        public int CompactPipSize, CompactMinPipSize;
        /// <summary>Most rows of pips before the readout becomes a bar (1 = never wrap).</summary>
        public int MaxRows;
        /// <summary>Bar form: the number's colour.</summary>
        public Color TextColor;

        public UIHeartsComponent(Vector2 position, int targetEntityId, int unitsPerHeart = 2, int heartSize = 16, int heartSpacing = 4)
        {
            Position = position;
            TargetEntityId = targetEntityId;
            UnitsPerHeart = unitsPerHeart;
            HeartSize = heartSize;
            HeartSpacing = heartSpacing;
            FillColor = new Color(220, 40, 40);
            EmptyColor = new Color(40, 40, 40);
            OutlineColor = new Color(10, 10, 10);
            Visible = true;
            MaxRowWidth = 0f;
            MinPipSize = 0;
            CompactPipSize = 0;
            CompactMinPipSize = 0;
            MaxRows = 1;
            TextColor = new Color(255, 214, 214);
        }
    }
}
