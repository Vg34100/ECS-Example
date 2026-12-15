using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Colour tells for generic attack states: a leap wind-up flashes pale, a lit proximity fuse
    /// heats from blue to red. Shared systems own the state; this only paints it.
    /// Rewritten allies keep the ally look (dark core): their lunge tell is a cyan glow, and the conversion flash is left
    /// to ArenaRewriteSystem. (A rewritten Charger used to turn the Divider worm's green: it had lost its enemy role, so
    /// the idle fill fell through to the worm colour every frame.)
    /// </summary>
    public class ArenaEnemyTellSystem
    {
        private static readonly Color LeapWindup = new Color(255, 224, 178);
        private static readonly Color ChargerIdle = new Color(255, 104, 65);
        private static readonly Color WormIdle = new Color(113, 205, 123);
        private static readonly Color FuseCold = new Color(62, 105, 202);
        private static readonly Color FuseHot = new Color(255, 100, 86);

        /// <summary>A rewritten ally's body fill: the dark ally core, glowing toward the ally cyan while a lunge winds up.</summary>
        internal static Color AllyFill(bool windingUp) =>
            windingUp ? Color.Lerp(ArenaRewriteTuning.AllyCore, ArenaRewriteTuning.AllyColor, .6f) : ArenaRewriteTuning.AllyCore;

        public void Update(World world)
        {
            if (GameplayPause.IsActive(world) || ArenaEnemyAi.IsSuspended(world)) return;

            foreach (var entity in world.Query<LeapAttackComponent, ArenaVisualComponent>())
            {
                var leap = world.GetComponent<LeapAttackComponent>(entity);
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                if (world.TryGetComponent<ArenaRewrittenComponent>(entity, out var ally))
                {
                    if (ally.Age <= ArenaRewriteTuning.FlashSettleSeconds) continue; // the conversion flash owns the fill
                    visual.FillColor = AllyFill(leap.IsWindingUp);
                    world.AddComponent(entity, visual);
                    continue;
                }
                bool isCharger = world.TryGetComponent<ArenaEnemyComponent>(entity, out var enemy) && enemy.Role == ArenaEnemyRole.Charger;
                visual.FillColor = leap.IsWindingUp ? LeapWindup : isCharger ? ChargerIdle : WormIdle;
                world.AddComponent(entity, visual);
            }

            foreach (var entity in world.Query<ProximityFuseComponent, ArenaVisualComponent>())
            {
                var fuse = world.GetComponent<ProximityFuseComponent>(entity);
                if (!fuse.Armed || world.HasComponent<ArenaRewrittenComponent>(entity)) continue;
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                visual.FillColor = Color.Lerp(FuseCold, FuseHot, fuse.Progress);
                world.AddComponent(entity, visual);
            }
        }
    }
}
