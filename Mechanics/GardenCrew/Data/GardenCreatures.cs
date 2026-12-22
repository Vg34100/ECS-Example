using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Components;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>Creature types (save/scenario names: only append).</summary>
    public enum CreatureKind { Mite, SnapBulb, ShellBeetle, SpitGrub, GloomMoth, Ironhorn }

    /// <summary>
    /// Creatures are recipes, not code paths: each kind is a list of shared Creatures3D / Squad components with numbers.
    /// New creature = new case here; new behavior = new generic component + system.
    /// </summary>
    public static class GardenCreatures
    {
        public static string NameOf(CreatureKind kind) => kind switch
        {
            CreatureKind.Mite => "GARDEN MITE",
            CreatureKind.SnapBulb => "SNAP BULB",
            CreatureKind.ShellBeetle => "SHELL BEETLE",
            CreatureKind.SpitGrub => "SPIT GRUB",
            CreatureKind.GloomMoth => "GLOOM MOTH",
            CreatureKind.Ironhorn => "IRONHORN",
            _ => kind.ToString().ToUpperInvariant(),
        };

        /// <summary>One line for the first-sighting banner.</summary>
        public static string HintOf(CreatureKind kind) => kind switch
        {
            CreatureKind.Mite => "Small and hungry. Throw a few bugs on it.",
            CreatureKind.SnapBulb => "Rooted. Snaps at anything close. Hit it from the side.",
            CreatureKind.ShellBeetle => "Hard shell: only rock golems hurt it properly.",
            CreatureKind.SpitGrub => "Spits goo from range. Rush it.",
            CreatureKind.GloomMoth => "Lives in the dark. Light falls it out of the air.",
            CreatureKind.Ironhorn => "Charges. Make it hit a wall, then swarm it.",
            _ => string.Empty,
        };

        /// <summary>Loot value of the carcass (hatches this many cocoons) and its weight.</summary>
        public static (int Value, float Weight) DropOf(CreatureKind kind) => kind switch
        {
            CreatureKind.Mite => (3, 1f),
            CreatureKind.SnapBulb => (5, 2f),
            CreatureKind.ShellBeetle => (8, 3f),
            CreatureKind.SpitGrub => (5, 2f),
            CreatureKind.GloomMoth => (3, 1f),
            _ => (0, 0f),
        };

        public static Entity Spawn(World world, CreatureKind kind, Vector3 position)
        {
            var e = world.CreateEntity();
            position.Y = ECS_Base.Mechanics.Terrain3D.Data.TerrainGround.Height(world, position);
            world.AddComponent(e, new Transform3DComponent(position));
            world.AddComponent(e, new GardenCreatureComponent(kind));
            switch (kind)
            {
                case CreatureKind.Mite:
                    world.AddComponent(e, new StatsComponent(10f));
                    world.AddComponent(e, new CreatureComponent(position, speed: 2.6f, radius: .45f, aggroRadius: 5f, leashRadius: 9f));
                    world.AddComponent(e, new CreatureBiteComponent { Range = .6f, ConeCos = .4f, Windup = .55f, Recover = 1.2f, MaxSwallow = 1, Damage = 1f, Knockback = 5f });
                    world.AddComponent(e, new SwarmTargetComponent(.45f));
                    break;
                case CreatureKind.SnapBulb:
                    world.AddComponent(e, new StatsComponent(18f));
                    world.AddComponent(e, new CreatureComponent(position, speed: 0f, radius: .6f, aggroRadius: 3.4f, leashRadius: 4f) { Stationary = true, TurnSpeed = 3f });
                    world.AddComponent(e, new CreatureBiteComponent { Range = 1.5f, ConeCos = .25f, Windup = .75f, Recover = 1.6f, MaxSwallow = 3, Damage = 2f, Knockback = 6f });
                    world.AddComponent(e, new SwarmTargetComponent(.6f, shakeInterval: 3f));
                    break;
                case CreatureKind.ShellBeetle:
                    world.AddComponent(e, new StatsComponent(30f));
                    world.AddComponent(e, new CreatureComponent(position, speed: 1.9f, radius: .75f, aggroRadius: 6f, leashRadius: 10f));
                    world.AddComponent(e, new CreatureBiteComponent { Range = .9f, ConeCos = .5f, Windup = .8f, Recover = 1.4f, MaxSwallow = 2, Damage = 2f, Knockback = 6f });
                    world.AddComponent(e, new SwarmTargetComponent(.75f, shakeInterval: 4f) { LightHitMultiplier = .15f });
                    break;
                case CreatureKind.SpitGrub:
                    world.AddComponent(e, new StatsComponent(14f));
                    world.AddComponent(e, new CreatureComponent(position, speed: 1.7f, radius: .55f, aggroRadius: 8f, leashRadius: 10f));
                    world.AddComponent(e, new CreatureSpitComponent { Range = 7f, KeepAway = 3f, Windup = .9f, Recover = 2.2f, SplashRadius = 1.1f, MaxSwallow = 2, Damage = 1f, FlightTime = .9f });
                    world.AddComponent(e, new SwarmTargetComponent(.55f, shakeInterval: 3.5f));
                    break;
                case CreatureKind.GloomMoth:
                    world.AddComponent(e, new StatsComponent(8f));
                    world.AddComponent(e, new CreatureComponent(position, speed: 3.4f, radius: .45f, aggroRadius: 7f, leashRadius: 9f, wanderRadius: 4f));
                    world.AddComponent(e, new CreatureBiteComponent { Range = .9f, ConeCos = .3f, Windup = .5f, Recover = 1.5f, MaxSwallow = 1, Damage = 1f, Knockback = 4f });
                    world.AddComponent(e, new CreatureFlyerComponent { CruiseHeight = 2.4f, RestEvery = 6f, RestFor = 2.5f, Timer = 6f });
                    world.AddComponent(e, new SwarmTargetComponent(.45f) { AirborneHeight = 1.4f });
                    break;
                case CreatureKind.Ironhorn:
                    world.AddComponent(e, new StatsComponent(520f));
                    world.AddComponent(e, new CreatureComponent(position, speed: 2.2f, radius: 1.4f, aggroRadius: 12f, leashRadius: 14f) { TurnSpeed = 2.2f });
                    world.AddComponent(e, new CreatureChargeComponent { MinRange = 3.5f, MaxRange = 11f, Windup = 1.1f, Speed = 11f, Duration = 1.2f, Recover = 1f, StunTime = 3.5f, HitRadius = 1.5f, MaxSwallow = 4, Damage = 3f, Knockback = 9f });
                    world.AddComponent(e, new CreatureBiteComponent { Range = 1.3f, ConeCos = .4f, Windup = .7f, Recover = 1.2f, MaxSwallow = 3, Damage = 2f, Knockback = 7f });
                    world.AddComponent(e, new SwarmTargetComponent(1.4f, shakeInterval: 3.2f) { LightHitMultiplier = .35f, AirborneHeight = 3f });
                    break;
            }
            float radius = world.GetComponent<CreatureComponent>(e).Radius;
            if (kind != CreatureKind.GloomMoth) world.AddComponent(e, new GroundBodyComponent(radius * .8f));
            return e;
        }
    }
}
