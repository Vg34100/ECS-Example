using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>Deals one delayed pulse of damage to entities in a radius. Rendering is intentionally separate.</summary>
    public struct AreaDamageComponent
    {
        public float Radius;
        public float Damage;
        public float Delay;
        /// <summary>How long to retain this entity after its damage pulse, for reusable telegraph/effect rendering.</summary>
        public float VisualLifetime;
        public float VisualRemaining;
        public Faction TargetFaction;
        public bool HasApplied;
        /// <summary>Chain reaction: each target this pulse kills sets off a copy of it there with one link fewer (0 = no chain).</summary>
        public int ChainLinks;

        public AreaDamageComponent(float radius, float damage, Faction targetFaction, float delay = 0f, float visualLifetime = 0f)
        {
            Radius = radius; Damage = damage; Delay = delay; TargetFaction = targetFaction;
            VisualLifetime = visualLifetime; VisualRemaining = visualLifetime; HasApplied = false;
        }
    }

    /// <summary>Deals one damage pulse along a finite directed line. Useful for lasers, melee slashes, and traps.</summary>
    public struct LineDamageComponent
    {
        public Vector2 Direction;
        public float Range;
        public float HalfWidth;
        public float Damage;
        public Faction TargetFaction;
        public bool HasApplied;

        public LineDamageComponent(Vector2 direction, float range, float halfWidth, float damage, Faction targetFaction)
        { Direction = direction; Range = range; HalfWidth = halfWidth; Damage = damage; TargetFaction = targetFaction; HasApplied = false; }
    }
}
