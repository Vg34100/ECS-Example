using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.TopDown.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Data
{
    public enum TdEnemyKind : byte { Mossling, Beetle, Spitter, Shellback, Flitter, Burrower, Wisp, Guard, BrambleBeetle, MireMoth, Grindback, HushWarden }

    /// <summary>One enemy type: stats and look; <see cref="TdEnemyRecipes.Apply"/> adds its behaviour from shared parts.</summary>
    public readonly struct TdEnemyRecipe
    {
        public readonly TdEnemyKind Kind;
        public readonly string Name;
        public readonly char Letter;
        public readonly int Health;
        public readonly int Width, Height;
        public readonly int ContactDamage;
        public readonly bool Flying;
        public readonly bool BombOnly;
        public readonly Color Color;
        public readonly string Hint;

        public TdEnemyRecipe(TdEnemyKind kind, string name, char letter, int health, int width, int height, int contact, bool flying, bool bombOnly, Color color, string hint)
        {
            Kind = kind; Name = name; Letter = letter; Health = health; Width = width; Height = height; ContactDamage = contact;
            Flying = flying; BombOnly = bombOnly; Color = color; Hint = hint;
        }
    }

    /// <summary>
    /// THORNVALE's enemies as data (VECTOR's rule: enemies are recipes, not code paths). Each recipe lists which shared
    /// components the enemy gets: SeekTarget + Chase / Orbit (TargetMovementSystem), Wander, LeapAttack (hops, charges,
    /// lunges, swoops, all with a wind-up tell), TimedTargetedFire + AttackWindup (shooters), FrontGuard (shields),
    /// SurfaceCycle (burrowers), NavigationAgent (routes round walls). Bosses use <see cref="Systems.TdBossSystem"/>.
    /// </summary>
    public static class TdEnemyRecipes
    {
        public static readonly TdEnemyRecipe[] All =
        {
            new TdEnemyRecipe(TdEnemyKind.Mossling, "MOSSLING", 'm', 2, 10, 9, 1, false, false, new Color(110, 190, 80), "Hops at you after a squat."),
            new TdEnemyRecipe(TdEnemyKind.Beetle, "BEETLE", 'b', 3, 12, 10, 1, false, false, new Color(170, 110, 60), "Rears up, then charges in a straight line."),
            new TdEnemyRecipe(TdEnemyKind.Spitter, "SPITTER", 'p', 2, 12, 12, 1, false, false, new Color(220, 110, 160), "Swells, then spits a seed."),
            new TdEnemyRecipe(TdEnemyKind.Shellback, "SHELLBACK", 'k', 3, 12, 12, 1, false, false, new Color(110, 140, 170), "Its shell blocks the sword. Hit it from the side."),
            new TdEnemyRecipe(TdEnemyKind.Flitter, "FLITTER", 'f', 1, 8, 8, 1, true, false, new Color(170, 120, 220), "Circles, then swoops."),
            new TdEnemyRecipe(TdEnemyKind.Burrower, "BURROWER", 'u', 2, 12, 11, 1, false, false, new Color(150, 110, 80), "Tunnels close, pops up and spits."),
            new TdEnemyRecipe(TdEnemyKind.Wisp, "WISP", 'w', 1, 9, 9, 1, true, true, new Color(255, 240, 150), "Bounces off walls. Only a blast puts it out."),
            new TdEnemyRecipe(TdEnemyKind.Guard, "THORN GUARD", 'g', 4, 12, 12, 2, false, false, new Color(190, 60, 60), "Stalks you and lunges."),
            new TdEnemyRecipe(TdEnemyKind.BrambleBeetle, "BRAMBLE BEETLE", 'Z', 12, 28, 22, 2, false, false, new Color(150, 90, 50), "Charges and stuns itself on walls."),
            new TdEnemyRecipe(TdEnemyKind.MireMoth, "MIRE MOTH", 'Z', 14, 26, 18, 2, true, false, new Color(150, 170, 110), "Out of reach until the hook pulls it down."),
            new TdEnemyRecipe(TdEnemyKind.Grindback, "GRINDBACK", 'Z', 14, 26, 22, 2, false, false, new Color(140, 138, 150), "Rams. Only someone heavy can stop it."),
            new TdEnemyRecipe(TdEnemyKind.HushWarden, "THE HUSH WARDEN", 'Z', Pitches.TdWardenTuning.Health, 16, 18, 2, true, false, new Color(206, 212, 228), "Fog until it takes shape. Round 4 pitch boss."),
        };

        public static TdEnemyRecipe Get(TdEnemyKind kind) => All[(int)kind];

        public static bool TryForLetter(char letter, string bossKind, out TdEnemyRecipe recipe)
        {
            if (letter == TdTiles.Boss)
            {
                recipe = Get(bossKind == TdWorld.BossMoth ? TdEnemyKind.MireMoth : bossKind == TdWorld.BossGrindback ? TdEnemyKind.Grindback : bossKind == TdWorld.BossWarden ? TdEnemyKind.HushWarden : TdEnemyKind.BrambleBeetle);
                return true;
            }
            foreach (var r in All)
                if (r.Letter == letter && r.Kind < TdEnemyKind.BrambleBeetle) { recipe = r; return true; }
            recipe = default;
            return false;
        }

        /// <summary>Creates an enemy centered on <paramref name="center"/> with its recipe's components.</summary>
        public static Entity Spawn(World world, TdEnemyRecipe recipe, Vector2 center, Point spawnTile, Point room, int variant)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new PositionComponent(center.X - recipe.Width / 2f, center.Y - recipe.Height / 2f));
            world.AddComponent(e, new VelocityComponent(0f, 0f));
            world.AddComponent(e, new ColliderComponent(new Rectangle(0, 0, recipe.Width, recipe.Height), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(e, new StatsComponent(recipe.Health));
            if (recipe.Kind < TdEnemyKind.BrambleBeetle)
                world.AddComponent(e, new PositionSwap.Components.SwappableComponent(Gimmicks.TdGimmickInfo.SwapDaze)); // gimmick prototype only
            world.AddComponent(e, new EnemyComponent());
            world.AddComponent(e, new FactionComponent(Faction.Enemy));
            world.AddComponent(e, new SeekTargetComponent { DesiredFaction = Faction.Player, TargetId = -1, RetargetInterval = 0.4f });
            world.AddComponent(e, new TdBodyComponent { Kind = recipe.Flying ? TdBodyKind.Flyer : TdBodyKind.Walker });
            world.AddComponent(e, new TdEnemyComponent
            {
                Kind = recipe.Kind, ContactDamage = recipe.ContactDamage, BombOnly = recipe.BombOnly,
                Boss = recipe.Kind >= TdEnemyKind.BrambleBeetle, Facing = Vector2.UnitY, SpawnTile = spawnTile,
                AnimTime = variant * 0.37f,
            });
            world.AddComponent(e, new TdRoomEntityComponent { Room = room });
            Apply(world, e, recipe.Kind, variant);
            return e;
        }

        /// <summary>The behaviour parts of each kind (numbers here are the tuning).</summary>
        public static void Apply(World world, Entity e, TdEnemyKind kind, int variant)
        {
            switch (kind)
            {
                case TdEnemyKind.Mossling:
                    world.AddComponent(e, new WanderComponent(16f, 0.6f, 1.6f, 0.35f, engageRange: 72f));
                    world.AddComponent(e, new ChaseTargetComponent { Speed = 14f, StopDistance = 0f });
                    world.AddComponent(e, new LeapAttackComponent(triggerRange: 72f, windupDuration: 0.42f, leapDuration: 0.26f, leapSpeed: 125f,
                        interval: 1.25f, initialCooldown: 0.8f + variant * 0.3f, minRange: 0f));
                    break;
                case TdEnemyKind.Beetle:
                    world.AddComponent(e, new WanderComponent(24f, 0.8f, 1.8f, 0.2f, engageRange: 0f));
                    world.AddComponent(e, new LeapAttackComponent(triggerRange: 104f, windupDuration: 0.6f, leapDuration: 0.55f, leapSpeed: 165f,
                        interval: 2.4f, initialCooldown: 1.2f + variant * 0.4f, minRange: 8f));
                    break;
                case TdEnemyKind.Spitter:
                    world.AddComponent(e, new TimedTargetedFireComponent(interval: 2.3f, range: 150f, damage: 1f, speed: 92f, targetFaction: Faction.Player) { Cooldown = 1.2f + variant * 0.5f });
                    world.AddComponent(e, new AttackWindupComponent(0.62f));
                    break;
                case TdEnemyKind.Shellback:
                    world.AddComponent(e, new ChaseTargetComponent { Speed = 22f, StopDistance = 0f });
                    world.AddComponent(e, new NavigationAgentComponent());
                    world.AddComponent(e, new FrontGuardComponent(halfArc: 0.95f, turnRate: 2.6f));
                    break;
                case TdEnemyKind.Flitter:
                    world.AddComponent(e, new OrbitTargetComponent { Speed = 52f, PreferredDistance = 38f, Direction = variant % 2 == 0 ? 1f : -1f });
                    world.AddComponent(e, new LeapAttackComponent(triggerRange: 58f, windupDuration: 0.34f, leapDuration: 0.3f, leapSpeed: 150f,
                        interval: 2.1f, initialCooldown: 1.4f + variant * 0.35f, minRange: 0f));
                    break;
                case TdEnemyKind.Burrower:
                    world.AddComponent(e, new SurfaceCycleComponent(hidden: 1.5f, rise: 0.6f, exposed: 1.9f, sink: 0.45f, surfaceDistance: 44f, tunnelSpeed: 70f)
                    { Timer = 0.8f + variant * 0.4f });
                    world.AddComponent(e, new TimedTargetedFireComponent(interval: 1.4f, range: 170f, damage: 1f, speed: 105f, targetFaction: Faction.Player) { Cooldown = 1.4f });
                    world.AddComponent(e, new AttackWindupComponent(0.45f));
                    break;
                case TdEnemyKind.Wisp:
                {
                    var body = world.GetComponent<TdBodyComponent>(e);
                    body.Kind = TdBodyKind.Walker; // bounces off pits too
                    body.BounceOnWalls = true;
                    world.AddComponent(e, body);
                    float sx = variant % 2 == 0 ? 1f : -1f, sy = variant % 3 == 0 ? -1f : 1f;
                    world.AddComponent(e, new VelocityComponent(52f * sx, 52f * sy));
                    world.RemoveComponent<SeekTargetComponent>(e);
                    break;
                }
                case TdEnemyKind.Guard:
                    world.AddComponent(e, new ChaseTargetComponent { Speed = 30f, StopDistance = 0f });
                    world.AddComponent(e, new NavigationAgentComponent());
                    world.AddComponent(e, new LeapAttackComponent(triggerRange: 52f, windupDuration: 0.48f, leapDuration: 0.22f, leapSpeed: 185f,
                        interval: 1.7f, initialCooldown: 1.0f + variant * 0.3f, minRange: 10f));
                    break;
                case TdEnemyKind.BrambleBeetle:
                    world.AddComponent(e, new FrontGuardComponent(halfArc: 1.2f, turnRate: 0f));
                    world.AddComponent(e, new TdBossComponent { State = TdBossState.Intro, Timer = 1.2f });
                    break;
                case TdEnemyKind.Grindback:
                    world.AddComponent(e, new FrontGuardComponent(halfArc: 1.2f, turnRate: 0f));
                    world.AddComponent(e, new TdBossComponent { State = TdBossState.Intro, Timer = 1.2f, ShotTimer = Systems.TdBossTuning.GrindGustEvery });
                    break;
                case TdEnemyKind.HushWarden:
                    Pitches.TdWarden.Setup(world, e);
                    break;
                case TdEnemyKind.MireMoth:
                    world.AddComponent(e, new TdBossComponent { State = TdBossState.Intro, Timer = 1.2f, Height = 14f, SummonTimer = 6f, ShotTimer = 2.5f });
                    var mothBody = world.GetComponent<TdBodyComponent>(e);
                    mothBody.Kind = TdBodyKind.Flyer;
                    world.AddComponent(e, mothBody);
                    break;
            }
        }
    }
}
