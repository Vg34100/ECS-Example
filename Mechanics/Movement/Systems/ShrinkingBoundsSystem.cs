using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    /// <summary>Advances <see cref="ShrinkingBoundsComponent"/>s (wait, warn, close, repeat until the minimum).</summary>
    public class ShrinkingBoundsSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public ShrinkingBoundsSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            foreach (var entity in world.Query<ShrinkingBoundsComponent>())
            {
                var bounds = world.GetComponent<ShrinkingBoundsComponent>(entity);
                Advance(ref bounds, deltaTime);
                world.AddComponent(entity, bounds);
            }
        }

        /// <summary>The first shrinking area's current rectangle, or null when there is none.</summary>
        public static Rectangle? Current(World world)
        {
            foreach (var entity in world.Query<ShrinkingBoundsComponent>()) return world.GetComponent<ShrinkingBoundsComponent>(entity).Current;
            return null;
        }

        /// <summary>One step of the state machine. Pure, for tests.</summary>
        public static void Advance(ref ShrinkingBoundsComponent bounds, float deltaTime)
        {
            if (bounds.State == ShrinkingBoundsState.Done) return;
            bounds.Timer -= deltaTime;
            switch (bounds.State)
            {
                case ShrinkingBoundsState.Waiting:
                    if (bounds.Timer > 0f) return;
                    bounds.Next = NextStep(bounds.Current, bounds.Minimum, bounds.StepInsetX, bounds.StepInsetY);
                    if (bounds.Next == bounds.Current) { bounds.State = ShrinkingBoundsState.Done; return; }
                    bounds.From = bounds.Current;
                    bounds.State = ShrinkingBoundsState.Warning;
                    bounds.Timer += bounds.WarningDuration;
                    break;
                case ShrinkingBoundsState.Warning:
                    if (bounds.Timer > 0f) return;
                    bounds.State = ShrinkingBoundsState.Closing;
                    bounds.Timer += bounds.CloseDuration;
                    break;
                case ShrinkingBoundsState.Closing:
                    float t = bounds.CloseDuration > 0f ? 1f - MathHelper.Clamp(bounds.Timer / bounds.CloseDuration, 0f, 1f) : 1f;
                    bounds.Current = Lerp(bounds.From, bounds.Next, t);
                    if (bounds.Timer > 0f) return;
                    bounds.Current = bounds.Next;
                    bounds.StepsTaken++;
                    bounds.State = bounds.Current == bounds.Minimum ? ShrinkingBoundsState.Done : ShrinkingBoundsState.Waiting;
                    bounds.Timer += bounds.Interval;
                    break;
            }
        }

        /// <summary>
        /// Shoves the walls back out: every edge of the current area moves up to <paramref name="outX"/> /
        /// <paramref name="outY"/> outward, never past <paramref name="limit"/> (the starting area). A step that was being
        /// telegraphed or closing is called off and the wait starts again (<see cref="ShrinkingBoundsComponent.Interval"/>);
        /// a finished area starts closing again later. Returns true when the area grew.
        /// </summary>
        public static bool PushBack(ref ShrinkingBoundsComponent bounds, int outX, int outY, Rectangle limit)
        {
            Rectangle current = bounds.Current;
            int left = Math.Max(limit.Left, current.Left - outX), top = Math.Max(limit.Top, current.Top - outY);
            int right = Math.Min(limit.Right, current.Right + outX), bottom = Math.Min(limit.Bottom, current.Bottom + outY);
            var grown = new Rectangle(Math.Min(left, current.Left), Math.Min(top, current.Top),
                Math.Max(right, current.Right) - Math.Min(left, current.Left), Math.Max(bottom, current.Bottom) - Math.Min(top, current.Top));
            if (grown == current) return false;
            bounds.Current = grown; bounds.From = grown; bounds.Next = grown;
            if (bounds.State != ShrinkingBoundsState.Waiting) { bounds.State = ShrinkingBoundsState.Waiting; bounds.Timer = bounds.Interval; }
            return true;
        }

        /// <summary>Moves every edge of <paramref name="current"/> up to the step toward <paramref name="minimum"/> (never past it).</summary>
        public static Rectangle NextStep(Rectangle current, Rectangle minimum, int insetX, int insetY)
        {
            int left = Math.Min(current.Left + insetX, minimum.Left);
            int top = Math.Min(current.Top + insetY, minimum.Top);
            int right = Math.Max(current.Right - insetX, minimum.Right);
            int bottom = Math.Max(current.Bottom - insetY, minimum.Bottom);
            // A start smaller than the minimum on some side simply keeps that edge.
            left = Math.Max(left, current.Left); top = Math.Max(top, current.Top);
            right = Math.Min(right, current.Right); bottom = Math.Min(bottom, current.Bottom);
            return new Rectangle(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
        }

        public static Rectangle Lerp(Rectangle a, Rectangle b, float t)
        {
            int left = (int)MathF.Round(MathHelper.Lerp(a.Left, b.Left, t));
            int top = (int)MathF.Round(MathHelper.Lerp(a.Top, b.Top, t));
            int right = (int)MathF.Round(MathHelper.Lerp(a.Right, b.Right, t));
            int bottom = (int)MathF.Round(MathHelper.Lerp(a.Bottom, b.Bottom, t));
            return new Rectangle(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
        }
    }
}
