using ECS_Base.Mechanics.BossParts.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>vr3-bossfeel: what counts as "a boss" for hit feedback: the body, and anything that belongs to one.</summary>
    public static class ArenaBossParts
    {
        /// <summary>The boss body itself, a pooled part (Divider segments, final boss parts), a shield link (Chorus
        /// fragments) or an attached part.</summary>
        public static bool IsBossPart(World world, Entity target)
        {
            if (target == null) return false;
            if (world.HasComponent<ArenaBossComponent>(target)) return true;
            if (world.TryGetComponent<HealthPoolMemberComponent>(target, out var member) && IsBoss(world, member.OwnerId)) return true;
            if (world.TryGetComponent<ShieldLinkComponent>(target, out var link) && IsBoss(world, link.OwnerId)) return true;
            if (world.TryGetComponent<AttachedPartComponent>(target, out var part) && IsBoss(world, part.OwnerId)) return true;
            return false;
        }

        private static bool IsBoss(World world, int id) => world.TryGetEntity(id, out var owner) && world.HasComponent<ArenaBossComponent>(owner);

        /// <summary>Half the body's smaller side (for placing the impact mark on its edge).</summary>
        public static float Radius(World world, Entity target) =>
            world.TryGetComponent<ColliderComponent>(target, out var collider) ? System.Math.Min(collider.Bounds.Width, collider.Bounds.Height) * .5f : 12f;

        /// <summary>The body's outline color for its impact mark (white when it has no visual).</summary>
        public static Color CueColor(World world, Entity target) =>
            world.TryGetComponent<ArenaVisualComponent>(target, out var visual) ? new Color(Color.Lerp(visual.FillColor, Color.White, .35f), 255) : Color.White;
    }
}
