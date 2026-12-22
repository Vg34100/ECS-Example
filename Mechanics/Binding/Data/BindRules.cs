using ECS_Base.Mechanics.Binding.Components;
using ECS_Base.Mechanics.Collision;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Binding.Data
{
    /// <summary>What a vine between two things does.</summary>
    public enum BindOutcome : byte
    {
        /// <summary>A moves to B.</summary>
        PullA,
        /// <summary>B moves to A.</summary>
        PullB,
        /// <summary>Equal weights: both move and meet in the middle.</summary>
        Meet,
        /// <summary>Two anchors: the vine stays taut, a bridge.</summary>
        Bridge,
    }

    /// <summary>Vine rules: the lighter end is pulled to the heavier one; equals meet halfway; two anchors make a bridge.</summary>
    public static class BindRules
    {
        public static BindOutcome Resolve(BindMass a, BindMass b)
        {
            if (a == BindMass.Anchored && b == BindMass.Anchored) return BindOutcome.Bridge;
            if (a == b) return BindOutcome.Meet;
            return a < b ? BindOutcome.PullA : BindOutcome.PullB;
        }

        /// <summary>Where each end ends up: the mover stops <paramref name="gap"/> short of the other (meeting: the middle).</summary>
        public static (Vector2 a, Vector2 b) Destinations(Vector2 a, Vector2 b, BindOutcome outcome, float gap)
        {
            var d = b - a;
            float len = d.Length();
            if (len < 0.001f) return (a, b);
            var dir = d / len;
            switch (outcome)
            {
                case BindOutcome.PullA: return (b - dir * gap, b);
                case BindOutcome.PullB: return (a, a + dir * gap);
                case BindOutcome.Meet:
                    var mid = (a + b) / 2f;
                    return (mid - dir * gap / 2f, mid + dir * gap / 2f);
                default: return (a, b);
            }
        }

        /// <summary>A point is on a taut vine bridge when it is within <paramref name="halfWidth"/> of the segment.</summary>
        public static bool OnBridge(Vector2 a, Vector2 b, Vector2 point, float halfWidth) => SegmentMath.PointDistance(a, b, point) <= halfWidth;
    }
}
