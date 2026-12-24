using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>Runs <see cref="DropHazardComponent"/>: hang, shake, fall (whole pixels), shatter, regrow.</summary>
    public sealed class DropHazardSystem
    {
        private readonly Func<World, Vector2?> _target;
        private readonly Func<World, bool> _isSuspended;

        public DropHazardSystem(Func<World, Vector2?> target, Func<World, bool> isSuspended = null)
        {
            _target = target;
            _isSuspended = isSuspended;
        }

        public void Update(World world, float deltaTime)
        {
            var map = SideScrollerWorld.Map(world);
            if (map == null || (_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            var env = SideMovesSystem.Environment(world);
            Vector2? target = _target?.Invoke(world);
            foreach (var e in world.Query<DropHazardComponent, SideScrollerBodyComponent>().ToList())
            {
                var d = world.GetComponent<DropHazardComponent>(e);
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                Step(ref d, ref body, target, map, env, deltaTime);
                world.AddComponent(e, d);
                world.AddComponent(e, body);
            }
        }

        public static void Step(ref DropHazardComponent d, ref SideScrollerBodyComponent body, Vector2? target, TileCollisionMap map,
            ISideScrollerEnvironment env, float dt)
        {
            d.JustShattered = false;
            body.Velocity = Vector2.Zero;
            body.GravityScale = 0f;
            d.Timer -= dt;
            switch (d.State)
            {
                case DropHazardState.Hanging:
                    body.Pixel = d.Home;
                    if (target.HasValue)
                    {
                        var c = body.Center;
                        var t = target.Value;
                        if (MathF.Abs(t.X - c.X) <= d.TriggerHalfWidth && t.Y > c.Y && t.Y - c.Y <= d.TriggerDepth && SwooperSystem.Sight(map, new Vector2(c.X, body.Pixel.Y + body.Box.Height + 1), t))
                        {
                            d.State = DropHazardState.Shaking;
                            d.Timer = d.ShakeTime;
                        }
                    }
                    break;
                case DropHazardState.Shaking:
                    body.Pixel = d.Home;
                    if (d.Timer <= 0f) { d.State = DropHazardState.Falling; d.FallSpeed = 0f; d.FallRemainder = 0f; }
                    break;
                case DropHazardState.Falling:
                {
                    d.FallSpeed = Math.Min(d.MaxFallSpeed, d.FallSpeed + d.Gravity * dt);
                    d.FallRemainder += d.FallSpeed * dt;
                    int steps = (int)d.FallRemainder;
                    d.FallRemainder -= steps;
                    var floors = map.Grid();
                    for (int i = 0; i < steps; i++)
                    {
                        int below = body.Pixel.Y + body.Box.Height;
                        bool hit = false;
                        for (int x = body.Pixel.X + 1; x < body.Pixel.X + body.Box.Width - 1 && !hit; x++)
                            hit = floors.IsSolid(x, below) || (env?.IsWater(x, below) ?? false);
                        if (hit || below > map.PixelHeight + 64)
                        {
                            d.State = DropHazardState.Shattered;
                            d.Timer = d.RegrowDelay;
                            d.JustShattered = true;
                            d.ShatterAt = new Vector2(body.Pixel.X + body.Box.Width / 2f, below - 2);
                            break;
                        }
                        body.Pixel.Y++;
                    }
                    break;
                }
                case DropHazardState.Shattered:
                    if (d.Timer <= 0f) { d.State = DropHazardState.Regrowing; d.Timer = d.RegrowTime; body.Pixel = d.Home; }
                    break;
                case DropHazardState.Regrowing:
                    body.Pixel = d.Home;
                    if (d.Timer <= 0f) d.State = DropHazardState.Hanging;
                    break;
            }
            body.Remainder = Vector2.Zero;
        }
    }
}
