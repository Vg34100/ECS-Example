using System;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Spawns the reasons-to-dig enemies and pockets (entities only, so tests build them). Every enemy is a
    /// DigEnemyComponent (health, contact damage, death cause; tools, bombs and falling rubble already hurt it) plus
    /// its behaviour component, run by <see cref="DigCritterSystem"/>. Health scales with the level toughness.
    /// </summary>
    public static class DigCritterFactory
    {
        public static Entity Spawn(World world, DigEnemyKind kind, Vector2 at, float toughness)
        {
            float t = Math.Max(0.5f, toughness);
            float speed = MathF.Sqrt(t);
            switch (kind)
            {
                case DigEnemyKind.Grub:
                {
                    var e = Body(world, new Vector2(at.X - 3, at.Y - 5), 7, 5, new Color(226, 196, 120));
                    world.AddComponent(e, new DigEnemyComponent(kind, DigReasonsRules.GrubHealth * t, 1f, "an ore grub", new Color(226, 196, 120)));
                    world.AddComponent(e, new DigGrubComponent { Home = at });
                    return e;
                }
                case DigEnemyKind.Thief:
                {
                    var e = Body(world, new Vector2(at.X - 3, at.Y - 7), 6, 7, new Color(120, 150, 110));
                    world.AddComponent(e, new DigEnemyComponent(kind, DigReasonsRules.ThiefHealth * t, 0f, "a pilferer", new Color(120, 150, 110)));
                    world.AddComponent(e, new DigThiefComponent { Walk = new DigCrawlerComponent(at.X % 2 < 1 ? 1 : -1, 12f * speed) });
                    return e;
                }
                case DigEnemyKind.Tick:
                {
                    var e = Body(world, new Vector2(at.X - 2, at.Y), 5, 4, new Color(170, 80, 150));
                    world.AddComponent(e, new DigEnemyComponent(kind, DigReasonsRules.TickHealth * t, 1f, "a drop tick", new Color(170, 80, 150)));
                    world.AddComponent(e, new DigTickComponent());
                    return e;
                }
                case DigEnemyKind.Mimic:
                {
                    var e = Body(world, new Vector2(at.X - 4, at.Y - 6), 8, 6, new Color(255, 200, 70));
                    world.AddComponent(e, new DigEnemyComponent(kind, DigReasonsRules.MimicHealth * t, 0f, "an ore mimic", new Color(255, 200, 70)));
                    world.AddComponent(e, new DigMimicComponent { LastHealth = DigReasonsRules.MimicHealth * t });
                    return e;
                }
                case DigEnemyKind.Spitter:
                {
                    var e = Body(world, new Vector2(at.X - 3, at.Y - 7), 7, 7, new Color(120, 200, 90));
                    world.AddComponent(e, new DigEnemyComponent(kind, DigReasonsRules.SpitterHealth * t, 1f, "a spitter", new Color(120, 200, 90)));
                    world.AddComponent(e, new DigSpitterComponent { ShotTimer = 1.2f, Walk = new DigCrawlerComponent(1, 10f * speed) });
                    return e;
                }
                case DigEnemyKind.Mole:
                {
                    var e = Body(world, new Vector2(at.X - 3, at.Y - 3), 6, 6, new Color(150, 110, 90));
                    world.AddComponent(e, new DigEnemyComponent(kind, DigReasonsRules.MoleHealth * t, 1f, "a mole", new Color(150, 110, 90)));
                    world.AddComponent(e, new DigMoleComponent { RestTimer = 2f });
                    return e;
                }
                case DigEnemyKind.FireBat:
                {
                    var e = Body(world, new Vector2(at.X - 3, at.Y - 2), 6, 4, new Color(255, 120, 50));
                    world.AddComponent(e, new DigEnemyComponent(kind, DigReasonsRules.FireBatHealth * t, 0f, "a fire bat", new Color(255, 120, 50)));
                    world.AddComponent(e, new DigFireBatComponent { Home = at, Orbit = at.X * 0.1f });
                    world.AddComponent(e, new LightSourceComponent(16f, 0.6f, 0.2f));
                    return e;
                }
                case DigEnemyKind.Worm:
                {
                    var e = Body(world, new Vector2(at.X - 3, at.Y - 3), 7, 7, new Color(200, 90, 110));
                    world.AddComponent(e, new DigEnemyComponent(kind, DigReasonsRules.WormHealth * t, DigReasonsRules.WormDamage, "a listener worm", new Color(200, 90, 110)));
                    var trail = new Vector2[12];
                    for (int i = 0; i < trail.Length; i++) trail[i] = at;
                    world.AddComponent(e, new DigWormComponent { Heading = Vector2.UnitX, Trail = trail });
                    return e;
                }
                case DigEnemyKind.Slug:
                {
                    var e = Body(world, new Vector2(at.X - 4, at.Y - 4), 8, 4, new Color(255, 150, 60));
                    world.AddComponent(e, new DigEnemyComponent(kind, DigReasonsRules.SlugHealth * t, 1f, "a magma slug", new Color(255, 150, 60)));
                    world.AddComponent(e, new DigSlugComponent { TrailTimer = 0.5f, Walk = new DigCrawlerComponent(at.X % 2 < 1 ? 1 : -1, DigReasonsRules.SlugSpeed * speed) });
                    world.AddComponent(e, new LightSourceComponent(14f, 0.5f, 0.2f));
                    return e;
                }
                case DigEnemyKind.NestHeart:
                    return DigRunFactory.SpawnNestHeart(world, at + new Vector2(0, 4), toughness);
                case DigEnemyKind.Bat:
                    return DigRunFactory.SpawnBat(world, at, toughness);
                case DigEnemyKind.Burrower:
                    return DigRunFactory.SpawnBurrower(world, at, toughness);
                default:
                    return DigRunFactory.SpawnCrawler(world, at, 1, toughness);
            }
        }

        private static Entity Body(World world, Vector2 topLeft, int w, int h, Color color)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new PositionComponent(topLeft.X, topLeft.Y));
            world.AddComponent(e, new ColliderComponent(new Rectangle(0, 0, w, h), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(e, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(w, h)));
            return e;
        }

        /// <summary>A pocket marker (glint, value readout for tests and the bot).</summary>
        public static Entity SpawnPocket(World world, DigPocketSpawn spawn)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new PositionComponent(spawn.Center.X, spawn.Center.Y));
            world.AddComponent(e, new DigOrePocketComponent
            {
                Center = spawn.Center, Radius = spawn.Radius, Kind = spawn.Kind, Value = spawn.Value,
                OreCells = spawn.OreCells, OreCellsLeft = spawn.OreCells, Gem = spawn.Gem, ValueLeft = spawn.Value,
            });
            // A faint light: the pocket's rim shows through the dark from a distance.
            world.AddComponent(e, new LightSourceComponent(18f, 0.35f, 0.15f));
            return e;
        }

        /// <summary>A spitter's glob.</summary>
        public static Entity SpawnGlob(World world, Vector2 from, Vector2 velocity)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new PixelTerrain.Components.PixelProjectileComponent(from, velocity, DigReasonsRules.GlobGravity, 3f, 1.5f));
            world.AddComponent(e, new DigGlobComponent { Damage = 1f });
            return e;
        }

        public static Entity SpawnHazardSpot(World world, Vector2 bottomCenter, float lifetime, float damage, string cause)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new PositionComponent(bottomCenter.X - 3, bottomCenter.Y - 2));
            world.AddComponent(e, new ColliderComponent(new Rectangle(0, 0, 6, 2), ColliderComponent.ColliderType.Static));
            world.AddComponent(e, new DigHazardSpotComponent { Lifetime = lifetime, Damage = damage, Cause = cause });
            return e;
        }
    }
}
