using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Codex.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Conversion.Data;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// PROTOTYPE hook REWRITE, Vector side: is it on, what can be rewritten, how long it takes, and what rewriting does to
    /// an enemy. The generic halves are <see cref="Conversion.Systems.ChannelSystem"/> (hold to channel),
    /// <see cref="Allegiance"/> (switch sides), <see cref="ConversionRoster"/> (cap) and the shared AI/Combat systems,
    /// which keep running the rewritten unit's recipe for its new side. Per frame: <see cref="ArenaRewriteSystem"/>;
    /// drawing: ArenaRewritePresentationSystem; numbers: <see cref="ArenaRewriteTuning"/>.
    /// </summary>
    public static class ArenaRewrite
    {
        public static bool IsOn(World world)
        {
            if (!ArenaHooks.TryGet(world, out _, out var hooks) || ArenaStorySystem.IsInStoryRun(world)) return false;
            return ArenaSandboxTools.IsActive(world) ? hooks.SandboxRewrite : hooks.ArcadeRewrite;
        }

        /// <summary>Rewrites only happen over live play (the hooks' gate: no menus, pause, level-up or game over).</summary>
        public static bool IsSuspended(World world) => ArenaHooks.IsSuspended(world);

        /// <summary>
        /// A living, ordinary enemy: not a boss or a boss's body (Divider/brood segments, Chorus fragments, pooled or
        /// shield-linked parts), not Spikes (<see cref="ArenaRewriteTuning.Fit"/>), not already yours.
        /// </summary>
        public static bool IsRewritable(World world, Entity entity)
        {
            if (entity == null || !world.TryGetComponent<ArenaEnemyComponent>(entity, out var enemy) || enemy.IsResolved) return false;
            if (!world.TryGetComponent<StatsComponent>(entity, out var stats) || stats.IsDead) return false;
            if (ArenaRewriteTuning.Fit(enemy.Role) == ArenaRewriteFit.Excluded) return false;
            if (world.HasComponent<ArenaBossComponent>(entity) || world.HasComponent<ArenaWormSegmentComponent>(entity) ||
                world.HasComponent<ArenaChorusFragmentComponent>(entity) || world.HasComponent<HealthPoolMemberComponent>(entity) ||
                world.HasComponent<ShieldLinkComponent>(entity) || world.HasComponent<ArenaRewrittenComponent>(entity)) return false;
            return !world.TryGetComponent<FactionComponent>(entity, out var faction) || faction.Value == Faction.Enemy;
        }

        public static IEnumerable<Entity> Candidates(World world, Entity caster) => world.Query<ArenaEnemyComponent, PositionComponent>();
        public static bool IsValidTarget(World world, Entity caster, Entity target) => IsOn(world) && IsRewritable(world, target);

        /// <summary>Channel seconds for this target: longer the healthier it is (<see cref="ArenaRewriteTuning.ChannelSeconds"/>).</summary>
        public static float ChannelSeconds(World world, Entity caster, Entity target) =>
            ArenaRewriteTuning.ChannelSeconds(world.TryGetComponent<StatsComponent>(target, out var stats) ? stats.HealthPercentage : 1f);

        /// <summary>Living (or just-killed) rewritten units.</summary>
        public static List<Entity> Allies(World world) => world.Query<ArenaRewrittenComponent>().ToList();

        /// <summary>Rewrites in play (a Sweeper pair counts once).</summary>
        public static int RewriteCount(World world, Entity converter) => ConversionRoster.Groups(world, converter.Id).Count;

        /// <summary>
        /// A channel completed: the target (and, for a Sweeper, its partner end) switches to the player's side. When that
        /// would go over <see cref="ArenaRewriteTuning.MaxAllies"/>, the oldest rewrite breaks down first.
        /// </summary>
        public static void Complete(World world, Entity player, Entity target)
        {
            if (!IsRewritable(world, target)) return;
            var members = new List<Entity> { target };
            var partner = SweeperPartner(world, target);
            if (partner != null && IsRewritable(world, partner)) members.Add(partner);

            foreach (var group in ConversionRoster.OverCap(world, player.Id, ArenaRewriteTuning.MaxAllies))
            {
                System.Console.WriteLine($"[rewrite] cap {ArenaRewriteTuning.MaxAllies}: the oldest rewrite ({group.Count} unit(s)) breaks down");
                foreach (var ally in group) Release(world, ally);
            }

            int groupId = ConversionRoster.NextGroup(world);
            foreach (var member in members) Convert(world, player, member, groupId);
            VectorAudioService.PlayUplinkComplete();
            ArenaImpactFeedback.Shake(world, .18f);
        }

        /// <summary>The other end of a Sweeper lane (the beam lives on one end and names the other).</summary>
        internal static Entity SweeperPartner(World world, Entity end)
        {
            if (world.TryGetComponent<LinkedBeamComponent>(end, out var beam)) return EntityLookup.Find(world, beam.PartnerId);
            foreach (var other in world.Query<LinkedBeamComponent>())
                if (world.GetComponent<LinkedBeamComponent>(other).PartnerId == end.Id) return other;
            return null;
        }

        /// <summary>
        /// Switches one enemy: it stops being an arena enemy (waves, kill credit, player shots and contact damage ignore it),
        /// all its recipe components swap sides (<see cref="Allegiance.SwitchSides"/>), it is rebuilt tougher at full health and starts
        /// wearing out, and it rams enemies it touches. Escorts guard the player; protection is weaker; a Sweeper beam burns less.
        /// </summary>
        internal static void Convert(World world, Entity player, Entity entity, int group)
        {
            var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
            Color color = world.TryGetComponent<ArenaVisualComponent>(entity, out var visual) ? visual.FillColor : Color.White;

            world.RemoveComponent<ArenaEnemyComponent>(entity);
            world.RemoveComponent<EnemyComponent>(entity);
            world.RemoveComponent<CodexSubjectComponent>(entity);     // its kill is not yours to log
            world.RemoveComponent<SplitOnDeathComponent>(entity);     // children would spawn as enemies
            world.RemoveComponent<TimedDamageModifierComponent>(entity); // an enemy Shielder's cover
            world.RemoveComponent<MoveTargetOverrideComponent>(entity);
            world.RemoveComponent<ActionLockComponent>(entity);

            Allegiance.SwitchSides(world, entity, Faction.Enemy, Faction.Player);
            // After the swap (a clash added before it would be swapped to hit the player's side).
            world.AddComponent(entity, new ContactClashComponent(ArenaRewriteTuning.AllyContactDamage, Faction.Enemy, ArenaRewriteTuning.AllyClashInterval));
            world.AddComponent(entity, new TargetableComponent());

            if (world.TryGetComponent<EscortAllyComponent>(entity, out var escort)) { escort.AllyId = player.Id; world.AddComponent(entity, escort); }
            if (world.TryGetComponent<NearbyAllyProtectionComponent>(entity, out var guard))
            {
                guard.Multiplier = ArenaRewriteTuning.ShielderWardMultiplier;
                world.AddComponent(entity, guard);
            }
            if (world.TryGetComponent<LinkedBeamComponent>(entity, out var beam)) { beam.Damage = ArenaRewriteTuning.SweeperAllyBeamDamage; world.AddComponent(entity, beam); }

            var stats = world.GetComponent<StatsComponent>(entity);
            stats.MaxHealth *= ArenaRewriteTuning.AllyHealthMultiplier;
            stats.Health = stats.MaxHealth;
            stats.IsDead = false;
            stats.IsInvulnerable = false;
            world.AddComponent(entity, stats);
            world.AddComponent(entity, HealthDecayComponent.Over(stats.MaxHealth, ArenaRewriteTuning.AllySeconds));
            world.AddComponent(entity, new InvulnerabilityOnHitComponent(ArenaRewriteTuning.AllyHitInvulnerable));

            if (world.TryGetComponent<ArenaVisualComponent>(entity, out visual)) { visual.FillColor = ArenaRewriteTuning.AllyCore; world.AddComponent(entity, visual); }
            world.AddComponent(entity, new ConvertedComponent(player.Id, group));
            world.AddComponent(entity, new ArenaRewrittenComponent(enemy.Role, color));
            Burst(world, entity, expired: false);
        }

        /// <summary>An ally breaking down (worn out, killed, replaced, or REWRITE switched off): a ring, and it is gone. No kill credit.</summary>
        internal static void Release(World world, Entity ally)
        {
            if (!world.GetEntities().Contains(ally)) return;
            if (world.TryGetComponent<ArenaRewrittenComponent>(ally, out var rewritten))
                System.Console.WriteLine($"[rewrite] {rewritten.Role} ally gone after {rewritten.Age:0.0} s");
            Burst(world, ally, expired: true);
            world.RemoveEntity(ally);
        }

        /// <summary>Contact damage an enemy's body deals back to a ramming ally (the same as it deals the player).</summary>
        public static float BodyDamageOf(World world, Entity target)
        {
            if (!ArenaRewriteTuning.AllyTakesContactDamage) return 0f;
            bool boss = world.HasComponent<ArenaBossComponent>(target);
            return world.TryGetComponent<ArenaEnemyComponent>(target, out var enemy) ? ArenaCombatSystem.ContactDamage(enemy.Role, boss) : boss ? 2f : 1f;
        }

        private static void Burst(World world, Entity entity, bool expired)
        {
            Vector2 center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
            float radius = world.TryGetComponent<ArenaVisualComponent>(entity, out var visual) ? visual.BaseSize.X * .5f : 14f;
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaRewriteBurstComponent { Center = center, Radius = radius, Expired = expired, Duration = ArenaRewriteTuning.BurstSeconds });
        }
    }
}
