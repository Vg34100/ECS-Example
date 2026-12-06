using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// A constant damaging line between this entity and <see cref="PartnerId"/> (centre to centre). It warms up
    /// for <see cref="WarmupTime"/> seconds (harmless, for the telegraph) and then damages targets of
    /// <see cref="TargetFaction"/> touching it. Damage goes through StatsSystem, so invulnerability frames apply.
    /// The beam is removed when either end dies or disappears. Put it on one end only.
    /// </summary>
    public struct LinkedBeamComponent
    {
        public int PartnerId;
        public float HalfWidth;
        public float Damage;
        public float WarmupTime;
        public float Elapsed;
        public Faction TargetFaction;

        public LinkedBeamComponent(int partnerId, float halfWidth, float damage, Faction targetFaction, float warmupTime = 1.6f)
        { PartnerId = partnerId; HalfWidth = halfWidth; Damage = damage; TargetFaction = targetFaction; WarmupTime = warmupTime; Elapsed = 0f; }

        /// <summary>True once the telegraph has finished and the beam deals damage.</summary>
        public bool IsLive => Elapsed >= WarmupTime;

        /// <summary>0 at spawn, 1 when the beam goes live. Presentation reads this for the fade-in.</summary>
        public float WarmupProgress => WarmupTime > 0f ? System.Math.Clamp(Elapsed / WarmupTime, 0f, 1f) : 1f;
    }
}

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// Scales the damage this entity takes from <see cref="LinkedBeamComponent"/> beams (LinkedBeamSystem). For bodies
    /// that cannot steer round a lane, e.g. AI allies that chase straight through an enemy beam and would burn in it.
    /// </summary>
    public struct BeamDamageTakenComponent
    {
        public float Multiplier;
        public BeamDamageTakenComponent(float multiplier) { Multiplier = multiplier; }
    }
}
