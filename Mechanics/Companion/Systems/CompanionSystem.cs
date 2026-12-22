using System;
using System.Linq;
using ECS_Base.Mechanics.Companion.Components;
using ECS_Base.Mechanics.Core;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Companion.Systems
{
    /// <summary>
    /// Runs every <see cref="CompanionComponent"/>: follow with a soft lag and a bob, aim while the throw is held, fly
    /// out on release in one of 8 directions, come back after <see cref="CompanionComponent.Range"/> or when
    /// <c>isSolid</c> says it hit terrain. Games call <see cref="Recall"/> when the thrown companion hits something.
    /// </summary>
    public sealed class CompanionSystem
    {
        private readonly Func<Vector2, bool> _isSolid;
        private readonly Func<World, bool> _isSuspended;

        public CompanionSystem(Func<Vector2, bool> isSolid = null, Func<World, bool> isSuspended = null)
        {
            _isSolid = isSolid;
            _isSuspended = isSuspended;
        }

        public void Update(World world, float deltaTime)
        {
            if ((_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            foreach (var entity in world.Query<CompanionComponent>().ToList())
            {
                var c = world.GetComponent<CompanionComponent>(entity);
                var intent = world.TryGetComponent<CompanionIntentComponent>(entity, out var i) ? i : default;
                Step(ref c, intent, deltaTime, _isSolid);
                world.AddComponent(entity, c);
            }
        }

        public static void Step(ref CompanionComponent c, in CompanionIntentComponent intent, float dt, Func<Vector2, bool> isSolid)
        {
            c.Time += dt;
            c.Cooldown = Math.Max(0f, c.Cooldown - dt);
            switch (c.State)
            {
                case CompanionState.Following:
                    Follow(ref c, dt, rest: c.OwnerAnchor + new Vector2(c.FollowOffset.X * c.OwnerFacing, c.FollowOffset.Y + MathF.Sin(c.Time * 3f) * 2f));
                    if (intent.ThrowHeld && c.Cooldown <= 0f) { c.State = CompanionState.Aiming; c.AimTime = 0f; }
                    break;
                case CompanionState.Aiming:
                    c.AimTime += dt;
                    // Letting go of the stick and the button on the same frame keeps the last aim (no surprise forward throw).
                    if (intent.ThrowHeld || intent.Aim.LengthSquared() >= 0.09f) c.AimDirection = AimOf(intent.Aim, c.OwnerFacing);
                    Follow(ref c, dt, rest: c.OwnerAnchor + c.AimDirection * 10f);
                    if (!intent.ThrowHeld)
                    {
                        c.State = CompanionState.Outbound;
                        c.Travelled = 0f;
                        c.Position = c.OwnerAnchor;
                        c.Velocity = c.AimDirection * c.ThrowSpeed;
                    }
                    break;
                case CompanionState.Outbound:
                    {
                        var step = c.Velocity * dt;
                        var next = c.Position + step;
                        if (isSolid != null && isSolid(next)) { Recall(ref c); break; }
                        c.Position = next;
                        c.Travelled += step.Length();
                        if (c.Travelled >= c.Range) Recall(ref c);
                        break;
                    }
                case CompanionState.Returning:
                    {
                        var to = c.OwnerAnchor - c.Position;
                        float dist = to.Length();
                        float move = c.ReturnSpeed * dt;
                        if (dist <= Math.Max(8f, move))
                        {
                            c.Position = c.OwnerAnchor;
                            c.State = CompanionState.Following;
                            c.Velocity = Vector2.Zero;
                            c.Cooldown = 0.12f;
                        }
                        else
                        {
                            c.Velocity = to / dist * c.ReturnSpeed;
                            c.Position += c.Velocity * dt;
                        }
                        break;
                    }
            }
        }

        /// <summary>Sends a thrown companion back to its owner (it hit something).</summary>
        public static void Recall(ref CompanionComponent c)
        {
            if (c.State == CompanionState.Outbound) c.State = CompanionState.Returning;
        }

        /// <summary>Snaps a stick / key aim to one of 8 directions; zero aim = the owner's facing.</summary>
        public static Vector2 AimOf(Vector2 aim, int facing)
        {
            if (aim.LengthSquared() < 0.09f) return new Vector2(facing >= 0 ? 1 : -1, 0);
            float angle = MathF.Atan2(aim.Y, aim.X);
            float snapped = MathF.Round(angle / (MathF.PI / 4f)) * (MathF.PI / 4f);
            return new Vector2(MathF.Cos(snapped), MathF.Sin(snapped));
        }

        private static void Follow(ref CompanionComponent c, float dt, Vector2 rest)
        {
            float k = 1f - MathF.Exp(-c.FollowSharpness * dt);
            var before = c.Position;
            c.Position = Vector2.Lerp(c.Position, rest, k);
            c.Velocity = dt > 0f ? (c.Position - before) / dt : Vector2.Zero;
        }
    }
}
