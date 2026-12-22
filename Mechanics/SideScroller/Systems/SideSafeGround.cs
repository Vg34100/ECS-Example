using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>Keeps <see cref="SideSafeGroundComponent"/> on the last spot the body stood still and safe for a moment.</summary>
    public static class SideSafeGround
    {
        public const float StableSeconds = .15f;

        public static void Track(ref SideSafeGroundComponent safe, in SideScrollerBodyComponent body, in SideMoveStateComponent state,
            TileCollisionMap map, ISideScrollerEnvironment env, float dt)
        {
            if (!IsSafeSpot(body, state, map, env)) { safe.StableTime = 0f; return; }
            safe.StableTime += dt;
            if (safe.StableTime >= StableSeconds) { safe.Pixel = body.Pixel; safe.Valid = true; }
        }

        /// <summary>Standing on solid ground with both feet, nothing unsafe under or near, not in water or a hazard.</summary>
        public static bool IsSafeSpot(in SideScrollerBodyComponent body, in SideMoveStateComponent state, TileCollisionMap map, ISideScrollerEnvironment env)
        {
            if (!body.Grounded || (state.Move != SideMove.None && state.Move != SideMove.Glide)) return false;
            if (state.Happened(SideMoveEvents.Hazard) || state.Happened(SideMoveEvents.ColdWater)) return false;
            var grid = map.Grid();
            int feet = body.Pixel.Y + body.Box.Height;
            int left = body.Pixel.X + 1, right = body.Pixel.X + body.Box.Width - 2;
            if (!SolidBelow(grid, left, feet) || !SolidBelow(grid, right, feet)) return false;
            if (env == null) return true;
            const int margin = 10;
            for (int x = body.Pixel.X - margin; x < body.Pixel.X + body.Box.Width + margin; x += 2)
            {
                if (env.IsUnsafeGround(x, feet) || env.IsUnsafeGround(x, feet + 1)) return false;
                for (int y = body.Pixel.Y - 4; y <= feet + 2; y += 3)
                    if (env.IsHazard(x, y) || env.IsWater(x, y)) return false;
            }
            return true;
        }

        private static bool SolidBelow(in SideScrollerGrid grid, int x, int feet)
        {
            for (int k = 0; k < 3; k++) if (grid.IsSolid(x, feet + k)) return true;
            return false;
        }
    }
}
