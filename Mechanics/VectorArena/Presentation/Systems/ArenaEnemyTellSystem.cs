using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Colour tells for generic attack states: a leap wind-up flashes pale, a lit proximity fuse
    /// heats from blue to red. Shared systems own the state; this only paints it.
    /// </summary>
    public class ArenaEnemyTellSystem
    {
        private static readonly Color LeapWindup = new Color(255, 224, 178);
        private static readonly Color ChargerIdle = new Color(255, 104, 65);
        private static readonly Color WormIdle = new Color(113, 205, 123);
        private static readonly Color FuseCold = new Color(62, 105, 202);
        private static readonly Color FuseHot = new Color(255, 100, 86);

        public void Update(World world)
        {
            if (GameplayPause.IsActive(world) || ArenaEnemyAi.IsSuspended(world)) return;

            foreach (var entity in world.Query<LeapAttackComponent, ArenaVisualComponent>())
            {
                var leap = world.GetComponent<LeapAttackComponent>(entity);
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                bool isCharger = world.TryGetComponent<ArenaEnemyComponent>(entity, out var enemy) && enemy.Role == ArenaEnemyRole.Charger;
                visual.FillColor = leap.IsWindingUp ? LeapWindup : isCharger ? ChargerIdle : WormIdle;
                world.AddComponent(entity, visual);
            }

            foreach (var entity in world.Query<ProximityFuseComponent, ArenaVisualComponent>())
            {
                var fuse = world.GetComponent<ProximityFuseComponent>(entity);
                if (!fuse.Armed) continue;
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                visual.FillColor = Color.Lerp(FuseCold, FuseHot, fuse.Progress);
                world.AddComponent(entity, visual);
            }
        }
    }
}
