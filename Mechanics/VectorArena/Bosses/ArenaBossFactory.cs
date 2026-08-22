using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Bosses
{
    /// <summary>VECTOR-only construction recipes for boss-owned actors and telegraphs.</summary>
    public static class ArenaBossFactory
    {
        public static void SpawnEyeMinions(World world, Vector2 center)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                var minion = world.CreateEntity();
                Vector2 spawn = center + new Vector2(i * 22f, 16f);
                world.AddComponent(minion, new PositionComponent(spawn.X - 6f, spawn.Y - 6f));
                world.AddComponent(minion, new VelocityComponent());
                world.AddComponent(minion, new ColliderComponent(new Rectangle(0, 0, 12, 12), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(minion, new StatsComponent(2f, 1f, 0f, 1f));
                world.AddComponent(minion, new EnemyComponent());
                world.AddComponent(minion, new FactionComponent(Faction.Enemy));
                world.AddComponent(minion, new DeathDespawnComponent(1f));
                world.AddComponent(minion, new ArenaEnemyComponent(ArenaEnemyRole.Hunter, 118f));
                world.AddComponent(minion, new ArenaVisualComponent(new Vector2(12, 12), new Color(238, 103, 119), Color.Black, 2f, ArenaGlyphType.Triangle));
                world.AddComponent(minion, new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin, 2.1f));
                SpawnTelegraph(world, spawn, 16f);
            }
        }

        public static void SpawnTelegraph(World world, Vector2 center, float radius, float lifetime = .28f)
        {
            var telegraph = world.CreateEntity();
            world.AddComponent(telegraph, new PositionComponent(center.X, center.Y));
            world.AddComponent(telegraph, new ArenaSpawnTelegraphComponent(lifetime, radius));
        }
    }
}
