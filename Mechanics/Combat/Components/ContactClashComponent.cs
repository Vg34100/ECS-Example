using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// A body that fights by touching: when it overlaps a living entity of <see cref="TargetFaction"/> it deals
    /// <see cref="Damage"/> to it, and takes that entity's body damage back (the game says how much), at most once per
    /// <see cref="Interval"/>. Run by ContactClashSystem. E.g. a converted melee unit ramming its old side.
    /// </summary>
    public struct ContactClashComponent
    {
        public float Damage;
        public Faction TargetFaction;
        public float Interval;
        public float Cooldown;
        /// <summary>Clashes so far (tests, footage notes).</summary>
        public int Clashes;

        public ContactClashComponent(float damage, Faction targetFaction, float interval)
        { Damage = damage; TargetFaction = targetFaction; Interval = interval; Cooldown = 0f; Clashes = 0; }
    }
}
