using System;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Presentation
{
    /// <summary>
    /// Motion squash/stretch for the player's hull. VECTOR (the rounded square, never rotated) keeps its original look:
    /// width/height scaled along the dominant screen axis. Every other ship is a rotated silhouette (nose to the aim),
    /// where scaling its own width/height warped it along the ship's axes instead of the motion's (the ANCHOR's hexagon
    /// looked sheared). Those hulls stretch with <see cref="SquashStretch"/>: along the direction of travel in world space,
    /// area kept, by the hull's <see cref="ArenaShipDefinition.StretchAmount"/>, on a short springy recovery
    /// (<see cref="ArenaShipTuning.HullStretchStiffness"/>). ArenaVisualSystem steps it and draws with it.
    /// </summary>
    public static class ArenaHullStretch
    {
        /// <summary>VECTOR's motion stretch at full speed (the speed term saturates at 180 px/s).</summary>
        public const float MaxMotionStretch = .32f;

        /// <summary>The shared motion stretch from speed and the acceleration pulse (VECTOR's formula, 0..0.32).</summary>
        public static float MotionStretch(float speed, float accelerationPulse) =>
            MathHelper.Clamp(speed / 180f + accelerationPulse, 0f, MaxMotionStretch);

        /// <summary>True when this ship uses the along-motion hull stretch (every ship but VECTOR).</summary>
        public static bool UsesHullStretch(ArenaShip ship) => ship != ArenaShip.Vector;

        /// <summary>
        /// One frame: the axis turns toward the velocity (kept while nearly still), the stretch springs toward
        /// <paramref name="motionStretch"/> x the hull's amount.
        /// </summary>
        public static void Step(ref ArenaVisualComponent visual, ArenaShip ship, Vector2 velocity, float motionStretch, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            float speed = velocity.Length();
            if (speed > 4f)
            {
                float target = MathF.Atan2(velocity.Y, velocity.X);
                // Starting from rest: snap to the motion, so the first stretch never grows along a stale axis.
                visual.HullStretchAngle = MathF.Abs(visual.HullStretch) < .01f
                    ? target
                    : SquashStretch.TurnAxis(visual.HullStretchAngle, target, ArenaShipTuning.HullStretchTurnRate, deltaTime);
            }
            float goal = motionStretch * ArenaShips.Get(ship).StretchAmount;
            SquashStretch.Spring(ref visual.HullStretch, ref visual.HullStretchVelocity, goal,
                ArenaShipTuning.HullStretchStiffness, ArenaShipTuning.HullStretchDamping, deltaTime);
        }

        /// <summary>Is there enough stretch to bother with the extra draw batch.</summary>
        public static bool IsVisible(in ArenaVisualComponent visual) => MathF.Abs(visual.HullStretch) > .002f;
    }
}
