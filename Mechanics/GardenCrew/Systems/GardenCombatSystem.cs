using System;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Components;
using ECS_Base.Mechanics.Creatures3D.Systems;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Presentation;
using ECS_Base.Mechanics.Movement3D.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Systems
{
    /// <summary>
    /// What creatures do to the crew (swallowed helpers are lost, the keeper is hurt and shoved) and what the crew does to
    /// creatures (hurt flash, death, carcass loot, the big creature's dial piece). The keeper heals at camp.
    /// </summary>
    public class GardenCombatSystem : ICreaturePreyHandler
    {
        private readonly GardenSession _session;

        public GardenCombatSystem(GardenSession session) { _session = session; }

        public void Swallow(World world, Entity prey, Entity creature)
        {
            if (!world.HasComponent<SquadMemberComponent>(prey) || world.HasComponent<SquadMemberLostComponent>(prey)) return;
            SquadRules.Lose(world, prey, creature.Id);
            if (world.TryGetComponent<CreaturePreyComponent>(prey, out var p)) { p.Hidden = true; world.AddComponent(prey, p); }
            _session.Report.Eaten++;
        }

        public void Hurt(World world, Entity prey, Entity creature, float damage, Vector3 push)
        {
            if (!world.TryGetComponent<KeeperComponent>(prey, out var k) || !world.TryGetComponent<StatsComponent>(prey, out var stats)) return;
            if (stats.IsProtected || stats.IsDead) return;
            stats.TakeDamage(damage);
            world.AddComponent(prey, stats);
            InvulnerabilitySystem.Grant(world, prey, GardenRules.KeeperHurtInvulnerable);
            world.AddComponent(prey, new Knockback3DComponent(push, .35f));
            k.HurtFlash = 1f;
            world.AddComponent(prey, k);
            Camera3DSystem.Shake(world, .3f, .3f);
            HitStop.Trigger(world, .08f, .2f);
            GardenSounds.Play(GardenSfx.Hurt);
        }

        public void Update(World world, float deltaTime)
        {
            if (GardenFlow.IsSuspended(world)) return;

            foreach (var e in world.Query<KeeperComponent>().ToList())
            {
                var k = world.GetComponent<KeeperComponent>(e);
                k.HurtFlash = MathF.Max(0f, k.HurtFlash - deltaTime * 3f);
                var stats = world.GetComponent<StatsComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                bool atCamp = SquadRules.DistanceXZ(p, GardenRules.CampCenter) <= GardenRules.CampRadius;
                if (atCamp && !stats.IsDead && stats.Health < stats.MaxHealth)
                {
                    stats.Health = MathF.Min(stats.MaxHealth, stats.Health + GardenRules.KeeperRegenAtCamp * deltaTime);
                    world.AddComponent(e, stats);
                }
                if (stats.IsDead && !k.KnockedOut)
                {
                    k.KnockedOut = true;
                    _session.Report.KnockedOut = true;
                    _session.Banner("KNOCKED OUT", "The crew carries the keeper home. Helpers out in the garden are lost.", new Color(255, 120, 110), 4f);
                }
                if (world.TryGetComponent<CreaturePreyComponent>(e, out var prey) && prey.Hidden != atCamp)
                {
                    prey.Hidden = atCamp;
                    world.AddComponent(e, prey);
                }
                world.AddComponent(e, k);
            }

            foreach (var e in world.Query<GardenCreatureComponent>().ToList())
            {
                var gc = world.GetComponent<GardenCreatureComponent>(e);
                var stats = world.GetComponent<StatsComponent>(e);
                if (gc.LastHealth >= 0f && stats.Health < gc.LastHealth - .01f)
                {
                    if (gc.HurtFlash < .15f) gc.HurtFlash = 1f; // pulses, never a solid white body under a swarm
                    if (WorldRandom.NextFloat(world) < .25f) GardenSounds.Play(GardenSfx.CreatureHit, .35f);
                }
                gc.LastHealth = stats.Health;
                gc.HurtFlash = MathF.Max(0f, gc.HurtFlash - deltaTime * 5f);
                var t = world.GetComponent<Transform3DComponent>(e);
                if (stats.IsDead && !gc.Dead)
                {
                    gc.Dead = true;
                    world.RemoveComponent<CreatureComponent>(e);
                    world.AddComponent(e, new SquadIgnoredComponent());
                    GardenFeedback.CreatureDied(world, t.Position, gc.Kind);
                }
                if (gc.Dead)
                {
                    gc.DeadTime += deltaTime;
                    if (gc.DeadTime > .7f)
                    {
                        Drop(world, gc.Kind, t.Position);
                        world.RemoveEntity(e);
                        continue;
                    }
                }
                world.AddComponent(e, gc);
            }
        }

        private void Drop(World world, CreatureKind kind, Vector3 at)
        {
            Entity nest = world.Query<NestComponent>().FirstOrDefault();
            if (nest == null) return;
            var built = new GardenLayout.Built { Nest = nest };
            if (kind == CreatureKind.Ironhorn)
            {
                _session.Progress.Set(GardenFlag.BossDefeated);
                var def = GardenTreasures.All[8];
                var piece = GardenLayout.Treasure(world, built, _session.Progress, def);
                if (piece != null)
                {
                    var t = world.GetComponent<Transform3DComponent>(piece);
                    t.Position = new Vector3(at.X, ECS_Base.Mechanics.Terrain3D.Data.TerrainGround.Height(world, at) + 1f, at.Z);
                    world.AddComponent(piece, t);
                }
                _session.Banner("IRONHORN BEATEN", "It dropped the last dial piece. Carry it home.", new Color(250, 214, 88), 6f);
                return;
            }
            var (value, weight) = GardenCreatures.DropOf(kind);
            if (value <= 0) return;
            var loot = GardenLayout.Loot(world, built, at, LootShape.Carcass, value, weight);
            var lc = world.GetComponent<LootComponent>(loot);
            lc.FromCreature = kind;
            world.AddComponent(loot, lc);
        }
    }
}
