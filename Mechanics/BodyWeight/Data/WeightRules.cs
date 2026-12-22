using System.Collections.Generic;
using ECS_Base.Mechanics.BodyWeight.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.BodyWeight.Data
{
    /// <summary>What a weight state does to a body (numbers are the game's).</summary>
    public readonly struct WeightProfile
    {
        public readonly float SpeedMultiplier;
        public readonly float KnockbackMultiplier;
        /// <summary>How much of a wind zone's force moves the body (0 = unmoved).</summary>
        public readonly float WindMultiplier;
        /// <summary>Presses plates that need weight; breaks floors that crumble under weight; walks on the bottom of water.</summary>
        public readonly bool IsHeavy;

        public WeightProfile(float speed, float knockback, float wind, bool heavy)
        {
            SpeedMultiplier = speed; KnockbackMultiplier = knockback; WindMultiplier = wind; IsHeavy = heavy;
        }
    }

    /// <summary>Light/heavy switching and wind, no game types.</summary>
    public static class WeightRules
    {
        /// <summary>Flips the state if the cooldown allows it. Returns true when it switched.</summary>
        public static bool TryToggle(ref WeightStateComponent state, float cooldown)
        {
            if (state.Cooldown > 0f) return false;
            state.Heavy = !state.Heavy;
            state.Cooldown = cooldown;
            state.SinceSwitch = 0f;
            return true;
        }

        public static void Tick(ref WeightStateComponent state, float deltaTime)
        {
            state.Cooldown = System.Math.Max(0f, state.Cooldown - deltaTime);
            state.SinceSwitch += deltaTime;
        }

        public static WeightProfile Profile(in WeightStateComponent state, in WeightProfile light, in WeightProfile heavy) => state.Heavy ? heavy : light;

        /// <summary>Sum of the wind forces at <paramref name="point"/>.</summary>
        public static Vector2 WindAt(IEnumerable<AirCurrentComponent> zones, Vector2 point)
        {
            var force = Vector2.Zero;
            foreach (var z in zones)
                if (z.Area.Contains(point)) force += z.Force;
            return force;
        }

        /// <summary>The push a body gets this frame (wind x the profile's wind share).</summary>
        public static Vector2 Push(Vector2 wind, in WeightProfile profile) => wind * profile.WindMultiplier;
    }
}
