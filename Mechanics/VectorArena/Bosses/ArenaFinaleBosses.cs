using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.BossParts.Components;
using ECS_Base.Mechanics.BulletPatterns.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hazards.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Bosses
{
    /// <summary>
    /// Builds the three Arcade final bosses (vr2-finale) out of shared pieces: a HealthPool controller (name, bar, recipe,
    /// Codex) with BossParts attached to it (ARCHITECT, FIREWALL), or one body (PRISM QUEEN). Behavior lives in
    /// ArenaFinaleBossSystems; numbers in <see cref="ArenaFinaleTuning"/>.
    /// </summary>
    public static class ArenaFinaleBosses
    {
        /// <summary>Health scale for a final fight: +35% per loop already completed, the secret fight x1.25, BOSS FURY stacks.</summary>
        public static float HealthScale(World world, int loopsCompleted, bool secret) =>
            (1f + ArenaFinaleRules.HealthPerLoop * Math.Max(0, loopsCompleted)) * (secret ? ArenaFinaleRules.SecretHealthScale : 1f)
            * ArenaLoopModifiers.Product(ArenaFinale.Stacks(world), ArenaLoopModifier.BossFury);

        public static Entity Spawn(World world, Rectangle arena, ArenaBossKind kind, int loopsCompleted, bool secret)
        {
            float scale = HealthScale(world, loopsCompleted, secret);
            return kind switch
            {
                ArenaBossKind.Architect => SpawnArchitect(world, arena, loopsCompleted, scale),
                ArenaBossKind.Firewall => SpawnFirewall(world, arena, loopsCompleted, scale),
                _ => SpawnPrismQueen(world, arena, loopsCompleted, scale),
            };
        }

        /// <summary>The boss entity (controller or body) of a final fight; health pool controllers have no body.</summary>
        private static Entity Controller(World world, Rectangle arena, ArenaBossKind kind, Vector2 at, BossPatternRecipe recipe, float delay)
        {
            var definition = ArenaBossArchetypes.Boss(kind);
            var controller = world.CreateEntity();
            world.AddComponent(controller, new PositionComponent(at.X, at.Y));
            world.AddComponent(controller, new VelocityComponent());
            world.AddComponent(controller, new StatsComponent(definition.Health, 1f, 0f, 1f));
            world.AddComponent(controller, new ArenaBossComponent(kind));
            world.AddComponent(controller, new BossPresentationComponent(definition.Name));
            world.AddComponent(controller, new HealthPoolComponent());
            world.AddComponent(controller, new HealthPoolKeepsMaximumComponent());
            world.AddComponent(controller, new SeekTargetComponent(Faction.Player));
            world.AddComponent(controller, new FactionComponent(Faction.Enemy));
            world.AddComponent(controller, ArenaBossSystem.CodexSubject(world, kind, false));
            world.AddComponent(controller, new BossPatternRunnerComponent(recipe, arena, delay));
            return controller;
        }

        /// <summary>One part of a pooled boss: a hittable enemy body riding on its owner.</summary>
        internal static Entity Part(World world, Entity owner, Vector2 offset, float size, float health, Color color, ArenaGlyphType glyph, bool protectedAtStart)
        {
            Vector2 ownerCenter = world.GetComponent<PositionComponent>(owner).Value;
            Vector2 center = ownerCenter + offset;
            var part = world.CreateEntity();
            world.AddComponent(part, new PositionComponent(center.X - size / 2f, center.Y - size / 2f));
            world.AddComponent(part, new VelocityComponent());
            world.AddComponent(part, new ColliderComponent(new Rectangle(0, 0, (int)size, (int)size), ColliderComponent.ColliderType.Dynamic));
            var stats = new StatsComponent(health, 1f, 0f, 1f) { InvulnerableOverride = protectedAtStart };
            world.AddComponent(part, stats);
            world.AddComponent(part, new EnemyComponent());
            world.AddComponent(part, new FactionComponent(Faction.Enemy));
            world.AddComponent(part, new DeathDespawnComponent(1f));
            world.AddComponent(part, new ArenaEnemyComponent(ArenaEnemyRole.Tank, 0f));
            world.AddComponent(part, new ArenaNoExperienceDropComponent());
            world.AddComponent(part, new HealthPoolMemberComponent(owner.Id));
            world.AddComponent(part, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(part, new ArenaVisualComponent(new Vector2(size), color, Color.Black, 3f, glyph));
            world.AddComponent(part, new AttachedPartComponent(owner.Id, offset, 10f));
            return part;
        }

        // ---------------------------------------------------------------- THE ARCHITECT

        public static readonly Vector2 ArchitectAnchor = new(480f, 178f);
        public static readonly Vector2 LeftHandOffset = new(-280f, 40f), RightHandOffset = new(280f, 40f), MidHandOffset = new(0f, 150f);
        /// <summary>Parts start this far above their rest point and rise into place.</summary>
        public const float RiseDrop = 240f;

        private static Entity SpawnArchitect(World world, Rectangle arena, int twist, float scale)
        {
            var color = ArenaBossArchetypes.Boss(ArenaBossKind.Architect).Color;
            Vector2 anchor = new(arena.Center.X, arena.Top + ArchitectAnchor.Y);
            var controller = Controller(world, arena, ArenaBossKind.Architect, anchor, ArenaFinaleRecipes.Architect(twist), 0f);
            var state = new ArenaArchitectComponent { Twist = twist, Rise = 0f };
            Entity Add(ArchitectPart which, Vector2 offset, float size, float health, ArenaGlyphType glyph, Color tint)
            {
                var part = Part(world, controller, offset - new Vector2(0f, RiseDrop), size, health * scale, tint, glyph, true);
                world.AddComponent(part, new ArenaArchitectPartComponent(which));
                return part;
            }
            var core = Add(ArchitectPart.Core, Vector2.Zero, ArenaFinaleTuning.CoreSize, ArenaFinaleTuning.ArchitectCoreHealth, ArenaGlyphType.Octagon, new Color(255, 250, 236));
            var eye = Add(ArchitectPart.Eye, Vector2.Zero, ArenaFinaleTuning.EyeSize, ArenaFinaleTuning.ArchitectEyeHealth, ArenaGlyphType.Hexagon, color);
            var left = Add(ArchitectPart.LeftHand, LeftHandOffset, ArenaFinaleTuning.HandSize, ArenaFinaleTuning.ArchitectHandHealth, ArenaGlyphType.Pentagon, color);
            var right = Add(ArchitectPart.RightHand, RightHandOffset, ArenaFinaleTuning.HandSize, ArenaFinaleTuning.ArchitectHandHealth, ArenaGlyphType.Pentagon, color);
            state.CoreId = core.Id; state.EyeId = eye.Id; state.LeftId = left.Id; state.RightId = right.Id;
            if (twist >= 1)
            {
                var mid = Add(ArchitectPart.MidHand, MidHandOffset, ArenaFinaleTuning.HandSize * .85f, ArenaFinaleTuning.ArchitectHandHealth * .7f, ArenaGlyphType.Pentagon, color);
                state.MidId = mid.Id;
            }
            world.AddComponent(controller, state);
            return controller;
        }

        // ---------------------------------------------------------------- THE FIREWALL

        private static Entity SpawnFirewall(World world, Rectangle arena, int twist, float scale)
        {
            var color = ArenaBossArchetypes.Boss(ArenaBossKind.Firewall).Color;
            Vector2 anchor = new(arena.Left - 20f, arena.Center.Y);
            var controller = Controller(world, arena, ArenaBossKind.Firewall, anchor, ArenaFinaleRecipes.Firewall(twist), .4f);
            var wall = SpawnWall(world, arena, controller, false);
            var state = new ArenaFirewallComponent { Twist = twist, WallId = wall.Id };
            world.AddComponent(controller, state);
            AddSockets(world, controller, wall, scale, twist >= 3);
            AddTurrets(world, wall);
            return controller;
        }

        /// <summary>A code wall entering from the left (or the right for the second wall).</summary>
        internal static Entity SpawnWall(World world, Rectangle arena, Entity controller, bool second)
        {
            var entity = world.CreateEntity();
            int direction = second ? -1 : 1;
            float face = second ? arena.Right - 26f : arena.Left + 26f;
            float limit = arena.Left + ArenaFinaleTuning.WallFirstLimit + (second ? ArenaFinaleTuning.WallPairGap : 0f);
            world.AddComponent(entity, new PositionComponent(face, arena.Center.Y));
            world.AddComponent(entity, new AdvancingWallComponent(0, direction, face, limit, second ? ArenaFinaleTuning.WallSpeed3 : ArenaFinaleTuning.WallSpeed1,
                arena.Top - 40f, arena.Bottom + 40f, ArenaFinaleTuning.WallContactDamage, Faction.Player, ArenaFinaleTuning.WallDepth));
            world.AddComponent(entity, new ArenaFirewallWallComponent { ControllerId = controller.Id, Second = second });
            return entity;
        }

        internal static void AddSockets(World world, Entity controller, Entity wall, float scale, bool thirdEye)
        {
            var color = ArenaBossArchetypes.Boss(ArenaBossKind.Firewall).Color;
            int side = world.GetComponent<AdvancingWallComponent>(wall).Direction;
            float inset = -side * 12f;
            Entity Socket(FirewallSocket kind, float y, float size, float health, ArenaGlyphType glyph)
            {
                var part = Part(world, controller, Vector2.Zero, size, health * scale, kind == FirewallSocket.Mouth ? new Color(255, 196, 92) : color, glyph, false);
                var attach = world.GetComponent<AttachedPartComponent>(part);
                attach.OwnerId = wall.Id; attach.Offset = new Vector2(inset, y); attach.Follow = 0f;
                world.AddComponent(part, attach);
                world.AddComponent(part, new ArenaFirewallSocketComponent(kind, wall.Id));
                return part;
            }
            Socket(FirewallSocket.Eye, -150f, 48f, ArenaFinaleTuning.FirewallEyeHealth, ArenaGlyphType.Hexagon);
            Socket(FirewallSocket.Eye, 150f, 48f, ArenaFinaleTuning.FirewallEyeHealth, ArenaGlyphType.Hexagon);
            Socket(FirewallSocket.Mouth, 0f, 66f, ArenaFinaleTuning.FirewallMouthHealth, ArenaGlyphType.Octagon);
            if (thirdEye) Socket(FirewallSocket.Eye, -225f, 40f, ArenaFinaleTuning.FirewallEyeHealth * .6f, ArenaGlyphType.Hexagon);
        }

        /// <summary>Four small turrets in the wall (not part of the health pool): aimed shots with a wind-up.</summary>
        internal static void AddTurrets(World world, Entity wall)
        {
            int side = world.GetComponent<AdvancingWallComponent>(wall).Direction;
            foreach (float y in new[] { -225f, -75f, 75f, 225f })
            {
                if (TurretAt(world, wall.Id, y)) continue;
                float size = ArenaFinaleTuning.TurretSize;
                var turret = world.CreateEntity();
                Vector2 at = world.GetComponent<PositionComponent>(wall).Value + new Vector2(-side * 6f, y);
                world.AddComponent(turret, new PositionComponent(at.X - size / 2f, at.Y - size / 2f));
                world.AddComponent(turret, new VelocityComponent());
                world.AddComponent(turret, new ColliderComponent(new Rectangle(0, 0, (int)size, (int)size), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(turret, new StatsComponent(ArenaFinaleTuning.TurretHealth, 1f, 0f, 1f));
                world.AddComponent(turret, new EnemyComponent());
                world.AddComponent(turret, new FactionComponent(Faction.Enemy));
                world.AddComponent(turret, new SeekTargetComponent(Faction.Player));
                world.AddComponent(turret, new DeathDespawnComponent(1f));
                world.AddComponent(turret, new ArenaEnemyComponent(ArenaEnemyRole.Tank, 0f));
                world.AddComponent(turret, new ArenaNoExperienceDropComponent());
                world.AddComponent(turret, new DamageFlashOnHitComponent(Color.White, .12f));
                world.AddComponent(turret, new TimedTargetedFireComponent(ArenaFinaleTuning.TurretInterval, 900f, 1f, ArenaFinaleTuning.TurretShotSpeed, Faction.Player));
                world.AddComponent(turret, new AttackWindupComponent(.55f));
                world.AddComponent(turret, new ArenaVisualComponent(new Vector2(size), new Color(255, 150, 96), Color.Black, 2f, ArenaGlyphType.Square));
                world.AddComponent(turret, new AttachedPartComponent(wall.Id, new Vector2(-side * 6f, y), 0f));
                world.AddComponent(turret, new ArenaFirewallSocketComponent(FirewallSocket.Turret, wall.Id));
            }
        }

        private static bool TurretAt(World world, int wallId, float y)
        {
            foreach (var e in world.Query<ArenaFirewallSocketComponent, AttachedPartComponent, StatsComponent>())
            {
                var socket = world.GetComponent<ArenaFirewallSocketComponent>(e);
                if (socket.Socket != FirewallSocket.Turret || socket.WallId != wallId || world.GetComponent<StatsComponent>(e).IsDead) continue;
                if (MathF.Abs(world.GetComponent<AttachedPartComponent>(e).Offset.Y - y) < 1f) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- THE PRISM QUEEN

        private static Entity SpawnPrismQueen(World world, Rectangle arena, int twist, float scale)
        {
            var definition = ArenaBossArchetypes.Boss(ArenaBossKind.PrismQueen);
            var boss = world.CreateEntity();
            Vector2 size = definition.Size;
            world.AddComponent(boss, new PositionComponent(arena.Center.X - size.X / 2f, arena.Top + 60));
            world.AddComponent(boss, new VelocityComponent());
            world.AddComponent(boss, new ColliderComponent(new Rectangle(0, 0, (int)size.X, (int)size.Y), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(boss, new StatsComponent(definition.Health * scale, 1f, 0f, 1f));
            world.AddComponent(boss, new EnemyComponent());
            world.AddComponent(boss, new FactionComponent(Faction.Enemy));
            world.AddComponent(boss, new SeekTargetComponent(Faction.Player));
            world.AddComponent(boss, new DeathDespawnComponent(1f));
            world.AddComponent(boss, new ArenaEnemyComponent(ArenaEnemyRole.Tank, definition.Speed));
            world.AddComponent(boss, new ArenaBossComponent(ArenaBossKind.PrismQueen));
            world.AddComponent(boss, new BossPresentationComponent(definition.Name));
            world.AddComponent(boss, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(boss, new ArenaVisualComponent(size, definition.Color, Color.Black, 3f, definition.Glyph));
            world.AddComponent(boss, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank | ArenaVisualMotionMode.Pulse, bankAngle: .2f, pulseAmount: .05f, pulseFrequency: 2.2f));
            world.AddComponent(boss, new AttackWindupComponent(.6f));
            world.AddComponent(boss, ArenaBossSystem.CodexSubject(world, ArenaBossKind.PrismQueen, false));
            world.AddComponent(boss, new BossPatternRunnerComponent(ArenaFinaleRecipes.PrismQueen(twist), arena, 1.4f));
            world.AddComponent(boss, new ArenaPrismQueenComponent { Twist = twist });
            return boss;
        }

        // ---------------------------------------------------------------- shared

        /// <summary>A tinted enemy shot fired straight from the finale (OVERCLOCK and VOLTAGE HOT SHOTS apply).</summary>
        internal static Entity Shot(World world, Vector2 origin, Vector2 direction, float speed, float lifetime, Color? tint = null, float damage = 1f)
        {
            speed *= ArenaFinale.EnemyShotSpeed(world) * ArenaVoltageRun.Stat(world, ArenaVoltageStats.EnemyShotSpeed, 1f);
            var shot = ArenaWorld.SpawnProjectile(world, origin, direction, false, tint ?? new Color(238, 72, 82), damage, speed, 0, lifetime);
            if (shot != null && tint.HasValue) world.AddComponent(shot, new ArenaShotTintComponent(tint.Value));
            return shot;
        }

        /// <summary>A telegraphed beam (the line shows while it charges, then burns for a moment).</summary>
        internal static Entity Beam(World world, Vector2 start, Vector2 direction, float range, float halfWidth, float charge, int attachTo = 0)
        {
            if (direction.LengthSquared() < .001f) return null;
            direction.Normalize();
            var beam = world.CreateEntity();
            world.AddComponent(beam, new PositionComponent(start.X, start.Y));
            world.AddComponent(beam, new TelegraphedLineHazardComponent(direction, range, halfWidth, 1f, Faction.Player, charge, .24f));
            if (attachTo > 0) world.AddComponent(beam, new ArenaAttachedSourceComponent(attachTo));
            return beam;
        }

        /// <summary>
        /// The final boss is down: every hostile thing left goes (no kill credit, no XP): enemies, their shots, beams,
        /// emitters, the code walls, the wrap and the folding walls. Allies stay.
        /// </summary>
        public static void ClearArena(World world)
        {
            foreach (var e in world.Query<ArenaEnemyComponent>().ToList())
            {
                if (world.TryGetComponent<FactionComponent>(e, out var faction) && faction.Value != Faction.Enemy) continue;
                world.RemoveEntity(e);
            }
            foreach (var e in world.Query<ArenaProjectileComponent>().ToList())
                if (!world.GetComponent<ArenaProjectileComponent>(e).IsPlayerOwned) world.RemoveEntity(e);
            foreach (var e in world.Query<TelegraphedLineHazardComponent>().ToList())
                if (world.GetComponent<TelegraphedLineHazardComponent>(e).TargetFaction == Faction.Player) world.RemoveEntity(e);
            foreach (var e in world.Query<ShockwaveRingComponent>().ToList())
                if (world.GetComponent<ShockwaveRingComponent>(e).TargetFaction == Faction.Player) world.RemoveEntity(e);
            foreach (var e in world.Query<SpiralEmitterComponent>().ToList()) world.RemoveEntity(e);
            foreach (var e in world.Query<AdvancingWallComponent>().ToList()) world.RemoveEntity(e);
            foreach (var e in world.Query<WrapAroundAreaComponent>().ToList()) world.RemoveEntity(e);
            foreach (var e in world.Query<ArenaFinaleBoundsComponent>().ToList()) world.RemoveEntity(e);
            foreach (var e in world.Query<ArenaBossTelegraphComponent>().ToList()) world.RemoveEntity(e);
            foreach (var e in world.Query<ArenaDashTelegraphComponent>().ToList()) world.RemoveEntity(e);
            foreach (var e in world.Query<BossActionRequestComponent>().ToList()) world.RemoveEntity(e);
        }
    }
}
