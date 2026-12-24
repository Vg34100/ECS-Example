using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>Runs <see cref="CurlRollerComponent"/> (walk, curl, roll, uncurl). Run after <see cref="SideScrollerAiSystem"/>, before the move step.</summary>
    public sealed class CurlRollerSystem
    {
        private readonly Func<World, Vector2?> _target;
        private readonly Func<World, bool> _isSuspended;

        public CurlRollerSystem(Func<World, Vector2?> target, Func<World, bool> isSuspended = null)
        {
            _target = target;
            _isSuspended = isSuspended;
        }

        public void Update(World world, float deltaTime)
        {
            var map = SideScrollerWorld.Map(world);
            if (map == null || (_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            Vector2? target = _target?.Invoke(world);
            foreach (var e in world.Query<CurlRollerComponent, SideScrollerBodyComponent>().ToList())
            {
                if (!world.TryGetComponent<SideScrollerIntentComponent>(e, out var intent) || !world.TryGetComponent<SideScrollerTuningComponent>(e, out var tuning)) continue;
                var c = world.GetComponent<CurlRollerComponent>(e);
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                bool hasWalker = world.TryGetComponent<PatrolWalkerComponent>(e, out var walker);
                Step(ref c, ref body, ref intent, ref tuning.Tuning, ref walker, target, map, deltaTime);
                world.AddComponent(e, c);
                world.AddComponent(e, body);
                world.AddComponent(e, intent);
                world.AddComponent(e, tuning);
                if (hasWalker) world.AddComponent(e, walker);
            }
        }

        public static void Step(ref CurlRollerComponent c, ref SideScrollerBodyComponent body, ref SideScrollerIntentComponent intent, ref SideScrollerTuning tuning,
            ref PatrolWalkerComponent walker, Vector2? target, TileCollisionMap map, float dt)
        {
            c.Timer -= dt;
            switch (c.State)
            {
                case CurlState.Walk:
                    tuning.RunSpeed = c.WalkSpeed;
                    if (c.Timer > 0f || !target.HasValue || !body.Grounded) break;
                    {
                        var d = target.Value - body.Center;
                        if (MathF.Abs(d.X) <= c.SpookRange && MathF.Abs(d.Y) <= c.SpookHeight)
                        {
                            c.State = CurlState.Curl;
                            c.Timer = c.CurlTime;
                            int down = Downhill(body, map);
                            c.RollDirection = down != 0 ? down : (d.X > 0f ? -1 : 1);
                            c.Bounced = false;
                        }
                    }
                    break;
                case CurlState.Curl:
                    intent.MoveX = 0f;
                    body.Velocity.X *= 0.5f;
                    if (c.Timer <= 0f) { c.State = CurlState.Roll; c.Timer = c.RollTime; }
                    break;
                case CurlState.Roll:
                {
                    if (body.Has(SideScrollerEvents.HitWall))
                    {
                        if (c.Bounced) { c.State = CurlState.Uncurl; c.Timer = c.UncurlTime; intent.MoveX = 0f; break; }
                        c.RollDirection = -c.RollDirection;
                        c.Bounced = true;
                    }
                    int down = body.Grounded ? Downhill(body, map) : 0;
                    tuning.RunSpeed = c.RollSpeed * (down == c.RollDirection ? c.DownhillBoost : 1f);
                    intent.MoveX = c.RollDirection;
                    // Keep rolling while it is still going downhill.
                    if (c.Timer <= 0f && down != c.RollDirection) { c.State = CurlState.Uncurl; c.Timer = c.UncurlTime; intent.MoveX = 0f; }
                    if (c.Timer < -3f) { c.State = CurlState.Uncurl; c.Timer = c.UncurlTime; intent.MoveX = 0f; }
                    break;
                }
                case CurlState.Uncurl:
                    intent.MoveX = 0f;
                    tuning.RunSpeed = c.WalkSpeed;
                    if (c.Timer <= 0f) { c.State = CurlState.Walk; c.Timer = c.Calm; walker.Direction = c.RollDirection; walker.TurnCooldown = 0.3f; }
                    break;
            }
            if (c.State != CurlState.Walk)
            {
                // The walker must not turn the ball at ledges or zero its speed while it is curled.
                walker.Direction = c.RollDirection == 0 ? walker.Direction : c.RollDirection;
                walker.TurnCooldown = Math.Max(walker.TurnCooldown, 0.2f);
            }
        }

        /// <summary>-1 / +1 if the floor 10 px to that side is at least 3 px lower than the other side, else 0.</summary>
        public static int Downhill(in SideScrollerBodyComponent body, TileCollisionMap map)
        {
            var grid = map.Grid();
            int feet = body.Pixel.Y + body.Box.Height;
            int cx = body.Pixel.X + body.Box.Width / 2;
            int l = FloorDepth(grid, cx - 10, feet), r = FloorDepth(grid, cx + 10, feet);
            if (r - l >= 3) return 1;
            if (l - r >= 3) return -1;
            return 0;
        }

        private static int FloorDepth(SideScrollerGrid grid, int x, int feet)
        {
            for (int y = feet - 12; y < feet + 24; y++) if (grid.IsSolid(x, y)) return y - feet;
            return 24;
        }
    }
}
