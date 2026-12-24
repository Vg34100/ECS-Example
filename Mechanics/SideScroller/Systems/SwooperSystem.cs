using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// Runs <see cref="SwooperComponent"/> flyers: trigger, wind-up, swoop (velocity, so the collision step stops it),
    /// recover, straight flight home (position, ignores terrain), rest. Run before the move step. Bodies without an
    /// intent (knocked out) are skipped.
    /// </summary>
    public sealed class SwooperSystem
    {
        private readonly Func<World, Vector2?> _target;
        private readonly Func<World, bool> _isSuspended;

        public SwooperSystem(Func<World, Vector2?> target, Func<World, bool> isSuspended = null)
        {
            _target = target;
            _isSuspended = isSuspended;
        }

        public void Update(World world, float deltaTime)
        {
            var map = SideScrollerWorld.Map(world);
            if (map == null || (_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            Vector2? target = _target?.Invoke(world);
            foreach (var e in world.Query<SwooperComponent, SideScrollerBodyComponent>().ToList())
            {
                if (!world.HasComponent<SideScrollerIntentComponent>(e)) continue;
                var s = world.GetComponent<SwooperComponent>(e);
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                Step(ref s, ref body, target, map, deltaTime);
                world.AddComponent(e, s);
                world.AddComponent(e, body);
            }
        }

        public static void Step(ref SwooperComponent s, ref SideScrollerBodyComponent body, Vector2? target, TileCollisionMap map, float dt)
        {
            body.GravityScale = 0f;
            var pos = new Vector2(body.Pixel.X + body.Remainder.X, body.Pixel.Y + body.Remainder.Y);
            var half = new Vector2(body.Box.Width / 2f, body.Box.Height / 2f);
            s.Timer -= dt;
            switch (s.State)
            {
                case SwoopState.Home:
                    body.Velocity = Vector2.Zero;
                    if (s.Timer > 0f || !target.HasValue) break;
                    {
                        var d = target.Value - (pos + half);
                        if (MathF.Abs(d.X) <= s.TriggerRange && d.Y >= s.TriggerMinBelow && d.Y <= s.TriggerBelow && Sight(map, pos + half, target.Value))
                        {
                            s.State = SwoopState.WindUp;
                            s.Timer = s.WindUp;
                            s.Aim = target.Value - half;
                            if (MathF.Abs(d.X) > 1f) body.Facing = Math.Sign(d.X);
                        }
                    }
                    break;
                case SwoopState.WindUp:
                    body.Velocity = Vector2.Zero;
                    if (s.Timer > 0f) break;
                    s.State = SwoopState.Dive;
                    s.Start = pos;
                    s.Progress = 0f;
                    if (s.Path == SwoopPath.Arc)
                    {
                        // A quadratic curve from home, through the aim point (its lowest point), to the mirror spot.
                        s.End = new Vector2(2f * s.Aim.X - pos.X, pos.Y);
                        s.Length = Math.Max(40f, Vector2.Distance(pos, s.Aim) * 2.2f);
                    }
                    else
                    {
                        var dir = s.Aim - pos;
                        float len = dir.Length();
                        s.Length = len + s.Overshoot;
                        s.End = len > 0.01f ? dir / len : new Vector2(0f, 1f);
                    }
                    break;
                case SwoopState.Dive:
                    if (s.Path == SwoopPath.Arc)
                    {
                        s.Progress = Math.Min(1f, s.Progress + s.DiveSpeed * dt / s.Length);
                        var control = 2f * s.Aim - (s.Start + s.End) / 2f;
                        float t = s.Progress, u = 1f - t;
                        var goal = u * u * s.Start + 2f * u * t * control + t * t * s.End;
                        body.Velocity = (goal - pos) / dt;
                        if (MathF.Abs(body.Velocity.X) > 1f) body.Facing = Math.Sign(body.Velocity.X);
                        bool blocked = s.Progress > 0.1f && (body.Has(SideScrollerEvents.HitWall) || body.Has(SideScrollerEvents.Landed) || body.Has(SideScrollerEvents.HitHead));
                        if (s.Progress >= 1f || blocked) { s.State = SwoopState.Return; body.Velocity = Vector2.Zero; }
                    }
                    else
                    {
                        body.Velocity = s.End * s.DiveSpeed;
                        s.Progress += s.DiveSpeed * dt;
                        bool hit = s.Progress > 4f && (body.Grounded || body.Has(SideScrollerEvents.HitWall) || body.Has(SideScrollerEvents.Landed));
                        if (hit || s.Progress >= s.Length)
                        {
                            s.State = SwoopState.Recover;
                            s.Timer = s.Recover;
                            body.Velocity = Vector2.Zero;
                        }
                    }
                    break;
                case SwoopState.Recover:
                    body.Velocity = Vector2.Zero;
                    if (s.Timer <= 0f) s.State = SwoopState.Return;
                    break;
                case SwoopState.Return:
                {
                    body.Velocity = Vector2.Zero;
                    var to = s.Home - pos;
                    float dist = to.Length();
                    float stepLen = s.ReturnSpeed * dt;
                    if (dist <= stepLen)
                    {
                        SetPosition(ref body, s.Home);
                        s.State = SwoopState.Home;
                        s.Timer = s.Rest;
                    }
                    else
                    {
                        if (MathF.Abs(to.X) > 1f) body.Facing = Math.Sign(to.X);
                        SetPosition(ref body, pos + to / dist * stepLen);
                    }
                    break;
                }
            }
        }

        /// <summary>Back to resting at home at once (respawn).</summary>
        public static void Reset(ref SwooperComponent s, ref SideScrollerBodyComponent body)
        {
            s.State = SwoopState.Home;
            s.Timer = s.Rest;
            body.Velocity = Vector2.Zero;
            SetPosition(ref body, s.Home);
        }

        private static void SetPosition(ref SideScrollerBodyComponent body, Vector2 p)
        {
            int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y);
            body.Pixel = new Point(x, y);
            body.Remainder = new Vector2(p.X - x, p.Y - y);
        }

        /// <summary>No solid wall pixels on the straight line between two points (sampled every 4 px).</summary>
        public static bool Sight(TileCollisionMap map, Vector2 a, Vector2 b)
        {
            var walls = new SideScrollerGrid(map, int.MaxValue, true);
            float len = Vector2.Distance(a, b);
            int n = Math.Max(1, (int)(len / 4f));
            for (int i = 1; i < n; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)n);
                if (walls.IsSolid((int)p.X, (int)p.Y)) return false;
            }
            return true;
        }
    }
}
