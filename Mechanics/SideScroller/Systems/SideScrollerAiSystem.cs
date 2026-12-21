using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// Small side-view enemy behaviours that only write intent (or flyer velocity): patrol walker with ledge turns,
    /// hopper, sine flyer, charger. The game supplies the target (usually the player's center) and a suspend gate.
    /// Run before <see cref="SideScrollerMotionSystem"/>; it reads last frame's motion events (walls).
    /// </summary>
    public sealed class SideScrollerAiSystem
    {
        private readonly Func<World, Vector2?> _target;
        private readonly Func<World, bool> _isSuspended;

        public SideScrollerAiSystem(Func<World, Vector2?> target, Func<World, bool> isSuspended = null)
        {
            _target = target;
            _isSuspended = isSuspended;
        }

        public void Update(World world, float deltaTime)
        {
            var map = SideScrollerWorld.Map(world);
            if (map == null || (_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            Vector2? target = _target?.Invoke(world);

            foreach (var entity in world.Query<SideScrollerBodyComponent, SideScrollerIntentComponent>().ToList())
            {
                var body = world.GetComponent<SideScrollerBodyComponent>(entity);
                var intent = world.GetComponent<SideScrollerIntentComponent>(entity);
                bool hasAi = false;

                if (world.TryGetComponent<AiStunComponent>(entity, out var stun))
                {
                    stun.Remaining -= deltaTime;
                    if (stun.Remaining > 0f)
                    {
                        world.AddComponent(entity, stun);
                        intent.MoveX = 0f;
                        intent.JumpPressed = false;
                        world.AddComponent(entity, intent);
                        continue;
                    }
                    world.RemoveComponent<AiStunComponent>(entity);
                }

                if (world.TryGetComponent<PatrolWalkerComponent>(entity, out var walker))
                {
                    hasAi = true;
                    StepWalker(ref walker, ref body, map, deltaTime);
                    intent.MoveX = walker.Direction;
                    world.AddComponent(entity, walker);
                }

                if (world.TryGetComponent<ChargerComponent>(entity, out var charger) && world.TryGetComponent<SideScrollerTuningComponent>(entity, out var tuning))
                {
                    hasAi = true;
                    StepCharger(ref charger, ref tuning, ref intent, ref body, target, deltaTime, world, entity);
                    world.AddComponent(entity, charger);
                    world.AddComponent(entity, tuning);
                }

                if (world.TryGetComponent<HopperComponent>(entity, out var hopper))
                {
                    hasAi = true;
                    StepHopper(ref hopper, ref intent, body, target, deltaTime);
                    world.AddComponent(entity, hopper);
                }

                if (world.TryGetComponent<SineFlyerComponent>(entity, out var flyer))
                {
                    hasAi = true;
                    flyer.Time += flyer.Speed * deltaTime;
                    var goal = flyer.Origin + new Vector2(MathF.Sin(flyer.Time) * flyer.Amplitude.X, MathF.Sin(flyer.Time * 2f) * flyer.Amplitude.Y);
                    var now = new Vector2(body.Pixel.X + body.Remainder.X, body.Pixel.Y + body.Remainder.Y);
                    body.Velocity = (goal - now) / deltaTime;
                    body.GravityScale = 0f;
                    float dx = MathF.Cos(flyer.Time);
                    if (MathF.Abs(dx) > 0.05f) body.Facing = Math.Sign(dx);
                    intent.MoveX = 0f;
                    world.AddComponent(entity, flyer);
                }

                if (!hasAi) continue;
                world.AddComponent(entity, intent);
                world.AddComponent(entity, body);
            }
        }

        internal static void StepWalker(ref PatrolWalkerComponent walker, ref SideScrollerBodyComponent body, TileCollisionMap map, float dt)
        {
            walker.TurnCooldown = Math.Max(0f, walker.TurnCooldown - dt);
            if (walker.TurnCooldown > 0f || !body.Grounded) return;
            bool wall = body.Has(SideScrollerEvents.HitWall) || WallAhead(body, map, walker.Direction);
            bool ledge = walker.TurnAtLedges && !FloorAhead(body, map, walker.Direction);
            if (wall || ledge)
            {
                walker.Direction = -walker.Direction;
                walker.TurnCooldown = 0.25f;
                body.Velocity.X = 0f;
            }
        }

        /// <summary>Is there floor one pixel below the body, just past its leading edge?</summary>
        public static bool FloorAhead(in SideScrollerBodyComponent body, TileCollisionMap map, int direction)
        {
            int x = direction > 0 ? body.Pixel.X + body.Box.Width + 1 : body.Pixel.X - 2;
            int y = body.Pixel.Y + body.Box.Height;
            var grid = map.Grid();
            // A step down of up to 4 px still counts as floor.
            for (int k = 0; k <= 4; k++) if (grid.IsSolid(x, y + k)) return true;
            return false;
        }

        public static bool WallAhead(in SideScrollerBodyComponent body, TileCollisionMap map, int direction)
        {
            int x = direction > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X - 1;
            var grid = new SideScrollerGrid(map, int.MaxValue, true);
            int blocked = 0;
            for (int y = body.Pixel.Y; y < body.Pixel.Y + body.Box.Height - 3; y++) if (grid.IsSolid(x, y)) blocked++;
            return blocked >= 3;
        }

        private static void StepCharger(ref ChargerComponent c, ref SideScrollerTuningComponent tuning, ref SideScrollerIntentComponent intent,
            ref SideScrollerBodyComponent body, Vector2? target, float dt, World world, Entity entity)
        {
            c.Timer -= dt;
            switch (c.State)
            {
                case ChargerState.Patrol:
                    tuning.Tuning.RunSpeed = c.PatrolSpeed;
                    if (target.HasValue && body.Grounded)
                    {
                        var d = target.Value - body.Center;
                        if (MathF.Abs(d.Y) <= c.SightHeight && MathF.Abs(d.X) <= c.SightRange && Math.Sign(d.X) == body.Facing)
                        {
                            c.State = ChargerState.WindUp;
                            c.Timer = c.WindUp;
                        }
                    }
                    break;
                case ChargerState.WindUp:
                    intent.MoveX = 0f;
                    if (c.Timer <= 0f) { c.State = ChargerState.Charge; c.Timer = c.ChargeTime; }
                    break;
                case ChargerState.Charge:
                    tuning.Tuning.RunSpeed = c.ChargeSpeed;
                    intent.MoveX = body.Facing;
                    if (c.Timer <= 0f || body.Has(SideScrollerEvents.HitWall))
                    {
                        c.State = ChargerState.Recover;
                        c.Timer = c.Recover;
                    }
                    break;
                case ChargerState.Recover:
                    intent.MoveX = 0f;
                    tuning.Tuning.RunSpeed = c.PatrolSpeed;
                    if (c.Timer <= 0f) c.State = ChargerState.Patrol;
                    break;
            }
            // During a charge the walker must not flip it at a ledge-less wall check: keep its direction in sync.
            if (world.TryGetComponent<PatrolWalkerComponent>(entity, out var walker))
            {
                if (c.State != ChargerState.Patrol) walker.Direction = body.Facing;
                world.AddComponent(entity, walker);
            }
        }

        private static void StepHopper(ref HopperComponent h, ref SideScrollerIntentComponent intent, in SideScrollerBodyComponent body, Vector2? target, float dt)
        {
            intent.JumpPressed = false;
            intent.JumpHeld = !body.Grounded;
            if (!body.Grounded) { intent.MoveX = h.Direction; return; }
            intent.MoveX = 0f;
            h.Timer -= dt;
            if (!h.Crouching && h.Timer <= h.Crouch)
            {
                h.Crouching = true;
                if (target.HasValue && Vector2.Distance(target.Value, body.Center) <= h.Range)
                    h.Direction = target.Value.X < body.Center.X ? -1 : 1;
            }
            if (h.Timer <= 0f)
            {
                h.Crouching = false;
                h.Timer = h.Interval;
                intent.JumpPressed = true;
                intent.JumpHeld = true;
                intent.MoveX = h.Direction;
            }
        }
    }
}
