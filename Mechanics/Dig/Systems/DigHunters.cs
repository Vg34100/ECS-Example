using System;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Noise.Systems;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// threat:new travel danger, the moving part (numbers in DigThreatRules): hunters that hear digging and come
    /// through the tunnels (see <see cref="DigHunterComponent"/>), the noise of a hard landing, and applying the
    /// creature table's damage to a spawned creature. Called from DigCritterSystem.Step before the kinds' own steps
    /// (which skip a hunter while it hunts).
    /// </summary>
    public static class DigHunters
    {
        /// <summary>Optional debug sink (footage bot <c>travel</c> sets it; null in the game and tests).</summary>
        public static Action<string> Log;

        /// <summary>Gives a spawned creature its threat:new row: damage override, sharper ears, the hunter brain.</summary>
        public static void Apply(World world, Entity e, in DigCritterSpawn spawn)
        {
            if (!spawn.Threat) return;
            if (spawn.Damage > 0f && world.TryGetComponent<DigEnemyComponent>(e, out var enemy))
            {
                if (enemy.ContactDamage > 0f || spawn.Kind == DigEnemyKind.Tick) enemy.ContactDamage = spawn.Damage;
                world.AddComponent(e, enemy);
            }
            if (spawn.Damage > 0f && world.TryGetComponent<DigMimicComponent>(e, out var mimic)) { mimic.Bite = spawn.Damage; world.AddComponent(e, mimic); }
            if (spawn.Damage > 0f && world.TryGetComponent<DigFireBatComponent>(e, out var bat)) { bat.Damage = spawn.Damage; world.AddComponent(e, bat); }
            if (world.TryGetComponent<DigWormComponent>(e, out var worm)) { worm.Hearing = DigThreatRules.WormHearing; world.AddComponent(e, worm); }
            if (spawn.Hunter && (spawn.Kind == DigEnemyKind.Grub || spawn.Kind == DigEnemyKind.Mimic))
                world.AddComponent(e, new DigHunterComponent { Hearing = DigThreatRules.HunterHearing, Nav = PixelNavAgent.Create() });
        }

        /// <summary>True while a hunter is busy (its kind's own step leaves it alone).</summary>
        public static bool IsHunting(World world, Entity e) =>
            world.TryGetComponent<DigHunterComponent>(e, out var h) && h.State != DigHunterState.Idle;

        public static void Step(World world, in DigWorldComponent map, DigCritterSystem.Target target, float dt)
        {
            EmitLandingNoise(world, target);
            var grid = new DigSolidGrid(map);
            foreach (var e in world.Query<DigHunterComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var h = world.GetComponent<DigHunterComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var col = world.GetComponent<ColliderComponent>(e).Bounds;
                var b = DigWorldUtils.GetBounds(pos, world.GetComponent<ColliderComponent>(e));
                var c = new Vector2(b.Center.X, b.Center.Y);
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                var rules = PixelNavRules.For(col.Width, col.Height, climbWalls: true, halfWidth: DigThreatRules.HunterWindowHalfWidth, halfHeight: DigThreatRules.HunterWindowHalfHeight, jumpHeight: DigThreatRules.HunterJump);
                if (!h.Nav.IsReady) h.Nav = PixelNavAgent.Create();
                bool sees = target.Exists && Vector2.Distance(c, target.Center) < DigThreatRules.HunterSight;
                bool hears = NoiseEvents.TryHear(world, c, h.Hearing > 0f ? h.Hearing : 1f, out var sound, out _);
                bool hit = enemy.HitFlash > 0f;
                var topLeft = new Point(b.X, b.Y);

                var before = h.State;
                switch (h.State)
                {
                    case DigHunterState.Idle:
                        if (hit || sees) Alert(ref h, target.Center, chase: true);
                        else if (hears) Alert(ref h, sound, chase: false);
                        break;
                    case DigHunterState.Alert:
                        h.Timer -= dt;
                        if (h.Timer <= 0f) { h.State = h.ChaseAfterAlert ? DigHunterState.Chase : DigHunterState.Investigate; h.Timer = 0f; h.Lost = 0f; h.Nav.RepathTimer = 0f; }
                        break;
                    case DigHunterState.Investigate:
                        h.Timer += dt;
                        if (hears) { h.Goal = sound; h.Timer = 0f; }
                        if (sees || hit) { h.State = DigHunterState.Chase; h.Lost = 0f; h.Nav.RepathTimer = 0f; break; }
                        if (h.Nav.RepathTimer <= 0f) PixelNavigation.Repath(grid, ref h.Nav, topLeft, rules, h.Goal, null, 0f, float.MaxValue, DigThreatRules.HunterRepath); // as close as it can get
                        if (h.Timer > DigThreatRules.HunterInvestigateFor || (Vector2.Distance(c, h.Goal) < 10f && !hears)) Calm(world, e, ref h, c);
                        break;
                    case DigHunterState.Chase:
                        if (!target.Exists) { Calm(world, e, ref h, c); break; }
                        if (h.Nav.RepathTimer <= 0f)
                        {
                            bool route = PixelNavigation.Repath(grid, ref h.Nav, topLeft, rules, target.Center, null, 0f, 10f, DigThreatRules.HunterRepath);
                            bool close = route && h.Nav.RouteLength <= DigThreatRules.HunterChaseRoute;
                            h.Lost = close || sees ? 0f : h.Lost + DigThreatRules.HunterRepath;
                        }
                        if (hears) h.Goal = sound;
                        if (h.Lost > DigThreatRules.HunterLoseAfter) { h.State = DigHunterState.Investigate; h.Timer = 0f; h.Goal = hears ? sound : target.Center; }
                        break;
                }

                bool moving = h.State == DigHunterState.Investigate || h.State == DigHunterState.Chase;
                if (moving)
                {
                    float speed = h.State == DigHunterState.Chase ? DigThreatRules.HunterChaseSpeed : DigThreatRules.HunterInvestigateSpeed;
                    var p = new Vector2(b.X, b.Y);
                    PixelNavigation.Follow(grid, ref p, ref h.Nav, rules, speed, DigCritterSystem.Gravity, 170f, dt);
                    pos.Value += p - new Vector2(b.X, b.Y);
                    world.AddComponent(e, pos);
                    h.Facing = DigCritterSystem.RouteFacing(h.Facing, ref h.FacingAnchor, pos.Value.X);
                }
                else h.FacingAnchor = pos.Value.X;
                if (h.State != DigHunterState.Idle) Dress(world, e, h, moving);
                if (Log != null && before != h.State) Log($"{enemy.Kind} {before}->{h.State} at ({c.X:0},{c.Y:0}) goal ({h.Goal.X:0},{h.Goal.Y:0}) route={(h.Nav.HasRoute ? h.Nav.RouteLength + "px" : "none")} miner {(target.Exists ? Vector2.Distance(c, target.Center).ToString("0") : "-")} px away");
                world.AddComponent(e, h);
            }
        }

        private static void Alert(ref DigHunterComponent h, Vector2 goal, bool chase)
        {
            h.State = DigHunterState.Alert;
            h.Timer = DigThreatRules.HunterAlert;
            h.Goal = goal;
            h.ChaseAfterAlert = chase;
        }

        private static void Calm(World world, Entity e, ref DigHunterComponent h, Vector2 at)
        {
            h.State = DigHunterState.Idle;
            h.Timer = 0f;
            if (world.TryGetComponent<DigGrubComponent>(e, out var grub)) { grub.Home = at; grub.Velocity = Vector2.Zero; world.AddComponent(e, grub); } // settles where it stopped
        }

        /// <summary>Keeps the kind's own state in step so its art and tells read right: awake, grounded, and a hop tell that
        /// fills during the alert (the "!" shows when it is about to come).</summary>
        private static void Dress(World world, Entity e, in DigHunterComponent h, bool moving)
        {
            float tell = h.State == DigHunterState.Alert ? Math.Max(0f, h.Timer) / DigThreatRules.HunterAlert * 0.35f : 1f;
            if (world.TryGetComponent<DigGrubComponent>(e, out var grub))
            {
                grub.Awake = true;
                grub.CalmTimer = 0f;
                grub.Grounded = !moving || h.Nav.Supported;
                grub.HopTimer = tell;
                grub.Velocity = Vector2.Zero;
                if (h.Facing != 0) grub.Facing = h.Facing;
                world.AddComponent(e, grub);
            }
            if (world.TryGetComponent<DigMimicComponent>(e, out var mimic))
            {
                if (world.TryGetComponent<DigEnemyComponent>(e, out var enemy))
                {
                    mimic.LastHealth = enemy.Health;
                    enemy.ContactDamage = mimic.Bite > 0f ? mimic.Bite : 1f;
                    world.AddComponent(e, enemy);
                }
                mimic.Awake = true;
                mimic.AwakeTimer = DigReasonsRules.MimicAwakeTime;
                mimic.Grounded = !moving || h.Nav.Supported;
                mimic.HopTimer = tell;
                mimic.Velocity = Vector2.Zero;
                world.AddComponent(e, mimic);
            }
        }

        /// <summary>threat:new only: a hard landing is heard (reach grows with the impact).</summary>
        private static void EmitLandingNoise(World world, DigCritterSystem.Target target)
        {
            if (!target.Exists) return;
            foreach (var e in world.Query<DigThreatComponent>())
            {
                var threat = world.GetComponent<DigThreatComponent>(e);
                if (threat.Mode != DigThreatMode.New) return;
                float impact = world.GetComponent<DigPlayerComponent>(target.Entity).LandImpact;
                if (impact > threat.LastLandImpact + 0.15f && impact >= DigThreatRules.LandingImpactMin)
                    NoiseEvents.Emit(world, new Vector2(target.Center.X, target.Bounds.Bottom), DigThreatRules.LandingNoise * impact, DigReasonsRules.NoiseLife);
                threat.LastLandImpact = impact;
                world.AddComponent(e, threat);
                return;
            }
        }
    }
}
