using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// What each enemy role is made of. Every behaviour here is a reusable component run by a
    /// shared system (AI, Combat, Movement, Navigation); the role only picks the parts and numbers.
    /// To make a new enemy, add a case that combines existing parts, or add a new generic part.
    /// </summary>
    public static class ArenaEnemyRecipes
    {
        /// <summary>Adds the behaviour components for <paramref name="role"/>. Visuals and stats are added by the spawner.</summary>
        public static void AddBehaviour(World world, Entity enemy, ArenaEnemyRole role, ArenaEnemyDefinition definition)
        {
            switch (role)
            {
                case ArenaEnemyRole.Chaser:
                case ArenaEnemyRole.Seeker:
                case ArenaEnemyRole.Splitter:
                case ArenaEnemyRole.Tank:
                case ArenaEnemyRole.Shielder:
                case ArenaEnemyRole.Warder:
                    AddChase(world, enemy, definition.Speed);
                    break;

                case ArenaEnemyRole.Shooter:
                    AddNavigation(world, enemy);
                    world.AddComponent(enemy, new MaintainRangeComponent(definition.Speed, definition.PreferredRange, 28f, strafeInRange: true));
                    world.AddComponent(enemy, new TimedTargetedFireComponent(1.28f, 270f, 1f, 135f, Faction.Player));
                    world.AddComponent(enemy, new AttackWindupComponent(.42f));
                    break;

                case ArenaEnemyRole.Hunter:
                    AddNavigation(world, enemy);
                    world.AddComponent(enemy, new MaintainRangeComponent(definition.Speed, definition.PreferredRange, 42f, strafeInRange: true));
                    world.AddComponent(enemy, new TimedTargetedFireComponent(1.85f, 450f, 2f, 210f, Faction.Player));
                    world.AddComponent(enemy, new AttackWindupComponent(.55f));
                    break;

                case ArenaEnemyRole.Sprayer:
                    AddChase(world, enemy, definition.Speed);
                    world.AddComponent(enemy, new TimedTargetedFireComponent(1.35f, 260f, 1f, 110f, Faction.Player, 2, .20f));
                    world.AddComponent(enemy, new AttackWindupComponent(.42f));
                    break;

                case ArenaEnemyRole.Orbiter:
                    AddNavigation(world, enemy);
                    world.AddComponent(enemy, new OrbitTargetComponent(definition.Speed, definition.PreferredRange));
                    break;

                case ArenaEnemyRole.Charger:
                    AddChase(world, enemy, definition.Speed);
                    world.AddComponent(enemy, ChargerLeap());
                    world.AddComponent(enemy, new ArenaDashComponent());
                    world.AddComponent(enemy, new ArenaTrailComponent(20));
                    break;

                case ArenaEnemyRole.Bomber:
                    AddChase(world, enemy, definition.Speed);
                    world.AddComponent(enemy, new ProximityFuseComponent(92f, .78f, 8, 1.2f, 145f, burstLifetime: 3f));
                    break;

                case ArenaEnemyRole.Rayer:
                    AddChase(world, enemy, definition.Speed);
                    world.AddComponent(enemy, new TimedLineAttackComponent(2.3f, 1200f, 13f, 2f, Faction.Player));
                    break;

                case ArenaEnemyRole.Turret:
                    world.AddComponent(enemy, new AnchoredComponent());
                    world.AddComponent(enemy, new TimedTargetedFireComponent(.8f, 280f, 1f, 145f, Faction.Player));
                    world.AddComponent(enemy, new AttackWindupComponent(.35f));
                    break;

                case ArenaEnemyRole.Walls:
                    world.AddComponent(enemy, new AnchoredComponent());
                    world.AddComponent(enemy, new TimedRadialFireComponent(1.15f, 4, 1f, 105f, Faction.Enemy, definition.Size * .5f));
                    break;

                case ArenaEnemyRole.Spikes:
                    // Never moves on its own; player shots bat it around (ArenaProjectileHitPolicy).
                    world.AddComponent(enemy, new AnchoredComponent());
                    break;
            }

            if (role == ArenaEnemyRole.Shielder)
                world.AddComponent(enemy, new NearbyAllyProtectionComponent(definition.PreferredRange, .28f, 0f, Faction.Enemy));
            if (role == ArenaEnemyRole.Warder)
                world.AddComponent(enemy, new AreaAllyProtectionComponent(definition.PreferredRange, .28f, .68f, Faction.Enemy));
            if (role == ArenaEnemyRole.Splitter)
                world.AddComponent(enemy, new SplitOnDeathComponent(3, new Vector2(12, 12), 2f, 92f));
        }

        /// <summary>Hunts the nearest player-side target, routing around walls.</summary>
        public static void AddChase(World world, Entity enemy, float speed)
        {
            if (!world.HasComponent<SeekTargetComponent>(enemy))
                world.AddComponent(enemy, new SeekTargetComponent(Faction.Player));
            AddNavigation(world, enemy);
            world.AddComponent(enemy, new ChaseTargetComponent(speed));
        }

        /// <summary>Worm heads: chase, and lunge when close.</summary>
        public static void AddWormHead(World world, Entity segment, float speed, float initialLeapCooldown)
        {
            AddChase(world, segment, speed);
            world.AddComponent(segment, new LeapAttackComponent(240f, .24f, .32f, 300f, 2.7f, initialLeapCooldown));
        }

        private static LeapAttackComponent ChargerLeap() =>
            new LeapAttackComponent(285f, .38f, .42f, 355f, 2.0f, initialCooldown: 1.8f, closeBoostRange: 210f, closeBoostMultiplier: 2.2f);

        private static void AddNavigation(World world, Entity enemy)
        {
            if (!world.HasComponent<SeekTargetComponent>(enemy))
                world.AddComponent(enemy, new SeekTargetComponent(Faction.Player));
            world.AddComponent(enemy, new NavigationAgentComponent());
        }
    }
}
