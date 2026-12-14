using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// D-pad / arrow navigation between arbitrary rectangles: the nearest item in the pressed direction (distance along the
    /// direction plus twice the sideways offset, so a straight neighbour beats a diagonal one). Layouts with free-form
    /// geometry get keyboard and gamepad navigation from the same rectangles their hit-tests use.
    /// </summary>
    public static class UISpatialNavigation
    {
        /// <param name="selected">Current item id.</param>
        /// <param name="ids">Navigable item ids.</param>
        /// <param name="rectOf">Rectangle of an id (<see cref="Rectangle.Empty"/> = not navigable).</param>
        /// <param name="holdsHorizontal">Items that use left/right themselves (steppers): only up/down leave them.</param>
        public static int Move(int selected, IEnumerable<int> ids, Func<int, Rectangle> rectOf, UISelectionCommandComponent command, Func<int, bool> holdsHorizontal = null)
        {
            Vector2 direction = command.Up ? -Vector2.UnitY : command.Down ? Vector2.UnitY : command.Left ? -Vector2.UnitX : command.Right ? Vector2.UnitX : Vector2.Zero;
            if (direction == Vector2.Zero) return selected;
            if (direction.Y == 0f && holdsHorizontal != null && holdsHorizontal(selected)) return selected;
            var from = rectOf(selected);
            if (from == Rectangle.Empty) return FirstVisible(ids, rectOf, selected);
            Vector2 origin = from.Center.ToVector2();
            int best = selected;
            float bestScore = float.MaxValue;
            foreach (int id in ids)
            {
                if (id == selected) continue;
                var rect = rectOf(id);
                if (rect == Rectangle.Empty) continue;
                // Edge-to-edge along the direction (items side by side in a row overlap in the other axis).
                float along = direction.X > 0 ? rect.Left - from.Right : direction.X < 0 ? from.Left - rect.Right : direction.Y > 0 ? rect.Top - from.Bottom : from.Top - rect.Bottom;
                if (along < -4f) continue;
                Vector2 delta = rect.Center.ToVector2() - origin;
                float sideways = direction.X != 0f ? Math.Max(0f, Math.Abs(delta.Y) - (from.Height + rect.Height) / 2f) : Math.Max(0f, Math.Abs(delta.X) - (from.Width + rect.Width) / 2f);
                float centreOffset = direction.X != 0f ? Math.Abs(delta.Y) : Math.Abs(delta.X);
                float score = Math.Max(0f, along) + sideways * 2f + centreOffset * .05f;
                if (score < bestScore) { bestScore = score; best = id; }
            }
            return best;
        }

        /// <summary>The first id with a rectangle (used when the selection is hidden, e.g. a collapsed column).</summary>
        public static int FirstVisible(IEnumerable<int> ids, Func<int, Rectangle> rectOf, int fallback)
        {
            foreach (int id in ids) if (rectOf(id) != Rectangle.Empty) return id;
            return fallback;
        }
    }
}
