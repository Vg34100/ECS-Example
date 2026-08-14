using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>A finite line that visibly charges before applying one hit during its active window.</summary>
    public struct TelegraphedLineHazardComponent
    {
        public Vector2 Direction;
        public float ChargeTime, ActiveTime, Range, HalfWidth, Damage;
        public Faction TargetFaction;
        public bool HasDamaged;
        public TelegraphedLineHazardComponent(Vector2 direction, float range, float halfWidth, float damage, Faction targetFaction, float chargeTime = .7f, float activeTime = .22f)
        { Direction = direction; Range = range; HalfWidth = halfWidth; Damage = damage; TargetFaction = targetFaction; ChargeTime = chargeTime; ActiveTime = activeTime; HasDamaged = false; }
        public bool IsActive => ChargeTime <= 0f;
    }
}
