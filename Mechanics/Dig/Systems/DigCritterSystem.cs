using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Noise.Systems;
using ECS_Base.Mechanics.PixelTerrain.Components;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// The reasons-to-dig enemies, each with a job (numbers in DigReasonsRules):
    /// TOPSOIL ore grub (guards a pocket: digging near it wakes it, it hop-lunges while you stay near its home),
    /// pilferer (steals a share of carried gold and runs; kill it to get the gold back, or it digs out with it),
    /// drop tick (clings to a ceiling, drops on a miner passing under, then hops after them);
    /// CAVERNS ore mimic (looks like a vein, bites when touched or hit, pays gold), spitter (keeps its distance, lobs
    /// globs in an arc), mole (tunnels to the rock over a miner and hollows it, so the slab under it falls);
    /// DEEP fire bat (stalks, flares up, dives in a line, burns for 2), listener worm (still until it hears digging:
    /// drill loud, pickaxe quiet, bombs very loud), magma slug (leaves burning slime). Also glob flight, slime spots and
    /// the ore pockets' recount. Contact damage, hit flash and death stay in DigEnemySystem / DigCombat.
    /// </summary>
    public class DigCritterSystem
    {
        public const float Gravity = 260f;
        private readonly StatsSystem _stats;

        public DigCritterSystem(StatsSystem stats) { _stats = stats; }

        /// <summary>The player as the critters see them.</summary>
        public struct Target
        {
            public Entity Entity;
            public Rectangle Bounds;
            public Vector2 Center;
            public bool Digging;
            public bool Exists => Entity != null;
        }

        public void Update(World world, float deltaTime)
        {
            if (DigFlowSystem.BlocksGameplay(world) || deltaTime <= 0f) return;
            if (DigFeedbackUtils.IsHitStopActive(world)) return;
            if (!DigWorldUtils.TryGetWorld(world, out var mapEntity, out var map)) return;
            if (DigWorldUtils.TryGetRun(world, out _, out var run) && run.Ended) return;
            if (Playtest.DigFootageHold.IsHeld(world)) return; // footage lineup: creatures stand still
            Step(world, ref map, deltaTime, _stats, out bool carved);
            if (carved) world.AddComponent(mapEntity, map);
        }

        public static Target FindTarget(World world)
        {
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(e, out var st) && (st.IsDead || st.Health <= 0f)) break;
                var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                return new Target { Entity = e, Bounds = b, Center = new Vector2(b.Center.X, b.Center.Y), Digging = world.GetComponent<DigPlayerComponent>(e).DigActiveTimer > 0f };
            }
            return default;
        }

        /// <summary>One frame of every critter (public for tests).</summary>
        public static void Step(World world, ref DigWorldComponent map, float dt, StatsSystem stats, out bool carved)
        {
            carved = false;
            var target = FindTarget(world);
            DigHunters.Step(world, map, target, dt); // threat:new hunters (the kinds' own steps skip them while they hunt)
            StepGrubs(world, map, target, dt);
            StepThieves(world, map, target, dt);
            StepTicks(world, map, target, dt);
            StepMimics(world, map, target, dt, stats);
            StepSpitters(world, map, target, dt);
            StepGlobs(world, map, target, dt, stats);
            carved |= StepMoles(world, ref map, target, dt);
            StepFireBats(world, map, target, dt, stats);
            carved |= StepWorms(world, ref map, target, dt);
            StepSlugs(world, map, target, dt);
            StepHazards(world, target, dt, stats);
            StepPockets(world, map, dt);
        }

        // ---------------- helpers ----------------

        private static Rectangle Bounds(World world, Entity e) => DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
        private static Vector2 Center(Rectangle b) => new Vector2(b.Center.X, b.Center.Y);

        private static bool Hit(World world, Entity e, ref float lastHealth)
        {
            var enemy = world.GetComponent<DigEnemyComponent>(e);
            bool hit = enemy.Health < lastHealth - 0.001f;
            lastHealth = enemy.Health;
            return hit;
        }

        /// <summary>A small body with gravity on the pixel grid: steps up 2 px, stops at walls. Returns grounded.</summary>
        public static bool MoveBody(in DigWorldComponent map, ref Vector2 position, Rectangle collider, ref Vector2 velocity, ref Vector2 remainder, float gravity, float dt, out bool hitWall)
        {
            hitWall = false;
            velocity.Y = Math.Min(velocity.Y + gravity * dt, 170f);
            remainder += velocity * dt;
            int mx = (int)remainder.X, my = (int)remainder.Y;
            remainder.X -= mx;
            remainder.Y -= my;
            Rectangle At(Vector2 p) => new Rectangle((int)p.X + collider.X, (int)p.Y + collider.Y, collider.Width, collider.Height);
            while (mx != 0)
            {
                int s = Math.Sign(mx);
                var next = position + new Vector2(s, 0);
                if (DigWorldUtils.CollidesWithTerrain(map, At(next)))
                {
                    bool stepped = false;
                    for (int up = 1; up <= 2 && !stepped; up++)
                        if (!DigWorldUtils.CollidesWithTerrain(map, At(next - new Vector2(0, up)))) { next.Y -= up; stepped = true; }
                    if (!stepped) { hitWall = true; velocity.X = 0f; remainder.X = 0f; break; }
                }
                position = next;
                mx -= s;
            }
            bool grounded = false;
            while (my != 0)
            {
                int s = Math.Sign(my);
                var next = position + new Vector2(0, s);
                if (DigWorldUtils.CollidesWithTerrain(map, At(next)))
                {
                    if (s > 0) grounded = true;
                    velocity.Y = 0f;
                    remainder.Y = 0f;
                    break;
                }
                position = next;
                my -= s;
            }
            if (!grounded) grounded = DigWorldUtils.CollidesWithTerrain(map, At(position + new Vector2(0, 1)));
            return grounded;
        }

        /// <summary>Sideways speed for a hop of <paramref name="up"/> px/s that lands about <paramref name="across"/> px over
        /// (on the miner, not past them: overshooting made hoppers bounce back and forth over the miner), capped.</summary>
        public static float LungeSpeed(float across, float up, float max)
        {
            float airtime = 2f * MathF.Abs(up) / Gravity;
            return Math.Min(max, across / Math.Max(0.1f, airtime));
        }

        private static void Hurt(World world, StatsSystem stats, Target target, float damage, string cause, Vector2 from)
        {
            if (!target.Exists || stats == null) return;
            float dealt = DigCombat.HurtPlayer(world, stats, target.Entity, damage, cause);
            if (dealt <= 0f) return;
            var away = target.Center - from;
            if (away.LengthSquared() > 0.001f) world.AddComponent(target.Entity, new KnockbackComponent(Vector2.Normalize(away) * 7f, 10f));
        }

        // ---------------- TOPSOIL ----------------

        private static void StepGrubs(World world, in DigWorldComponent map, Target target, float dt)
        {
            foreach (var e in world.Query<DigGrubComponent, PositionComponent, ColliderComponent>().ToList())
            {
                if (DigHunters.IsHunting(world, e)) continue;
                var grub = world.GetComponent<DigGrubComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var col = world.GetComponent<ColliderComponent>(e).Bounds;
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                var c = Center(Bounds(world, e));
                float d = target.Exists ? Vector2.Distance(c, target.Center) : float.MaxValue;
                bool provoked = enemy.HitFlash > 0f || (target.Exists && (d < DigReasonsRules.GrubWakeRadius || (target.Digging && d < DigReasonsRules.GrubDigWakeRadius)));
                if (!grub.Awake && provoked)
                {
                    grub.Awake = true;
                    grub.HopTimer = 0.25f;
                    grub.CalmTimer = 0f;
                    DigFeedbackUtils.EmitDust(world, c, new Color(200, 170, 110), 3);
                }
                if (grub.Awake)
                {
                    bool away = !target.Exists || Vector2.Distance(target.Center, grub.Home) > DigReasonsRules.GrubLeash;
                    grub.CalmTimer = away ? grub.CalmTimer + dt : 0f;
                    if (grub.CalmTimer > 2.5f && Vector2.Distance(c, grub.Home) < 8f) grub.Awake = false;
                    grub.HopTimer -= dt;
                    if (grub.Grounded && grub.HopTimer <= 0f)
                    {
                        var goal = away ? grub.Home : target.Center;
                        float dx = goal.X - c.X;
                        // Right under / over the goal it hops straight up and keeps its facing (no flip on the spot).
                        int side = MathF.Abs(dx) > DigCritterAiRules.HopFacingDeadzone ? Math.Sign(dx) : 0;
                        if (side != 0) grub.Facing = side;
                        float up = away ? -55f : -90f;
                        grub.Velocity = new Vector2(side * LungeSpeed(MathF.Abs(dx), up, 48f), up);
                        grub.HopTimer = DigReasonsRules.GrubHopInterval;
                    }
                }
                if (grub.Grounded && grub.Velocity.Y >= 0f) grub.Velocity.X *= MathF.Max(0f, 1f - dt * 10f);
                grub.Grounded = MoveBody(map, ref pos.Value, col, ref grub.Velocity, ref grub.Remainder, Gravity, dt, out _);
                world.AddComponent(e, pos);
                world.AddComponent(e, grub);
            }
        }

        /// <summary>Pilferer route rules: its 6x7 body, climbs tunnel walls, leaps up into shafts (PixelNavField).</summary>
        public static PixelNavRules ThiefNav => PixelNavRules.For(6, 7, climbWalls: true, halfWidth: 168, halfHeight: 120, jumpHeight: (int)DigReasonsRules.ThiefJump);

        /// <summary>How the pilferer expects the miner to move when it picks an escape: a walker their size (no wall climbing).</summary>
        public static PixelNavRules MinerNav(Rectangle miner) => PixelNavRules.For(miner.Width, miner.Height, climbWalls: false, halfWidth: 168, halfHeight: 120);

        /// <summary>Optional debug sink for pilferer decisions (footage bot <c>thief</c> sets it; null in the game and tests).</summary>
        public static Action<string> ThiefLog;

        private static void StepThieves(World world, in DigWorldComponent map, Target target, float dt)
        {
            List<Entity> escaped = null;
            var grid = new DigSolidGrid(map);
            var rules = ThiefNav;
            foreach (var e in world.Query<DigThiefComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var thief = world.GetComponent<DigThiefComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var col = world.GetComponent<ColliderComponent>(e);
                var b = Bounds(world, e);
                var c = Center(b);
                int gold = target.Exists ? world.GetComponent<DigPlayerComponent>(target.Entity).Gold : 0;
                var d = target.Exists ? target.Center - c : new Vector2(9999f, 0f);
                if (!thief.Nav.IsReady) thief.Nav = PixelNavAgent.Create();
                var topLeft = new Point(b.X, b.Y);
                var state = thief.State;
                switch (thief.State)
                {
                    case DigThiefState.Wander:
                        thief.Walk.Speed = 11f;
                        // Notices a miner with gold that it has a short route to (not just one on the same floor).
                        if (gold > 0 && d.Length() < DigReasonsRules.ThiefNoticeRadius)
                        {
                            thief.Nav.RepathTimer -= dt;
                            if (thief.Nav.RepathTimer <= 0f)
                            {
                                bool route = PixelNavigation.Repath(grid, ref thief.Nav, topLeft, rules, target.Center, null, 0f, 8f, DigReasonsRules.ThiefRepath);
                                if (route && thief.Nav.RouteLength <= DigReasonsRules.ThiefNoticeRoute) { thief.State = DigThiefState.Chase; thief.NoRoute = 0f; }
                            }
                        }
                        break;
                    case DigThiefState.Chase:
                    {
                        if (gold <= 0) { thief.State = DigThiefState.Wander; break; }
                        if (thief.Nav.RepathTimer <= 0f)
                        {
                            bool route = PixelNavigation.Repath(grid, ref thief.Nav, topLeft, rules, target.Center, null, 0f, 8f, DigReasonsRules.ThiefRepath);
                            thief.NoRoute = route ? 0f : thief.NoRoute + DigReasonsRules.ThiefRepath;
                            if (route && thief.Nav.RouteLength > DigReasonsRules.ThiefChaseRoute) thief.NoRoute += DigReasonsRules.ThiefRepath;
                        }
                        if (thief.NoRoute >= DigReasonsRules.ThiefLoseRoute) { thief.State = DigThiefState.Wander; break; }
                        var touch = target.Bounds; touch.Inflate(2, 2);
                        if (touch.Intersects(b))
                        {
                            var player = world.GetComponent<DigPlayerComponent>(target.Entity);
                            int take = Steal(ref player, ref thief);
                            world.AddComponent(target.Entity, player);
                            if (take > 0)
                            {
                                DigFeedbackUtils.Announce(world, $"A PILFERER TOOK {take} GOLD  -  CATCH IT");
                                DigClaritySystem.Popup(world, target.Center + new Vector2(0f, -8f), -take, DigPopupKind.Loss);
                                DigFeedbackUtils.TriggerOrePop(world, target.Center, new Color(255, 210, 90), Math.Min(20, take));
                            }
                            thief.State = DigThiefState.Flee;
                            thief.FleeTimer = 0f;
                            thief.Cornered = 0f;
                            thief.Nav.RepathTimer = 0f;
                        }
                        break;
                    }
                    case DigThiefState.Flee:
                    {
                        thief.FleeTimer += dt;
                        if (thief.Nav.RepathTimer <= 0f)
                        {
                            // Route round the miner, not through them (the circle shrinks when it is already that close).
                            float avoid = Math.Min(DigReasonsRules.ThiefAvoidRadius, d.Length() - 4f);
                            // The escape it picks is where it gets well before the miner (who walks and cannot scale a shaft wall).
                            bool route = target.Exists && PixelNavigation.Repath(grid, ref thief.Nav, topLeft, rules, null, target.Center, avoid, 0f, DigReasonsRules.ThiefRepath,
                                MinerNav(target.Bounds), new Point(target.Bounds.X, target.Bounds.Y), (int)DigReasonsRules.ThiefMinerReach);
                            thief.Cornered = route ? 0f : thief.Cornered + DigReasonsRules.ThiefRepath;
                        }
                        bool far = d.Length() > 110f;
                        if ((thief.FleeTimer > DigReasonsRules.ThiefEscapeAfter && far) || thief.Cornered >= DigReasonsRules.ThiefCorneredDigOut) (escaped ??= new List<Entity>()).Add(e);
                        break;
                    }
                }

                if (thief.State == DigThiefState.Wander)
                {
                    // Pacing: the old floor walk (turns at walls and ledges).
                    DigEnemySystem.StepCrawler(map, ref thief.Walk, ref pos, col, null, dt);
                    thief.FacingAnchor = pos.Value.X;
                }
                else
                {
                    float speed = thief.State == DigThiefState.Flee ? DigReasonsRules.ThiefFleeSpeed : DigReasonsRules.ThiefSpeed;
                    if (!thief.Nav.Supported || IsClimbing(grid, topLeft, rules)) speed *= thief.Nav.Supported ? DigReasonsRules.ThiefClimbSpeedShare : 1f;
                    var p = new Vector2(b.X, b.Y);
                    float beforeX = p.X;
                    PixelNavigation.Follow(grid, ref p, ref thief.Nav, rules, speed, Gravity, 170f, dt);
                    pos.Value += p - new Vector2(b.X, b.Y);
                    thief.Walk.Direction = RouteFacing(thief.Walk.Direction, ref thief.FacingAnchor, pos.Value.X);
                }
                if (ThiefLog != null && (state != thief.State || ((int)(thief.FleeTimer * 2f) != (int)((thief.FleeTimer - dt) * 2f) && thief.State == DigThiefState.Flee)))
                    ThiefLog($"{state}->{thief.State} at ({c.X:0},{c.Y:0}) route={(thief.Nav.HasRoute ? thief.Nav.RouteLength + "px" : "none")} supported={thief.Nav.Supported} cornered={thief.Cornered:0.0}");
                world.AddComponent(e, pos);
                world.AddComponent(e, thief);
            }
            if (escaped == null) return;
            foreach (var e in escaped)
            {
                var thief = world.GetComponent<DigThiefComponent>(e);
                var c = Center(Bounds(world, e));
                DigFeedbackUtils.TriggerCollapseDust(world, c, 4);
                if (thief.Stolen > 0) DigFeedbackUtils.Announce(world, $"THE PILFERER GOT AWAY WITH {thief.Stolen} GOLD");
                ThiefLog?.Invoke($"dug out at ({c.X:0},{c.Y:0}) with {thief.Stolen} gold after {thief.FleeTimer:0.0}s (cornered {thief.Cornered:0.0}s)");
                world.RemoveEntity(e);
            }
        }

        /// <summary>The way a route follower faces: it keeps its facing while it moves that way (the anchor follows it) and
        /// turns only after going <see cref="DigCritterAiRules.RouteTurnDistance"/> px back (public for tests).</summary>
        public static int RouteFacing(int facing, ref float anchor, float x)
        {
            if (facing == 0) facing = 1;
            if ((x - anchor) * facing > 0f) { anchor = x; return facing; }
            if (MathF.Abs(x - anchor) >= DigCritterAiRules.RouteTurnDistance) { anchor = x; return -facing; }
            return facing;
        }

        /// <summary>Nothing under the body but a wall beside it: climbing (slower).</summary>
        private static bool IsClimbing(in DigSolidGrid grid, Point at, in PixelNavRules rules) =>
            !PixelNavigation.Overlaps(grid, at.X, at.Y + rules.BodyHeight, rules.BodyWidth, 1);

        /// <summary>Takes the pilferer's share of carried gold (public for tests).</summary>
        public static int Steal(ref DigPlayerComponent player, ref DigThiefComponent thief)
        {
            if (player.Gold <= 0) return 0;
            int take = Math.Min(player.Gold, (int)(player.Gold * DigReasonsRules.ThiefTakeShare) + DigReasonsRules.ThiefTakeFlat);
            player.Gold -= take;
            thief.Stolen += take;
            return take;
        }

        private static void StepTicks(World world, in DigWorldComponent map, Target target, float dt)
        {
            foreach (var e in world.Query<DigTickComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var tick = world.GetComponent<DigTickComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var col = world.GetComponent<ColliderComponent>(e).Bounds;
                var c = Center(Bounds(world, e));
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                if (!tick.Dropped)
                {
                    if (enemy.HitFlash > 0f || ShouldDrop(c, target)) { tick.Dropped = true; tick.HopTimer = 0.5f; }
                    else { world.AddComponent(e, tick); continue; }
                }
                tick.HopTimer -= dt;
                if (tick.Grounded && tick.HopTimer <= 0f && target.Exists && Vector2.Distance(target.Center, c) < 140f)
                {
                    float dx = target.Center.X - c.X;
                    int side = MathF.Abs(dx) > DigCritterAiRules.HopFacingDeadzone ? Math.Sign(dx) : 0;
                    if (side != 0) tick.Facing = side;
                    tick.Velocity = new Vector2(side * LungeSpeed(MathF.Abs(dx), -78f, 36f), -78f);
                    tick.HopTimer = DigReasonsRules.TickHopInterval;
                }
                if (tick.Grounded && tick.Velocity.Y >= 0f) tick.Velocity.X *= MathF.Max(0f, 1f - dt * 10f);
                tick.Grounded = MoveBody(map, ref pos.Value, col, ref tick.Velocity, ref tick.Remainder, Gravity, dt, out _);
                world.AddComponent(e, pos);
                world.AddComponent(e, tick);
            }
        }

        /// <summary>A clinging tick lets go when the miner is under it (public for tests).</summary>
        public static bool ShouldDrop(Vector2 tick, Target target)
        {
            if (!target.Exists) return false;
            float dx = MathF.Abs(target.Center.X - tick.X), dy = target.Center.Y - tick.Y;
            return dx < DigReasonsRules.TickDropRange && dy > 0f && dy < DigReasonsRules.TickDropDepth;
        }

        // ---------------- CAVERNS ----------------

        private static void StepMimics(World world, in DigWorldComponent map, Target target, float dt, StatsSystem stats)
        {
            foreach (var e in world.Query<DigMimicComponent, PositionComponent, ColliderComponent>().ToList())
            {
                if (DigHunters.IsHunting(world, e)) continue;
                var mimic = world.GetComponent<DigMimicComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var col = world.GetComponent<ColliderComponent>(e).Bounds;
                var c = Center(Bounds(world, e));
                float d = target.Exists ? Vector2.Distance(target.Center, c) : float.MaxValue;
                bool hit = Hit(world, e, ref mimic.LastHealth);
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                if (!mimic.Awake && (hit || d < DigReasonsRules.MimicWakeRadius))
                {
                    mimic.Awake = true;
                    mimic.AwakeTimer = DigReasonsRules.MimicAwakeTime;
                    mimic.HopTimer = 0.35f;
                    float bite = mimic.Bite > 0f ? mimic.Bite : 1f;
                    enemy.ContactDamage = bite;
                    world.AddComponent(e, enemy);
                    if (d < 14f) Hurt(world, stats, target, bite, "an ore mimic", c); // the bite
                    DigFeedbackUtils.EmitSparks(world, c, -Vector2.UnitY, 6, new Color(255, 214, 96), MathF.PI);
                }
                if (mimic.Awake)
                {
                    mimic.AwakeTimer = d < 40f ? DigReasonsRules.MimicAwakeTime : mimic.AwakeTimer - dt;
                    mimic.HopTimer -= dt;
                    if (mimic.Grounded && mimic.HopTimer <= 0f && target.Exists)
                    {
                        float dx = target.Center.X - c.X;
                        mimic.Velocity = new Vector2((MathF.Abs(dx) > DigCritterAiRules.HopFacingDeadzone ? Math.Sign(dx) : 0) * LungeSpeed(MathF.Abs(dx), -82f, 42f), -82f);
                        mimic.HopTimer = 0.75f;
                    }
                    if (mimic.AwakeTimer <= 0f)
                    {
                        mimic.Awake = false;
                        enemy.ContactDamage = 0f;
                        world.AddComponent(e, enemy);
                    }
                }
                if (mimic.Grounded && mimic.Velocity.Y >= 0f) mimic.Velocity.X *= MathF.Max(0f, 1f - dt * 10f);
                mimic.Grounded = MoveBody(map, ref pos.Value, col, ref mimic.Velocity, ref mimic.Remainder, Gravity, dt, out _);
                world.AddComponent(e, pos);
                world.AddComponent(e, mimic);
            }
        }

        private static void StepSpitters(World world, in DigWorldComponent map, Target target, float dt)
        {
            foreach (var e in world.Query<DigSpitterComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var spitter = world.GetComponent<DigSpitterComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var col = world.GetComponent<ColliderComponent>(e);
                var b = Bounds(world, e);
                var c = Center(b);
                var d = target.Exists ? target.Center - c : new Vector2(9999f, 0f);
                float dist = d.Length();
                // Keep range: back off when close, close in when far (on the same level), else hold facing the miner and shoot.
                // Each choice holds a while and only ends past a dead band; a ledge or wall stops it (cornered: it stands and spits).
                spitter.ModeTimer = Math.Max(0f, spitter.ModeTimer - dt);
                int mode = SpitterMode(spitter.Mode, dist, d.Y, target.Exists);
                if (mode != spitter.Mode && spitter.ModeTimer <= 0f) { spitter.Mode = mode; spitter.ModeTimer = DigCritterAiRules.SpitterCommit; }
                int toward = MathF.Abs(d.X) > DigCritterAiRules.CrawlerChaseDeadzone ? Math.Sign(d.X) : 0;
                float speed = spitter.Walk.Speed;
                // Backed into a ledge or wall on this side of the miner: it turns to face them and stands (until they cross over).
                bool cornered = spitter.Mode == -1 && toward != 0 && spitter.CorneredSide == toward;
                if (spitter.Mode != -1) spitter.CorneredSide = 0;
                bool hold = spitter.Mode == 0 || cornered;
                if (!hold && spitter.Mode == -1 && toward != 0) spitter.Walk.Direction = -toward;
                else if (!hold && spitter.Mode == 1 && toward != 0) spitter.Walk.Direction = toward;
                else if (hold && toward != 0 && toward != spitter.Walk.Direction && spitter.Walk.TurnLock <= 0f) { spitter.Walk.Direction = toward; spitter.Walk.TurnLock = DigCritterAiRules.CrawlerTurnCommit; }
                if (hold || spitter.Windup > 0f) spitter.Walk.Speed = 0f;
                bool edge = DigEnemySystem.StepCrawler(map, ref spitter.Walk, ref pos, col, null, dt, turnAtEdges: false);
                if (edge && spitter.Mode == -1 && !hold) spitter.CorneredSide = toward;
                spitter.Walk.Speed = speed;

                spitter.ShotTimer -= dt;
                if (spitter.Windup > 0f)
                {
                    spitter.Windup -= dt;
                    if (spitter.Windup <= 0f && target.Exists)
                    {
                        var mouth = new Vector2(c.X, b.Top);
                        float time = Math.Clamp(dist / 85f, 0.55f, 1.3f);
                        DigCritterFactory.SpawnGlob(world, mouth, PixelProjectileComponent.LobVelocity(mouth, target.Center, DigReasonsRules.GlobGravity, time));
                        DigFeedbackUtils.EmitSparks(world, mouth, new Vector2(-Math.Sign(d.X), 1f), 4, new Color(170, 255, 110));
                    }
                }
                else if (spitter.ShotTimer <= 0f && target.Exists && dist < 170f && dist > 24f)
                {
                    spitter.Windup = 0.4f; // the tell: it rears up (art) before it spits
                    spitter.ShotTimer = DigReasonsRules.SpitterInterval;
                }
                world.AddComponent(e, pos);
                world.AddComponent(e, spitter);
            }
        }

        /// <summary>The spitter's range choice with a dead band: -1 back off, 1 close in, 0 hold (public for tests).</summary>
        public static int SpitterMode(int current, float dist, float dy, bool hasTarget)
        {
            if (!hasTarget) return 0;
            float band = DigCritterAiRules.SpitterRangeBand;
            if (dist < DigReasonsRules.SpitterMinRange || (current == -1 && dist < DigReasonsRules.SpitterMinRange + band)) return -1;
            bool reachable = dist < 200f && MathF.Abs(dy) < 40f;
            if (reachable && (dist > DigReasonsRules.SpitterMaxRange || (current == 1 && dist > DigReasonsRules.SpitterMaxRange - band))) return 1;
            return 0;
        }

        private static void StepGlobs(World world, in DigWorldComponent map, Target target, float dt, StatsSystem stats)
        {
            var grid = new DigSolidGrid(map);
            List<Entity> done = null;
            foreach (var e in world.Query<PixelProjectileComponent, DigGlobComponent>().ToList())
            {
                var p = world.GetComponent<PixelProjectileComponent>(e);
                bool ended = PixelProjectiles.Step(ref p, grid, dt, out var hit);
                if (target.Exists && p.Bounds.Intersects(target.Bounds))
                {
                    Hurt(world, stats, target, world.GetComponent<DigGlobComponent>(e).Damage, "a spitter's glob", p.Position - p.Velocity * 0.02f);
                    ended = true;
                }
                if (ended)
                {
                    DigFeedbackUtils.EmitSparks(world, p.Position, -Vector2.UnitY, 5, new Color(150, 240, 90), MathF.PI * 0.8f);
                    (done ??= new List<Entity>()).Add(e);
                }
                else world.AddComponent(e, p);
            }
            if (done != null) foreach (var e in done) world.RemoveEntity(e);
        }

        /// <summary>Open cave (not a narrow tunnel): no rock within DigReasonsRules.BurrowAirReach px. Rock dwellers do not move their centre there.</summary>
        public static bool IsOpenAir(in DigWorldComponent map, int cx, int cy)
        {
            int r = DigReasonsRules.BurrowAirReach;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if (DigWorldUtils.IsSolid(map, x, y)) return false;
            return true;
        }

        /// <summary>Inside the rock or its own narrow tunnel: no open cave within 6 px on any side (the body is out of sight).</summary>
        public static bool IsInRock(in DigWorldComponent map, int cx, int cy)
        {
            const int d = 6;
            return !IsOpenAir(map, cx, cy) && !IsOpenAir(map, cx + d, cy) && !IsOpenAir(map, cx - d, cy) && !IsOpenAir(map, cx, cy + d) && !IsOpenAir(map, cx, cy - d);
        }

        /// <summary>The heading turned the least (45° steps, alternating sides) so the next step stays in the ground; the
        /// heading itself when it already does, null when every way is open air.</summary>
        public static Vector2? KeepInGround(in DigWorldComponent map, Vector2 center, Vector2 heading, float lookAhead)
        {
            for (int k = 0; k <= 4; k++)
                for (int side = 1; side >= -1; side -= 2)
                {
                    if (k == 0 && side < 0) continue;
                    float a = side * k * MathF.PI / 4f;
                    var h = new Vector2(heading.X * MathF.Cos(a) - heading.Y * MathF.Sin(a), heading.X * MathF.Sin(a) + heading.Y * MathF.Cos(a));
                    var p = center + h * lookAhead;
                    if (!IsOpenAir(map, (int)MathF.Round(p.X), (int)MathF.Round(p.Y))) return h;
                }
            return null;
        }

        /// <summary>Dig cells a mole can tunnel through: solid, not bedrock or magma, off the map's border and surface.</summary>
        public readonly struct MoleRock : IPixelBurrowGrid
        {
            private readonly DigWorldComponent _map;
            public MoleRock(in DigWorldComponent map) { _map = map; }
            public bool CanBurrow(int x, int y)
            {
                if (x < 9 || x >= _map.Width - 9 || y >= _map.Height - 9 || y < _map.SurfaceY + 6) return false;
                var cell = DigWorldUtils.GetCell(_map, x, y);
                return cell != DigCellType.Empty && !DigLevelSolver.IsBlocking((byte)cell);
            }
        }

        private static bool StepMoles(World world, ref DigWorldComponent map, Target target, float dt)
        {
            bool carved = false;
            foreach (var e in world.Query<DigMoleComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var mole = world.GetComponent<DigMoleComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var col = world.GetComponent<ColliderComponent>(e).Bounds;
                carved |= StepMole(world, ref map, target, dt, ref mole, ref pos, col);
                world.AddComponent(e, pos);
                world.AddComponent(e, mole);
            }
            return carved;
        }

        /// <summary>One mole, one frame (see <see cref="DigMoleState"/>). Public for tests.</summary>
        public static bool StepMole(World world, ref DigWorldComponent map, Target target, float dt, ref DigMoleComponent mole, ref PositionComponent pos, Rectangle col)
        {
            bool carved = false;
            Vector2 half = new Vector2(col.X + col.Width / 2f, col.Y + col.Height / 2f);
            Vector2 c = pos.Value + half;
            var rock = new MoleRock(map);
            mole.RestTimer = Math.Max(0f, mole.RestTimer - dt);
            mole.TurnLock = Math.Max(0f, mole.TurnLock - dt);
            mole.StateTimer += dt;
            void Go(ref DigMoleComponent m, DigMoleState state)
            {
                if (ECS_Base.Mechanics.Core.DevMode.Enabled) Console.WriteLine($"[dig-mole] {m.State} -> {state} at ({c.X:0},{c.Y:0})");
                m.State = state; m.StateTimer = 0f; m.DigTimer = 0f; m.Remainder = Vector2.Zero; m.BreachTimer = 0f;
            }
            Rectangle keepOut = target.Exists ? target.Bounds : Rectangle.Empty;
            switch (mole.State)
            {
                case DigMoleState.Start:
                    Go(ref mole, DigWorldUtils.IsSolid(map, (int)c.X, (int)c.Y) ? DigMoleState.Buried : DigMoleState.Exposed);
                    mole.Facing = 1;
                    break;

                case DigMoleState.Buried:
                {
                    if (mole.RestTimer > 0f || !target.Exists || Vector2.Distance(c, target.Center) > DigReasonsRules.MoleAggro) break;
                    // Plan a dig through rock only: to the rock over the miner (hollow it), else just to rock near them (break out).
                    bool hollow = TryCeilingOver(map, target.Center, out var spot);
                    var goal = hollow ? spot : target.Center;
                    float arrive = hollow ? 6f : DigReasonsRules.MoleSurfaceReach;
                    bool found = PixelBurrowRoute.TryFind(rock, c, goal, DigReasonsRules.MoleRouteStep, DigReasonsRules.MoleRouteMargin, DigReasonsRules.MoleRouteWindow, arrive, out var route);
                    if (!found && hollow)
                    {
                        // The rock over the miner is not joined to its rock: come up beside them instead.
                        hollow = false;
                        goal = target.Center;
                        arrive = DigReasonsRules.MoleSurfaceReach;
                        found = PixelBurrowRoute.TryFind(rock, c, goal, DigReasonsRules.MoleRouteStep, DigReasonsRules.MoleRouteMargin, DigReasonsRules.MoleRouteWindow, arrive, out route);
                    }
                    if (found)
                    {
                        mole.Route = route;
                        mole.RouteIndex = 0;
                        mole.HollowAtEnd = hollow;
                        mole.Target = goal;
                        Go(ref mole, DigMoleState.Burrowing);
                    }
                    else
                    {
                        mole.RestTimer = 1.5f; // no way through the rock from here: listen again shortly
                        if (ECS_Base.Mechanics.Core.DevMode.Enabled) Console.WriteLine($"[dig-mole] no route from ({c.X:0},{c.Y:0}) to ({goal.X:0},{goal.Y:0}) hollow={hollow}");
                    }
                    break;
                }

                case DigMoleState.Burrowing:
                {
                    if (mole.Route == null || mole.RouteIndex >= mole.Route.Length)
                    {
                        if (mole.HollowAtEnd) Go(ref mole, DigMoleState.Hollowing);
                        else { mole.Target = target.Exists ? target.Center : c; Go(ref mole, DigMoleState.Surfacing); }
                        break;
                    }
                    var to = mole.Route[mole.RouteIndex] - c;
                    if (to.Length() < 1f) { mole.RouteIndex++; break; }
                    var dir = Vector2.Normalize(to);
                    if (MathF.Abs(dir.X) > DigCritterAiRules.MoleBurrowTurnShare) mole.Facing = Math.Sign(dir.X); // the route's 45° zigzags do not flip it
                    if (!MoveInRock(ref map, ref mole, ref pos, half, dir * Math.Min(DigReasonsRules.MoleSpeed * dt, to.Length()), DigReasonsRules.MoleTunnelRadius, keepOut, ref carved))
                    {
                        // The rock changed under it (a bomb, a miner's tunnel): plan again after a short pause.
                        mole.RestTimer = 0.6f;
                        Go(ref mole, DigMoleState.Buried);
                    }
                    Shed(world, map, ref mole, pos.Value + half, dt, target);
                    break;
                }

                case DigMoleState.Hollowing:
                {
                    // Hollow out the rock over the ceiling: the slab under the hollow loses its hold (DigCollapse).
                    mole.DigTimer += dt;
                    int span = (int)(4 + mole.DigTimer * 9f);
                    int y = (int)mole.Target.Y;
                    for (int x = (int)mole.Target.X - span; x <= mole.Target.X + span; x++)
                        for (int yy = y - 3; yy <= y + 2; yy++)
                        {
                            var cell = DigWorldUtils.GetCell(map, x, yy);
                            if (cell == DigCellType.Empty || DigLevelSolver.IsBlocking((byte)cell)) continue;
                            if (keepOut.Contains(x, yy)) continue;
                            if (x < 9 || x >= map.Width - 9) continue;
                            DigWorldUtils.SetCell(ref map, x, yy, DigCellType.Empty);
                            carved = true;
                        }
                    mole.RumbleTimer -= dt;
                    if (mole.RumbleTimer <= 0f)
                    {
                        mole.RumbleTimer = 0.18f;
                        DigCollapseFeedback.Trickle(world, new Vector2(mole.Target.X + (float)(mole.DigTimer * 7 % 9) - 4, mole.Target.Y + 8), DigCellType.Stone, Math.Min(1f, mole.DigTimer));
                    }
                    if (mole.DigTimer > DigReasonsRules.MoleHollowTime)
                    {
                        mole.Target = target.Exists ? target.Center : c + new Vector2(0f, 20f);
                        Go(ref mole, DigMoleState.Surfacing);
                    }
                    break;
                }

                case DigMoleState.Surfacing:
                {
                    // Dig toward the miner until the rock ahead opens into air; then sit at the breach a moment (the tell:
                    // cracks, dust, red, "!"), then break out the way it committed to.
                    Vector2 dir;
                    if (mole.BreachTimer > 0f) dir = mole.BreachDir;
                    else
                    {
                        if (target.Exists) mole.Target = target.Center;
                        var to = mole.Target - c;
                        dir = to.LengthSquared() > 1f ? Vector2.Normalize(to) : Vector2.UnitY;
                        if (MathF.Abs(dir.X) > DigCritterAiRules.MoleBurrowTurnShare) mole.Facing = Math.Sign(dir.X);
                    }
                    var head = c + dir * (col.Height / 2f + 1f);
                    // Open = real air ahead, room for its whole body (its own narrow tunnel does not count).
                    var ahead = pos.Value + new Vector2(col.X, col.Y) + dir * col.Height;
                    bool open = mole.BreachTimer > 0f || !DigWorldUtils.CollidesWithTerrain(map, new Rectangle((int)MathF.Round(ahead.X), (int)MathF.Round(ahead.Y), col.Width, col.Height));
                    if (open)
                    {
                        if (mole.BreachTimer <= 0f) { mole.BreachDir = dir; mole.BreachAt = FirstAir(map, c, dir, DigReasonsRules.MoleTunnelRadius + 1, col.Height + 6); }
                        mole.BreachTimer += dt;
                        mole.RumbleTimer -= dt;
                        if (mole.RumbleTimer <= 0f)
                        {
                            mole.RumbleTimer = DigReasonsRules.MoleDirtEvery;
                            DigCollapseFeedback.Trickle(world, mole.BreachAt, DigCellType.Dirt, 0.4f + mole.BreachTimer);
                        }
                        if (mole.BreachTimer < DigCritterAiRules.MoleBreachTell) break;
                        var before = pos.Value;
                        BreakOut(ref map, pos.Value + new Vector2(col.X, col.Y), col.Width, col.Height, keepOut, ref carved);
                        // Up through a floor: it climbs right out onto it and plugs its hole behind it (no pit to rattle in).
                        if (dir.Y < -0.5f) carved |= ClimbOut(ref map, ref pos, col, (int)MathF.Round(mole.BreachAt.Y), keepOut);
                        // Out of a ceiling it just drops; out of a wall or floor it hops at the miner.
                        mole.Velocity = dir.Y > 0.5f ? new Vector2(dir.X * 20f, 0f) : new Vector2(dir.X * DigReasonsRules.MolePopSpeed * 0.6f, Math.Min(-30f, dir.Y * DigReasonsRules.MolePopSpeed));
                        mole.Grounded = false;
                        if (MathF.Abs(dir.X) > 0.2f) mole.Facing = Math.Sign(dir.X);
                        mole.TurnLock = DigCritterAiRules.MoleTurnCommit;
                        DigFeedbackUtils.EmitSparks(world, head, dir, 8, DigFeedbackUtils.MaterialColor(world, DigFeedbackUtils.MaterialOf(DigCellType.Stone)), MathF.PI * 0.7f);
                        DigFeedbackUtils.TriggerCollapseDust(world, mole.BreachAt, 2);
                        Go(ref mole, DigMoleState.Exposed);
                        break;
                    }
                    if (mole.StateTimer > 4f) { mole.RestTimer = DigReasonsRules.MoleRest * 0.5f; Go(ref mole, DigMoleState.Buried); break; }
                    if (!MoveInRock(ref map, ref mole, ref pos, half, dir * DigReasonsRules.MoleSpeed * 1.5f * dt, DigReasonsRules.MoleTunnelRadius + 1, keepOut, ref carved))
                    {
                        mole.RestTimer = DigReasonsRules.MoleRest * 0.5f;
                        Go(ref mole, DigMoleState.Buried);
                    }
                    Shed(world, map, ref mole, pos.Value + half, dt, target);
                    break;
                }

                case DigMoleState.Exposed:
                {
                    // Out in the open: a body with gravity on the floor, walking at the miner. It stops on top of them,
                    // turns only past a dead band and holds a turn; a wall stops it (it digs down sooner) instead of
                    // turning it round every frame.
                    if (mole.Grounded && target.Exists)
                    {
                        float dx = target.Center.X - c.X;
                        int want = Math.Sign(dx);
                        if (MathF.Abs(dx) <= DigCritterAiRules.MoleStopReach) mole.Velocity.X = 0f;
                        else if (want != mole.Facing)
                        {
                            mole.Velocity.X = 0f;
                            if (MathF.Abs(dx) > DigCritterAiRules.MoleTurnDeadzone && mole.TurnLock <= 0f) { mole.Facing = want; mole.TurnLock = DigCritterAiRules.MoleTurnCommit; }
                        }
                        else mole.Velocity.X = mole.Facing * DigReasonsRules.MoleWalkSpeed;
                    }
                    else if (mole.Grounded) mole.Velocity.X = 0f;
                    if (mole.Facing == 0) mole.Facing = 1;
                    mole.Grounded = MoveBody(map, ref pos.Value, col, ref mole.Velocity, ref mole.Remainder, Gravity, dt, out bool wall);
                    if (wall && mole.Grounded) mole.StateTimer = Math.Max(mole.StateTimer, DigReasonsRules.MoleExposedTime - DigCritterAiRules.MoleWallDiveAfter);
                    if (mole.Grounded && mole.StateTimer > DigReasonsRules.MoleExposedTime)
                    {
                        var b = new Rectangle((int)pos.Value.X + col.X, (int)pos.Value.Y + col.Y, col.Width, col.Height);
                        // Needs diggable floor right under it, deep enough to hide in.
                        if (PixelBurrowRoute.IsOpen(rock, b.Center.X, b.Bottom + 8, DigReasonsRules.MoleRouteMargin))
                        {
                            mole.Target = new Vector2(b.Center.X, b.Bottom); // the floor surface it dives through
                            mole.Velocity = Vector2.Zero;
                            Go(ref mole, DigMoleState.Diving);
                        }
                    }
                    break;
                }

                case DigMoleState.Diving:
                {
                    // Sinks into the floor, then pulls loose dirt in over itself (no pit left behind).
                    var move = new Vector2(0f, DigReasonsRules.MoleSinkSpeed * dt) + mole.Remainder;
                    int dy = (int)move.Y;
                    mole.Remainder = move - new Vector2(0f, dy);
                    for (int i = 0; i < dy; i++)
                    {
                        pos.Value.Y += 1f;
                        var cc = pos.Value + half;
                        carved |= Carve(ref map, (int)cc.X, (int)cc.Y, 3, keepOut);
                    }
                    mole.RumbleTimer -= dt;
                    if (mole.RumbleTimer <= 0f)
                    {
                        mole.RumbleTimer = DigReasonsRules.MoleDirtEvery;
                        DigCollapseFeedback.Trickle(world, new Vector2(mole.Target.X + (mole.StateTimer * 37f % 7f) - 3f, mole.Target.Y - 2f), DigCellType.Dirt, 0.5f);
                    }
                    int top = (int)pos.Value.Y + col.Y;
                    if (top > mole.Target.Y + 2)
                    {
                        int fx = (int)mole.Target.X, fy = (int)mole.Target.Y;
                        for (int y = fy; y < top; y++)
                            for (int x = fx - 4; x <= fx + 4; x++)
                                if (DigWorldUtils.GetCell(map, x, y) == DigCellType.Empty && !keepOut.Contains(x, y)) { DigWorldUtils.SetCell(ref map, x, y, DigCellType.Dirt); carved = true; }
                        mole.RestTimer = DigReasonsRules.MoleRest;
                        Go(ref mole, DigMoleState.Buried);
                    }
                    break;
                }
            }
            RecordTrail(ref mole, pos.Value + half, dt);
            return carved;
        }

        /// <summary>The buried mole's recent centres (the crack trail the painter fades out behind it).</summary>
        private static void RecordTrail(ref DigMoleComponent mole, Vector2 center, float dt)
        {
            if (!mole.IsBuried) { mole.TrailCount = 0; return; }
            int n = DigCritterAiRules.MoleTrailLength;
            if (mole.Trail == null || mole.Trail.Length != n) { mole.Trail = new Vector2[n]; mole.TrailCount = 0; }
            mole.TrailTimer -= dt;
            if (mole.TrailTimer > 0f) return;
            mole.TrailTimer = DigCritterAiRules.MoleTrailEvery;
            if (mole.TrailCount > 0 && Vector2.DistanceSquared(mole.Trail[mole.TrailHead], center) < 1f) return;
            mole.TrailHead = (mole.TrailHead + 1) % n;
            mole.Trail[mole.TrailHead] = center;
            mole.TrailCount = Math.Min(n, mole.TrailCount + 1);
        }

        /// <summary>The first open cell from <paramref name="from"/> along <paramref name="dir"/>, past <paramref name="skip"/> px
        /// (its own tunnel), within <paramref name="reach"/> px; else the far end.</summary>
        public static Vector2 FirstAir(in DigWorldComponent map, Vector2 from, Vector2 dir, int skip, int reach)
        {
            for (int k = skip + 1; k <= reach; k++)
            {
                var p = from + dir * k;
                if (!DigWorldUtils.IsSolid(map, (int)MathF.Round(p.X), (int)MathF.Round(p.Y))) return p;
            }
            return from + dir * reach;
        }

        /// <summary>After breaking out upward through a floor whose surface is at <paramref name="surfaceY"/> (the first open
        /// row): lifts the body onto it (at most its height + 3 px, never into rock) and fills the hole under it with dirt,
        /// so it stands on the floor instead of rattling in a pit its own size.</summary>
        private static bool ClimbOut(ref DigWorldComponent map, ref PositionComponent pos, Rectangle col, int surfaceY, Rectangle keepOut)
        {
            var start = new Rectangle((int)pos.Value.X + col.X, (int)pos.Value.Y + col.Y, col.Width, col.Height);
            int want = Math.Clamp(start.Bottom - (surfaceY + 1), 0, col.Height + 3);
            int lift = 0;
            for (int up = 1; up <= want; up++)
            {
                var r = start; r.Offset(0, -up);
                if (DigWorldUtils.CollidesWithTerrain(map, r)) break;
                lift = up;
            }
            if (lift <= 0) return false;
            pos.Value.Y -= lift;
            bool any = false;
            for (int y = start.Bottom - lift; y < start.Bottom; y++)
                for (int x = start.Left; x < start.Right; x++)
                    if (DigWorldUtils.GetCell(map, x, y) == DigCellType.Empty && !keepOut.Contains(x, y) && x >= 9 && x < map.Width - 9)
                    { DigWorldUtils.SetCell(ref map, x, y, DigCellType.Dirt); any = true; }
            return any;
        }

        /// <summary>Moves a buried mole by <paramref name="step"/> one pixel at a time, carving its tunnel; false if bedrock, magma or the map edge is in the way.</summary>
        private static bool MoveInRock(ref DigWorldComponent map, ref DigMoleComponent mole, ref PositionComponent pos, Vector2 half, Vector2 step, int radius, Rectangle keepOut, ref bool carved)
        {
            var move = step + mole.Remainder;
            var whole = new Vector2(MathF.Truncate(move.X), MathF.Truncate(move.Y));
            mole.Remainder = move - whole;
            if (whole == Vector2.Zero) return true;
            var next = pos.Value + whole;
            var c = next + half;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = (int)c.X + dx, y = (int)c.Y + dy;
                    if (DigLevelSolver.IsBlocking((byte)DigWorldUtils.GetCell(map, x, y)) || x < 9 || x >= map.Width - 9 || y >= map.Height - 9 || y < map.SurfaceY + 4) return false;
                }
            pos.Value = next;
            carved |= Carve(ref map, (int)c.X, (int)c.Y, radius, keepOut);
            return true;
        }

        /// <summary>Breaking out: clears the mole's own box so it drops free of the rock.</summary>
        private static void BreakOut(ref DigWorldComponent map, Vector2 topLeft, int w, int h, Rectangle keepOut, ref bool carved)
        {
            for (int y = (int)topLeft.Y; y < topLeft.Y + h; y++)
                for (int x = (int)topLeft.X; x < topLeft.X + w; x++)
                {
                    var cell = DigWorldUtils.GetCell(map, x, y);
                    if (cell == DigCellType.Empty || DigLevelSolver.IsBlocking((byte)cell) || keepOut.Contains(x, y)) continue;
                    DigWorldUtils.SetCell(ref map, x, y, DigCellType.Empty);
                    carved = true;
                }
        }

        /// <summary>Dirt shed at the digging head, and a faint rumble when the miner is close.</summary>
        private static void Shed(World world, in DigWorldComponent map, ref DigMoleComponent mole, Vector2 head, float dt, Target target)
        {
            mole.RumbleTimer -= dt;
            if (mole.RumbleTimer > 0f) return;
            mole.RumbleTimer = DigReasonsRules.MoleDirtEvery;
            var cell = DigWorldUtils.GetCell(map, (int)head.X + mole.Facing * 3, (int)head.Y);
            DigCollapseFeedback.Trickle(world, head, cell == DigCellType.Empty ? DigCellType.Dirt : cell, 0.6f);
            if (target.Exists && Vector2.Distance(head, target.Center) < 70f && ((int)(mole.StateTimer * 3f) & 1) == 0)
                DigFeedbackUtils.TriggerCollapseDust(world, head, 1);
        }

        /// <summary>The spot a mole hollows: inside the rock about 8 px over the first ceiling above the miner (public for tests).</summary>
        public static bool TryCeilingOver(in DigWorldComponent map, Vector2 player, out Vector2 spot)
        {
            spot = Vector2.Zero;
            int x = (int)player.X;
            for (int y = (int)player.Y - 6; y > player.Y - 70 && y > map.SurfaceY + 6; y--)
            {
                var cell = DigWorldUtils.GetCell(map, x, y);
                if (cell == DigCellType.Empty) continue;
                if (DigLevelSolver.IsBlocking((byte)cell)) return false;
                // Needs rock above the ceiling to dig into (not a thin skin with a cave over it).
                int solid = 0;
                for (int k = 1; k <= 12; k++) if (DigWorldUtils.IsSolid(map, x, y - k)) solid++;
                if (solid < 9) return false;
                spot = new Vector2(x, y - 7);
                return true;
            }
            return false;
        }

        /// <summary>Clears a disc of cuttable cells (never inside <paramref name="keepOut"/>).</summary>
        private static bool Carve(ref DigWorldComponent map, int cx, int cy, int r, Rectangle keepOut)
        {
            bool any = false;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r) continue;
                    var cell = DigWorldUtils.GetCell(map, x, y);
                    if (cell == DigCellType.Empty || DigLevelSolver.IsBlocking((byte)cell)) continue;
                    if (keepOut.Contains(x, y)) continue;
                    if (x < 9 || x >= map.Width - 9 || y >= map.Height - 9) continue;
                    DigWorldUtils.SetCell(ref map, x, y, DigCellType.Empty);
                    any = true;
                }
            return any;
        }

        // ---------------- DEEP ----------------

        private static void StepFireBats(World world, in DigWorldComponent map, Target target, float dt, StatsSystem stats)
        {
            foreach (var e in world.Query<DigFireBatComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var bat = world.GetComponent<DigFireBatComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var col = world.GetComponent<ColliderComponent>(e).Bounds;
                var b = Bounds(world, e);
                var c = Center(b);
                float dist = target.Exists ? Vector2.Distance(c, target.Center) : float.MaxValue;
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                if (enemy.HitFlash > 0f && bat.State == DigFireBatState.Perch) bat.State = DigFireBatState.Stalk;
                bat.Timer += dt;
                Vector2 velocity = Vector2.Zero;
                switch (bat.State)
                {
                    case DigFireBatState.Perch:
                        velocity = (bat.Home + new Vector2(0f, MathF.Sin(bat.Timer * 3f) * 3f) - c) * 2f;
                        if (dist < 110f) { bat.State = DigFireBatState.Stalk; bat.Timer = 0f; }
                        break;
                    case DigFireBatState.Stalk:
                    {
                        bat.Orbit += dt * 1.3f;
                        var goal = target.Center + new Vector2(MathF.Cos(bat.Orbit), -MathF.Abs(MathF.Sin(bat.Orbit)) * 0.8f - 0.3f) * DigReasonsRules.FireBatStalk;
                        var to = goal - c;
                        if (to.LengthSquared() > 1f) velocity = Vector2.Normalize(to) * 42f;
                        if (dist > 170f) { bat.State = DigFireBatState.Perch; bat.Home = c; bat.Timer = 0f; }
                        else if (bat.Timer > 2.2f && ClearLine(map, c, target.Center)) { bat.State = DigFireBatState.Windup; bat.Timer = 0f; }
                        break;
                    }
                    case DigFireBatState.Windup:
                        if (bat.Timer > DigReasonsRules.FireBatWindup && target.Exists)
                        {
                            var to = target.Center - c;
                            bat.DiveDirection = to.LengthSquared() > 0.01f ? Vector2.Normalize(to) : Vector2.UnitY;
                            bat.State = DigFireBatState.Dive;
                            bat.Timer = 0f;
                            bat.HitThisDive = false;
                        }
                        else if (((int)(bat.Timer * 20f) & 1) == 0)
                            DigFeedbackUtils.EmitSparks(world, c, Vector2.UnitY, 1, new Color(255, 170, 60), MathF.PI);
                        break;
                    case DigFireBatState.Dive:
                        velocity = bat.DiveDirection * DigReasonsRules.FireBatDiveSpeed;
                        if (!bat.HitThisDive && target.Exists && b.Intersects(target.Bounds))
                        {
                            Hurt(world, stats, target, bat.Damage > 0f ? bat.Damage : DigReasonsRules.FireBatDamage, "a fire bat", c);
                            bat.HitThisDive = true;
                            DigFeedbackUtils.EmitSparks(world, target.Center, -bat.DiveDirection, 8, new Color(255, 150, 50), MathF.PI);
                            bat.State = DigFireBatState.Recover;
                            bat.Timer = 0f;
                        }
                        else if (bat.Timer > DigReasonsRules.FireBatDiveTime) { bat.State = DigFireBatState.Recover; bat.Timer = 0f; }
                        break;
                    case DigFireBatState.Recover:
                        if (target.Exists) { var away = c - target.Center; if (away.LengthSquared() > 0.01f) velocity = Vector2.Normalize(away + new Vector2(0, -20)) * 30f; }
                        if (bat.Timer > DigReasonsRules.FireBatRecover) { bat.State = DigFireBatState.Stalk; bat.Timer = 0f; }
                        break;
                }
                var v = velocity;
                MoveBody(map, ref pos.Value, col, ref v, ref bat.Remainder, 0f, dt, out bool wall);
                if (bat.State == DigFireBatState.Dive && velocity.LengthSquared() > 1f && (wall || (v.Y == 0f && MathF.Abs(velocity.Y) > 1f)))
                {
                    bat.State = DigFireBatState.Recover; // smacked into rock
                    bat.Timer = 0f;
                    DigFeedbackUtils.EmitDust(world, c, new Color(150, 110, 90), 2);
                }
                world.AddComponent(e, pos);
                world.AddComponent(e, bat);
            }
        }

        private static bool ClearLine(in DigWorldComponent map, Vector2 from, Vector2 to)
        {
            float length = Vector2.Distance(from, to);
            for (float d = 4f; d < length - 4f; d += 2f)
            {
                var p = Vector2.Lerp(from, to, d / length);
                if (DigWorldUtils.IsSolid(map, (int)p.X, (int)p.Y)) return false;
            }
            return true;
        }

        private static bool StepWorms(World world, ref DigWorldComponent map, Target target, float dt)
        {
            bool carved = false;
            foreach (var e in world.Query<DigWormComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var worm = world.GetComponent<DigWormComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var b = Bounds(world, e);
                var c = Center(b);
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                if (NoiseEvents.TryHear(world, c, worm.Hearing > 0f ? worm.Hearing : 1f, out var heard, out _)) { worm.LastHeard = heard; worm.Interest = 4f; }
                if (enemy.HitFlash > 0f && target.Exists) { worm.LastHeard = target.Center; worm.Interest = 4f; }
                worm.Interest = Math.Max(0f, worm.Interest - dt);
                if (worm.Interest > 0f)
                {
                    var to = worm.LastHeard - c;
                    if (to.LengthSquared() > 4f) worm.Heading = Vector2.Normalize(Vector2.Lerp(worm.Heading, Vector2.Normalize(to), MathHelper.Clamp(dt * 3f, 0f, 1f)));
                    // It lives in the rock: across open cave it turns along the rock face instead of swimming through the air.
                    var inGround = KeepInGround(map, c, worm.Heading, 4f);
                    if (inGround.HasValue) worm.Heading = inGround.Value;
                    else worm.Heading = Vector2.UnitY; // stranded in a cave (a bomb opened it up): drop back to the floor and dig in
                    var move = worm.Heading * DigReasonsRules.WormSpeed * dt + worm.Remainder;
                    var whole = new Vector2(MathF.Truncate(move.X), MathF.Truncate(move.Y));
                    worm.Remainder = move - whole;
                    var next = pos.Value + whole;
                    var nb = new Rectangle((int)next.X, (int)next.Y, b.Width, b.Height);
                    if (nb.Left < 10 || nb.Right > map.Width - 10 || nb.Bottom > map.Height - 9 || nb.Top < map.SurfaceY + 6
                        || DigRunSystem.Touches(map, nb, DigCellType.Bedrock) || DigRunSystem.Touches(map, nb, DigCellType.Magma))
                    {
                        worm.Heading = -worm.Heading;
                        worm.Interest = Math.Min(worm.Interest, 1f);
                    }
                    else
                    {
                        pos.Value = next;
                        if (whole != Vector2.Zero) carved |= Carve(ref map, nb.Center.X, nb.Center.Y, 3, Rectangle.Empty);
                    }
                    worm.RumbleTimer -= dt;
                    if (worm.RumbleTimer <= 0f && target.Exists && Vector2.Distance(c, target.Center) < 130f)
                    {
                        worm.RumbleTimer = 0.4f;
                        DigFeedbackUtils.TriggerCollapseDust(world, c, 2);
                        Camera.Systems.CameraShakeSystem.TriggerShake(world, 0.05f);
                    }
                }
                worm.TrailTimer -= dt;
                if (worm.TrailTimer <= 0f && worm.Trail != null && worm.Trail.Length > 0)
                {
                    worm.TrailTimer = 0.07f;
                    if (worm.Trail[worm.TrailHead] != new Vector2(pos.Value.X + b.Width / 2f, pos.Value.Y + b.Height / 2f))
                    {
                        worm.TrailHead = (worm.TrailHead + 1) % worm.Trail.Length;
                        worm.Trail[worm.TrailHead] = new Vector2(pos.Value.X + b.Width / 2f, pos.Value.Y + b.Height / 2f);
                    }
                }
                world.AddComponent(e, pos);
                world.AddComponent(e, worm);
            }
            return carved;
        }

        private static void StepSlugs(World world, in DigWorldComponent map, Target target, float dt)
        {
            int spots = world.Query<DigHazardSpotComponent>().Count();
            foreach (var e in world.Query<DigSlugComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var slug = world.GetComponent<DigSlugComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var col = world.GetComponent<ColliderComponent>(e);
                DigEnemySystem.StepCrawler(map, ref slug.Walk, ref pos, col, target.Exists ? target.Center : (Vector2?)null, dt);
                slug.TrailTimer -= dt;
                var b = DigWorldUtils.GetBounds(pos, col);
                bool grounded = DigWorldUtils.CollidesWithTerrain(map, new Rectangle(b.X, b.Y + 1, b.Width, b.Height));
                if (slug.TrailTimer <= 0f && grounded && spots < 80)
                {
                    slug.TrailTimer = DigReasonsRules.SlugTrailEvery;
                    DigCritterFactory.SpawnHazardSpot(world, new Vector2(b.Center.X, b.Bottom), DigReasonsRules.SlugTrailLife, DigReasonsRules.SlugTrailDamage, "magma slime");
                    spots++;
                }
                world.AddComponent(e, pos);
                world.AddComponent(e, slug);
            }
        }

        private static void StepHazards(World world, Target target, float dt, StatsSystem stats)
        {
            List<Entity> faded = null;
            foreach (var e in world.Query<DigHazardSpotComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var spot = world.GetComponent<DigHazardSpotComponent>(e);
                spot.Age += dt;
                if (spot.Age >= spot.Lifetime) { (faded ??= new List<Entity>()).Add(e); continue; }
                world.AddComponent(e, spot);
                if (!target.Exists || stats == null) continue;
                var b = Bounds(world, e);
                if (b.Intersects(target.Bounds) && spot.Age < spot.Lifetime - 0.3f)
                    DigCombat.HurtPlayer(world, stats, target.Entity, spot.Damage, spot.Cause ?? "magma slime");
            }
            if (faded != null) foreach (var e in faded) world.RemoveEntity(e);
        }

        // ---------------- pockets ----------------

        private static void StepPockets(World world, in DigWorldComponent map, float dt)
        {
            foreach (var e in world.Query<DigOrePocketComponent>().ToList())
            {
                var pocket = world.GetComponent<DigOrePocketComponent>(e);
                pocket.RecountTimer -= dt;
                // Write the timer back every frame (it used to be dropped, so a pocket was counted once and never again).
                if (pocket.RecountTimer > 0f) { world.AddComponent(e, pocket); continue; }
                pocket.RecountTimer = 0.5f;
                pocket.OreCellsLeft = CountOre(map, pocket.Center, pocket.Radius + 8);
                pocket.ValueLeft = CountValue(map, pocket.Center, pocket.Radius + 8);
                if (pocket.ValueStart <= 0) pocket.ValueStart = Math.Max(1, pocket.ValueLeft);
                world.AddComponent(e, pocket);
            }
        }

        /// <summary>Gold the ore around <paramref name="center"/> is worth at the biome's prices.</summary>
        public static int CountValue(in DigWorldComponent map, Vector2 center, int r)
        {
            int value = 0;
            int cx = (int)center.X, cy = (int)center.Y;
            for (int y = cy - r; y <= cy + r; y++)
            {
                var biome = DigBiomes.At(map, y);
                for (int x = cx - r; x <= cx + r; x++)
                {
                    value += DigOres.GoldValue(DigWorldUtils.GetCell(map, x, y), biome);
                }
            }
            return value;
        }

        public static int CountOre(in DigWorldComponent map, Vector2 center, int r)
        {
            int n = 0;
            int cx = (int)center.X, cy = (int)center.Y;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    var cell = DigWorldUtils.GetCell(map, x, y);
                    if (DigOres.GoldValue(cell, DigBiomes.Topsoil) > 0) n++; // any credit ore
                }
            return n;
        }
    }
}
