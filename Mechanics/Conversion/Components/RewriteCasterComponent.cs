using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Conversion.Components
{
    /// <summary>
    /// Enemy-side rewriting (RewriteCasterSystem): this entity channels on a unit converted away from its side
    /// (<see cref="ConvertedComponent"/>, not free, of faction <see cref="TargetFaction"/>) within <see cref="Range"/>, for
    /// <see cref="Seconds"/>; completing hands the unit to the game to switch back. Any hit on the caster (a projectile hit
    /// event naming it, or lost health) breaks the channel, as does the target dying, leaving <see cref="BreakRange"/> or
    /// stopping being converted. After a completion or a break it rests <see cref="Cooldown"/> seconds. It never picks
    /// a player-controlled entity. Data, so a regular enemy and a boss use the same component with their own numbers.
    /// </summary>
    public struct RewriteCasterComponent
    {
        public float Range;
        public float BreakRange;
        public float Seconds;
        public float Cooldown;
        /// <summary>The side whose converted units this caster takes back (the player's).</summary>
        public Faction TargetFaction;

        /// <summary>Locked target, or -1.</summary>
        public int TargetId;
        public float Progress;
        public float CooldownRemaining;
        /// <summary>The caster's health when it locked on (lower later = it was hit).</summary>
        public float HealthAtLock;
        public int Completions;
        public int Breaks;
        /// <summary>Seconds since the last break (presentation; large when none yet).</summary>
        public float SinceBreak;

        public RewriteCasterComponent(float range, float breakRange, float seconds, float cooldown, Faction targetFaction, float firstDelay = 0f)
        {
            Range = range; BreakRange = breakRange; Seconds = seconds; Cooldown = cooldown; TargetFaction = targetFaction;
            TargetId = -1; Progress = 0f; CooldownRemaining = firstDelay; HealthAtLock = 0f; Completions = 0; Breaks = 0; SinceBreak = 99f;
        }

        public readonly bool IsChanneling => TargetId >= 0;
        public readonly float Fraction => Seconds > 0f ? System.Math.Clamp(Progress / Seconds, 0f, 1f) : 0f;
    }
}
