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
using ECS_Base.Mechanics.VectorArena.Story.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// REWRITE, Vector side: is it on, what can be rewritten, how long it takes, and what rewriting does to
    /// an enemy. The generic halves are <see cref="Conversion.Systems.ChannelSystem"/> (hold to channel),
    /// <see cref="Allegiance"/> (switch sides), <see cref="ConversionRoster"/> (cap) and the shared AI/Combat systems,
    /// which keep running the rewritten unit's recipe for its new side. Per frame: <see cref="ArenaRewriteSystem"/>;
    /// drawing: ArenaRewritePresentationSystem; numbers: <see cref="ArenaRewriteTuning"/>.
    /// </summary>
    public static class ArenaRewrite
    {
        /// <summary>
        /// Story: on from the M1 handover onward (<see cref="StoryRewrite"/>). Arcade and sandbox: always on (approved
        /// 2026-12-12: REWRITE is the verb every ship has; the ships, ArenaShips, add their rules on top).
        /// </summary>
        public static bool IsOn(World world) => ArenaStorySystem.IsInStoryRun(world) ? StoryRewrite.IsOn(world) : true;

        /// <summary>
        /// Rewritten units allowed at once: the Story mission's cap, else <see cref="ArenaRewriteTuning.MaxAllies"/>; the
        /// TETHER holds one more (4 in the Arcade); on the ECHO each living echo takes a slot (never below one).
        /// </summary>
        public static int MaxAllies(World world)
        {
            bool story = ArenaStorySystem.IsInStoryRun(world);
            int cap = story ? StoryRewrite.AllyCap(world) : ArenaRewriteTuning.MaxAllies;
            var ship = ArenaShips.Of(world);
            if (ship == ArenaShip.Tether) cap = story ? cap + 1 : ArenaShipTuning.TetherAllyCap;
            if (ship == ArenaShip.Echo) cap -= EchoSlots(world);
            var pilot = ArenaRoundUpgrades.Player(world); // HIVEMIND evolution (Arcade/sandbox only)
            if (pilot != null && ArenaEvolutionRules.Has(world, pilot, ArenaEvolutionKind.Hivemind)) cap += ArenaEvolutionTuning.HivemindExtraAllies;
            return System.Math.Max(1, cap);
        }

        /// <summary>Slots the ECHO ship's echoes take (one each).</summary>
        public static int EchoSlots(World world) => world.Query<ArenaEchoComponent>().Count();

        /// <summary>How long allies last: <see cref="ArenaRewriteTuning.AllySeconds"/>, longer on the TETHER.</summary>
        public static float AllySeconds(World world) =>
            ArenaRewriteTuning.AllySeconds * (ArenaShips.Is(world, ArenaShip.Tether) ? ArenaShipTuning.TetherAllyLifeMultiplier : 1f) * ArenaRoundUpgrades.AllyLifeScale(world);

        /// <summary>Rewrites only happen over live play (the hooks' gate: no menus, pause, level-up or game over).</summary>
        public static bool IsSuspended(World world) => ArenaHooks.IsSuspended(world);

        /// <summary>
        /// A living, ordinary enemy: not a boss or a boss's body (Divider/brood segments, Chorus fragments, pooled or
        /// shield-linked parts), not Spikes (<see cref="ArenaRewriteTuning.Fit"/>), not a Story carrier, not already
        /// yours. Or a rewritable object (<see cref="RewritableComponent"/>: generic <see cref="ObjectRewrite"/>), or a
        /// Story held shape (neutral until rewritten).
        /// </summary>
        public static bool IsRewritable(World world, Entity entity)
        {
            if (entity == null) return false;
            if (world.HasComponent<RewritableComponent>(entity)) return ObjectRewrite.CanRewrite(world, entity);
            // M11: the real False Mind looks rewritable (prompt, lock-on) and refuses partway (ChannelSystem breaks it).
            if (world.HasComponent<RewriteRejectComponent>(entity))
                return !(world.TryGetComponent<StatsComponent>(entity, out var refusing) && (refusing.IsDead || refusing.Health <= 0f));
            // A boss with a rewrite finish, pinned at 0 (ECHO): the finishing channel. Never before it is pinned.
            if (world.HasComponent<RewriteFinishComponent>(entity)) return RewriteFinish.CanFinish(world, entity);
            // A short split piece of the Divider (the whole piece switches; boss health is the sum of what is left).
            if (world.HasComponent<ArenaWormSegmentComponent>(entity) && world.HasComponent<HealthPoolMemberComponent>(entity))
                return ArenaRewriteDivider.CanRewrite(world, entity);
            if (!world.TryGetComponent<ArenaEnemyComponent>(entity, out var enemy) || enemy.IsResolved) return false;
            if (!world.TryGetComponent<StatsComponent>(entity, out var stats) || stats.IsDead) return false;
            if (ArenaRewriteTuning.Fit(enemy.Role) == ArenaRewriteFit.Excluded) return false;
            if (world.HasComponent<ArenaBossComponent>(entity) || world.HasComponent<ArenaWormSegmentComponent>(entity) ||
                world.HasComponent<ArenaChorusFragmentComponent>(entity) || world.HasComponent<HealthPoolMemberComponent>(entity) ||
                world.HasComponent<ShieldLinkComponent>(entity) || world.HasComponent<ArenaRewrittenComponent>(entity) ||
                world.HasComponent<ArenaStoryCarrierComponent>(entity)) return false;
            if (world.HasComponent<ArenaHeldShapeComponent>(entity)) return true;
            return !world.TryGetComponent<FactionComponent>(entity, out var faction) || faction.Value == Faction.Enemy;
        }

        /// <summary>
        /// What a channel may lock on. A pinned boss in reach comes first, whatever is nearer (ECHO's Seekers crowd it:
        /// the finish must not be stolen by them).
        /// </summary>
        public static IEnumerable<Entity> Candidates(World world, Entity caster)
        {
            if (caster != null && world.TryGetComponent<PositionComponent>(caster, out var position))
            {
                Vector2 self = ArenaWorld.GetCenter(world, caster, position.Value);
                var pinned = world.Query<RewriteFinishComponent, PositionComponent>().Where(e => RewriteFinish.CanFinish(world, e) &&
                    Vector2.Distance(self, ArenaWorld.GetCenter(world, e, world.GetComponent<PositionComponent>(e).Value)) <= ArenaRewriteTuning.Range).ToList();
                if (pinned.Count > 0) return pinned;
                // M14: a throne guard in reach comes next. Guards escort shapes (GuardInFront), so the shape they guard is
                // always the nearer one: without this the guard could never be picked.
                var guards = world.Query<ArenaThroneGuardComponent, PositionComponent>().Where(e => IsRewritable(world, e) &&
                    Vector2.Distance(self, ArenaWorld.GetCenter(world, e, world.GetComponent<PositionComponent>(e).Value)) <= ArenaRewriteTuning.Range).ToList();
                if (guards.Count > 0) return guards;
            }
            return world.Query<ArenaEnemyComponent, PositionComponent>().Concat(world.Query<RewritableComponent, PositionComponent>())
                .Concat(world.Query<RewriteFinishComponent, PositionComponent>()).Concat(world.Query<RewriteRejectComponent, PositionComponent>()).Distinct();
        }
        public static bool IsValidTarget(World world, Entity caster, Entity target) => IsOn(world) && IsRewritable(world, target);

        /// <summary>Channel seconds for this target: longer the healthier it is (<see cref="ArenaRewriteTuning.ChannelSeconds"/>).</summary>
        /// <remarks>
        /// A pinned boss takes its recipe's finish time; an object its own time; a Divider piece a little more per segment.
        /// The TETHER channels everything at <see cref="ArenaShipTuning.TetherChannelMultiplier"/>.
        /// </remarks>
        public static float ChannelSeconds(World world, Entity caster, Entity target)
        {
            float seconds;
            if (world.HasComponent<RewriteRejectComponent>(target)) return ArenaRewriteTuning.MaxSeconds * 4f; // never reached: it refuses first
            if (world.HasComponent<RewriteFinishComponent>(target)) seconds = RewriteFinish.Seconds(world, target, ArenaRewriteTuning.MaxSeconds);
            else if (world.HasComponent<ArenaWormSegmentComponent>(target) && world.HasComponent<HealthPoolMemberComponent>(target)) seconds = ArenaRewriteDivider.ChannelSeconds(world, target);
            else seconds = ObjectRewrite.Seconds(world, target,
                ArenaRewriteTuning.ChannelSeconds(world.TryGetComponent<StatsComponent>(target, out var stats) ? stats.HealthPercentage : 1f));
            seconds *= ArenaRoundUpgrades.ChannelScale(world); // UPLINK
            if (ArenaShips.Is(world, ArenaShip.Halo)) return seconds * ArenaShipTuning.HaloChannelMultiplier; // HALO: REWRITE costs more
            return ArenaShips.Is(world, ArenaShip.Tether) ? seconds * ArenaShipTuning.TetherChannelMultiplier : seconds;
        }

        /// <summary>Living (or just-killed) rewritten units.</summary>
        public static List<Entity> Allies(World world) => world.Query<ArenaRewrittenComponent>().ToList();

        /// <summary>Rewrite slots in use (each Sweeper end takes one: a pair uses two).</summary>
        public static int RewriteCount(World world, Entity converter) => ConversionRoster.Units(world, converter.Id);

        /// <summary>
        /// The enemy the REWRITE prompt points at: the nearest rewritable one within <see cref="ArenaRewriteTuning.Range"/>
        /// of <paramref name="player"/>, over live play, while REWRITE is on and no channel is running (or waiting for
        /// the key to be released). Null when there is nothing to show.
        /// </summary>
        public static Entity PromptTarget(World world, Entity player)
        {
            if (player == null || !IsOn(world) || IsSuspended(world) || GameplayPause.IsActive(world)) return null;
            if (!world.TryGetComponent<ChannelComponent>(player, out var channel) || channel.IsChanneling || channel.AwaitRelease) return null;
            if (!world.TryGetComponent<PositionComponent>(player, out var position)) return null;
            Vector2 self = ArenaWorld.GetCenter(world, player, position.Value);
            Entity nearest = null;
            float best = ArenaRewriteTuning.Range * ArenaRewriteTuning.Range;
            foreach (var enemy in Candidates(world, player).ToList())
            {
                if (!IsRewritable(world, enemy)) continue;
                float distance = Vector2.DistanceSquared(self, ArenaWorld.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value));
                if (distance <= best) { best = distance; nearest = enemy; }
            }
            return nearest;
        }

        /// <summary>
        /// A channel completed: the target (and, for a Sweeper, its partner end) switches to the player's side. When that
        /// would go over <see cref="ArenaRewriteTuning.MaxAllies"/>, the oldest rewrite breaks down first.
        /// </summary>
        public static void Complete(World world, Entity player, Entity target)
        {
            if (!IsRewritable(world, target)) return;
            bool story = ArenaStorySystem.IsInStoryRun(world);
            if (world.HasComponent<RewriteFinishComponent>(target))
            {
                // A pinned boss: the finish lands (the Story mission frees it; no slot, no kill).
                if (RewriteFinish.Finish(world, target))
                {
                    System.Console.WriteLine("[rewrite] boss finish: the channel landed");
                    Burst(world, target, expired: false);
                    if (story) StoryRewrite.NoteRewrite(world, freedCaptive: false);
                    Landed(world, target);
                }
                return;
            }
            if (world.HasComponent<RewritableComponent>(target))
            {
                // An object: it switches sides for good (no slot, no wear) and its effect runs (ArenaObjectRewrites).
                ObjectRewrite.Rewrite(world, player, target, Faction.Enemy, Faction.Player, ArenaObjectRewrites.Apply);
                if (story) StoryRewrite.NoteRewrite(world, freedCaptive: false);
                Landed(world, target);
                return;
            }
            bool captive = world.TryGetComponent<ArenaHeldShapeComponent>(target, out var held) && held.Caged;
            // A captured unit that is a ship (NEEDLE in M6): it joins you, and the ship unlocks.
            if (world.TryGetComponent<ArenaShipUnitComponent>(target, out var shipUnit)) ArenaObjectRewrites.UnlockShip(world, shipUnit.Ship);
            var members = new List<Entity> { target };
            var partner = SweeperPartner(world, target);
            if (partner != null && IsRewritable(world, partner)) members.Add(partner);
            // A Divider piece switches whole: its head takes one slot, the segments ride along free.
            var piece = world.HasComponent<ArenaWormSegmentComponent>(target) ? ArenaRewriteDivider.Piece(world, target) : null;
            if (piece != null) members = piece;
            int slots = piece != null ? 1 : members.Count;

            int cap = MaxAllies(world);
            foreach (var group in ConversionRoster.OverCap(world, player.Id, cap, slots))
            {
                System.Console.WriteLine($"[rewrite] cap {cap}: the oldest rewrite ({group.Count} unit(s)) breaks down");
                foreach (var ally in group) Release(world, ally, "replaced");
            }

            int groupId = ConversionRoster.NextGroup(world);
            foreach (var member in members) Convert(world, player, member, groupId, free: piece != null && member != members[0]);
            if (piece != null) { ArenaRewriteDivider.OnPieceRewritten(world, members); }
            if (story) StoryRewrite.NoteRewrite(world, captive);
            Landed(world, target);
        }

        /// <summary>The "rewritten" beat: a short chime, a tiny freeze, a nudge, and the style bonus.</summary>
        private static void Landed(World world, Entity target = null)
        {
            ArenaJuice.RewriteLanded(world, target); // round-1 juice: thump + a short impact frame on the new ally
            // The target flashes white to cyan (ArenaRewriteSystem); a short chime, a tiny freeze.
            VectorAudioService.PlayRewrite();
            HitStop.Trigger(world, ArenaRewriteTuning.CompleteStop, ArenaRewriteTuning.CompleteStopGap);
            ArenaImpactFeedback.Shake(world, .12f);
            foreach (var entity in world.Query<ArenaStyleChainComponent>().ToList())
            {
                var chain = world.GetComponent<ArenaStyleChainComponent>(entity);
                chain.BonusScore += ArenaRewriteTuning.RewriteScore;
                world.AddComponent(entity, chain);
                break;
            }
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
        internal static void Convert(World world, Entity player, Entity entity, int group, bool free = false)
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
            // Story: siege attackers stop heading for the relay; a held shape (cage, damaged Chaser) is released.
            world.RemoveComponent<ArenaStoryRelayTargetComponent>(entity);
            world.RemoveComponent<StoryRelayAssaultComponent>(entity);
            // A Divider segment leaves the boss: out of its health pool (the bar is the sum of what is left) and its body.
            world.RemoveComponent<HealthPoolMemberComponent>(entity);
            world.RemoveComponent<ArenaWormSegmentComponent>(entity);
            bool caged = world.TryGetComponent<ArenaHeldShapeComponent>(entity, out var held) && held.Caged;
            world.RemoveComponent<ArenaHeldShapeComponent>(entity);
            if (world.TryGetComponent<FactionComponent>(entity, out var heldFaction) && heldFaction.Value == Faction.Neutral)
                world.AddComponent(entity, new FactionComponent(Faction.Enemy)); // so the swap below lands it on your side

            Allegiance.SwitchSides(world, entity, Faction.Enemy, Faction.Player);
            // After the swap (a clash added before it would be swapped to hit the player's side).
            world.AddComponent(entity, new ContactClashComponent(ArenaRewriteTuning.AllyContactDamage, Faction.Enemy, ArenaRewriteTuning.AllyClashInterval));
            world.AddComponent(entity, new TargetableComponent());

            if (world.TryGetComponent<EscortAllyComponent>(entity, out var escort))
            {
                escort.AllyId = player.Id;
                // Story (M2 "guarding the wrong side"): a rewritten Shielder stands between you and the threat and takes shots.
                if (ArenaStorySystem.IsInStoryRun(world) && enemy.Role == ArenaEnemyRole.Shielder) escort.GuardInFront = true;
                world.AddComponent(entity, escort);
            }
            if (world.TryGetComponent<NearbyAllyProtectionComponent>(entity, out var guard))
            {
                guard.Multiplier = ArenaRewriteTuning.ShielderWardMultiplier;
                world.AddComponent(entity, guard);
            }
            if (world.TryGetComponent<LinkedBeamComponent>(entity, out var beam)) { beam.Damage = ArenaRewriteTuning.SweeperAllyBeamDamage; world.AddComponent(entity, beam); }

            var stats = world.GetComponent<StatsComponent>(entity);
            stats.MaxHealth = System.Math.Max(stats.MaxHealth * ArenaRewriteTuning.AllyHealthMultiplier, ArenaRewriteTuning.AllyMinHealth) * ArenaRoundUpgrades.AllyHealthScale(world);
            stats.Health = stats.MaxHealth;
            stats.IsDead = false;
            stats.IsInvulnerable = false;
            stats.InvulnerableOverride = false; // a held shape was unhurtable until now
            world.AddComponent(entity, stats);
            world.AddComponent(entity, HealthDecayComponent.Over(stats.MaxHealth, AllySeconds(world)));
            world.AddComponent(entity, new InvulnerabilityOnHitComponent(ArenaRewriteTuning.AllyHitInvulnerable));
            // Enemies only turn on it when it hunts them or comes close; otherwise they keep coming for you.
            world.AddComponent(entity, new SecondaryTargetComponent(ArenaRewriteTuning.AllyNoticeRange));
            world.AddComponent(entity, new BeamDamageTakenComponent(ArenaRewriteTuning.AllyBeamDamageTaken));

            // The completion flash starts white (ArenaRewriteSystem walks it to cyan, then to the dark ally core).
            if (world.TryGetComponent<ArenaVisualComponent>(entity, out visual)) { visual.FillColor = Color.White; world.AddComponent(entity, visual); }
            world.AddComponent(entity, new ConvertedComponent(player.Id, group, free));
            world.AddComponent(entity, new ArenaRewrittenComponent(enemy.Role, color));
            Burst(world, entity, expired: false);
            if (caged && world.TryGetComponent<ArenaVisualComponent>(entity, out var body))
            {
                // The cage's bars fly apart (the same shatter as a lost ally, in the cage's colour).
                var shatter = world.CreateEntity();
                Vector2 cageSize = new Vector2(ArenaRewriteTuning.CageSize(body.BaseSize));
                world.AddComponent(shatter, new ArenaRewriteBurstComponent
                {
                    Center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value), Radius = cageSize.X * .5f,
                    Expired = true, Duration = ArenaRewriteTuning.ShatterSeconds, Glyph = ArenaGlyphType.Square, Size = cageSize * .72f, Tint = held.CageColor
                });
            }
        }

        /// <summary>
        /// An ally breaking down (worn out, killed, replaced, or REWRITE switched off): its outline shatters, and it is
        /// gone. No kill credit. <paramref name="reason"/> is for the log only.
        /// </summary>
        internal static void Release(World world, Entity ally, string reason = "gone", bool quiet = false)
        {
            if (!world.GetEntities().Contains(ally)) return;
            if (world.TryGetComponent<ArenaRewrittenComponent>(ally, out var rewritten))
                System.Console.WriteLine($"[rewrite] {rewritten.Role} ally {reason} after {rewritten.Age:0.0} s");
            if (reason == "killed" || reason == "covered") StoryMedalTracker.NoteAllyLost(world); // KEEP medal
            if (reason == "killed" && ArenaStorySystem.IsInStoryRun(world)) Story.StorySecrets.NoteAllyKilled(world); // route map: DARK SECTOR
            Burst(world, ally, expired: true);
            if (!quiet) VectorAudioService.PlayRewriteShatter();
            world.RemoveEntity(ally);
        }

        /// <summary>Contact damage an enemy's body deals back to a ramming ally (the same as it deals the player).</summary>
        public static float BodyDamageOf(World world, Entity target)
        {
            if (!ArenaRewriteTuning.AllyTakesContactDamage) return 0f;
            bool boss = world.HasComponent<ArenaBossComponent>(target);
            float body = world.TryGetComponent<ArenaEnemyComponent>(target, out var enemy) ? ArenaCombatSystem.ContactDamage(enemy.Role, boss) : boss ? 2f : 1f;
            return body * ArenaRewriteTuning.AllyBodyDamageTaken;
        }

        private static void Burst(World world, Entity entity, bool expired)
        {
            Vector2 center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
            float radius = world.TryGetComponent<ArenaVisualComponent>(entity, out var visual) ? visual.BaseSize.X * .5f : 14f;
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaRewriteBurstComponent
            {
                Center = center, Radius = radius, Expired = expired,
                Duration = expired ? ArenaRewriteTuning.ShatterSeconds : ArenaRewriteTuning.BurstSeconds,
                Glyph = visual.Glyph, Size = visual.DisplaySize == Vector2.Zero ? visual.BaseSize : visual.DisplaySize, Rotation = visual.Rotation
            });
        }
    }
}
