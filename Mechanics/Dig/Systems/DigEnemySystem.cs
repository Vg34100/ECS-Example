using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Crawlers (walk floors, turn at walls and ledges, hurry toward a close player), burrowers (swim through rock
    /// toward a close player and carve tunnels behind them, with a rumble of dust as a tell), the nest heart (spawns
    /// crawlers while the player is near), contact damage and hit flashes for every Dig enemy.
    /// </summary>
    public class DigEnemySystem
    {
        public const float CrawlerGravity = 220f;
        private readonly StatsSystem _stats;

        public DigEnemySystem(StatsSystem stats) { _stats = stats; }

        public void Update(World world, float deltaTime)
        {
            if (DigFlowSystem.BlocksGameplay(world) || deltaTime <= 0f) return;
            if (!DigWorldUtils.TryGetWorld(world, out var mapEntity, out var map)) return;
            if (DigWorldUtils.TryGetRun(world, out _, out var run) && run.Ended) return;

            Entity player = null;
            Rectangle playerBounds = Rectangle.Empty;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>())
            {
                player = e;
                playerBounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                break;
            }
            Vector2 playerCenter = new Vector2(playerBounds.Center.X, playerBounds.Center.Y);

            foreach (var e in world.Query<DigCrawlerComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var crawler = world.GetComponent<DigCrawlerComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var col = world.GetComponent<ColliderComponent>(e);
                StepCrawler(map, ref crawler, ref pos, col, player != null ? playerCenter : (Vector2?)null, deltaTime);
                world.AddComponent(e, crawler);
                world.AddComponent(e, pos);
            }

            bool carved = false;
            foreach (var e in world.Query<DigBurrowerComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var burrower = world.GetComponent<DigBurrowerComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e);
                var col = world.GetComponent<ColliderComponent>(e);
                carved |= StepBurrower(world, ref map, ref burrower, ref pos, col, player != null ? playerCenter : (Vector2?)null, deltaTime);
                world.AddComponent(e, burrower);
                world.AddComponent(e, pos);
            }
            if (carved) world.AddComponent(mapEntity, map);

            var spawns = new List<Vector2>();
            int brood = world.Query<DigCrawlerComponent>().Count();
            foreach (var e in world.Query<DigNestHeartComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var nest = world.GetComponent<DigNestHeartComponent>(e);
                var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                var c = new Vector2(b.Center.X, b.Center.Y);
                if (player != null && Vector2.Distance(c, playerCenter) < 130f)
                {
                    nest.SpawnTimer -= deltaTime;
                    if (nest.SpawnTimer <= 0f && brood < 24)
                    {
                        nest.SpawnTimer = nest.SpawnInterval;
                        spawns.Add(new Vector2(c.X + (spawns.Count % 2 == 0 ? -9 : 9), b.Bottom));
                    }
                }
                // Pulse.
                if (world.TryGetComponent<ShapeComponent>(e, out var shape))
                {
                    float pulse = 0.5f + 0.5f * MathF.Sin(run.Time * 5f);
                    shape.Size = new Vector2(10f + pulse * 2f, 10f + pulse * 2f);
                    world.AddComponent(e, shape);
                }
                world.AddComponent(e, nest);
            }
            foreach (var at in spawns)
            {
                SpawnBrood(world, at);
                DigFeedbackUtils.TriggerCollapseDust(world, at, 3);
            }

            // Hit flash + contact damage (bats hurt in DigBatSystem).
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                if (enemy.HitFlash > 0f || world.TryGetComponent<ShapeComponent>(e, out _))
                {
                    enemy.HitFlash = Math.Max(0f, enemy.HitFlash - deltaTime);
                    world.AddComponent(e, enemy);
                    if (world.TryGetComponent<ShapeComponent>(e, out var shape))
                    {
                        shape.Color = enemy.HitFlash > 0f ? Color.White : enemy.BaseColor;
                        world.AddComponent(e, shape);
                    }
                }
                if (player == null || enemy.Kind == DigEnemyKind.Bat || enemy.ContactDamage <= 0f) continue;
                if (world.TryGetComponent<DigMoleComponent>(e, out var mole) && mole.IsBuried) continue; // under the rock: no bite
                var eb = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                if (!eb.Intersects(playerBounds)) continue;
                float dealt = DigCombat.HurtPlayer(world, _stats, player, enemy.ContactDamage, enemy.Name, e);
                if (dealt > 0f)
                {
                    Vector2 away = playerCenter - new Vector2(eb.Center.X, eb.Center.Y);
                    if (away.LengthSquared() > 0.001f)
                        world.AddComponent(player, new KnockbackComponent(Vector2.Normalize(away) * 7f, 10f));
                }
            }
        }

        private static void SpawnBrood(World world, Vector2 at)
        {
            var e = DigRunFactory.SpawnCrawler(world, at, at.X < 0 ? -1 : 1, 1f);
            var enemy = world.GetComponent<DigEnemyComponent>(e);
            enemy.Health = enemy.MaxHealth = 2f;
            world.AddComponent(e, enemy);
        }

        /// <summary>One crawler step (public for tests): walk, turn at walls/ledges, gravity. With a miner in view on its
        /// floor it hurries at them; a turn holds <see cref="DigCritterAiRules.CrawlerTurnCommit"/> s; a chaser (or any walker
        /// with <paramref name="turnAtEdges"/> false) stops at a ledge or wall instead of turning round. Returns true when a
        /// ledge or wall stopped or turned it this frame.</summary>
        public static bool StepCrawler(DigWorldComponent map, ref DigCrawlerComponent crawler, ref PositionComponent pos, ColliderComponent col, Vector2? player, float deltaTime, bool turnAtEdges = true)
        {
            var bounds = DigWorldUtils.GetBounds(pos, col);
            var below = bounds; below.Offset(0, 1);
            bool grounded = DigWorldUtils.CollidesWithTerrain(map, below);
            float speed = crawler.Speed;
            crawler.TurnLock = Math.Max(0f, crawler.TurnLock - deltaTime);
            bool chasing = false;
            if (grounded && player.HasValue)
            {
                var d = player.Value - new Vector2(bounds.Center.X, bounds.Center.Y);
                if (MathF.Abs(d.X) < 70f && MathF.Abs(d.Y) < 16f)
                {
                    chasing = true;
                    speed *= 1.8f;
                    int want = Math.Sign(d.X);
                    if (MathF.Abs(d.X) <= DigCritterAiRules.CrawlerChaseDeadzone) speed = 0f; // on the miner: wait, no turning on the spot
                    else if (want != crawler.Direction)
                    {
                        if (crawler.TurnLock <= 0f) Turn(ref crawler, want);
                        else speed = 0f; // committed to the last turn: pause rather than walk away
                    }
                }
            }
            bool hold = chasing || !turnAtEdges;
            bool edge = false;

            if (grounded)
            {
                crawler.VelocityY = 0f;
                // Ledge ahead (no ground one step forward within 3 px drop) or wall (higher than a 2 px step): turn (or wait).
                int aheadX = crawler.Direction > 0 ? bounds.Right : bounds.Left - 1;
                bool ground = false;
                for (int dy = 0; dy <= 3 && !ground; dy++) ground = DigWorldUtils.IsSolid(map, aheadX, bounds.Bottom + dy);
                if (!ground)
                {
                    edge = true;
                    if (hold || crawler.TurnLock > 0f || Blocked(map, bounds, -crawler.Direction)) speed = 0f; // wait (boxed in: stand still)
                    else Turn(ref crawler, -crawler.Direction);
                }
            }
            else
            {
                crawler.VelocityY = Math.Min(crawler.VelocityY + CrawlerGravity * deltaTime, 120f);
            }

            crawler.Remainder.X += crawler.Direction * speed * deltaTime;
            if (speed <= 0f) crawler.Remainder.X = 0f;
            int moveX = (int)crawler.Remainder.X;
            crawler.Remainder.X -= moveX;
            while (moveX != 0)
            {
                int step = Math.Sign(moveX);
                pos.Value.X += step;
                var b = DigWorldUtils.GetBounds(pos, col);
                if (DigWorldUtils.CollidesWithTerrain(map, b))
                {
                    bool stepped = false;
                    for (int up = 1; up <= 2 && !stepped; up++)
                    {
                        var lifted = b; lifted.Offset(0, -up);
                        if (!DigWorldUtils.CollidesWithTerrain(map, lifted)) { pos.Value.Y -= up; stepped = true; }
                    }
                    if (!stepped)
                    {
                        pos.Value.X -= step;
                        crawler.Remainder.X = 0f;
                        edge = true;
                        if (!hold && crawler.TurnLock <= 0f && !Blocked(map, DigWorldUtils.GetBounds(pos, col), -crawler.Direction)) Turn(ref crawler, -crawler.Direction);
                        break;
                    }
                }
                moveX -= step;
            }

            crawler.Remainder.Y += crawler.VelocityY * deltaTime;
            int moveY = (int)crawler.Remainder.Y;
            crawler.Remainder.Y -= moveY;
            while (moveY > 0)
            {
                pos.Value.Y += 1;
                if (DigWorldUtils.CollidesWithTerrain(map, DigWorldUtils.GetBounds(pos, col)))
                {
                    pos.Value.Y -= 1;
                    crawler.VelocityY = 0f;
                    crawler.Remainder.Y = 0f;
                    break;
                }
                moveY--;
            }
            return edge;
        }

        /// <summary>A ledge (no ground within 3 px down) or a wall (over a 2 px step) right beside <paramref name="b"/> on side <paramref name="direction"/>.</summary>
        private static bool Blocked(in DigWorldComponent map, Rectangle b, int direction)
        {
            int x = direction > 0 ? b.Right : b.Left - 1;
            bool ground = false;
            for (int dy = 0; dy <= 3 && !ground; dy++) ground = DigWorldUtils.IsSolid(map, x, b.Bottom + dy);
            if (!ground) return true;
            for (int y = b.Top; y < b.Bottom - 2; y++) if (DigWorldUtils.IsSolid(map, x, y)) return true;
            return false;
        }

        private static void Turn(ref DigCrawlerComponent crawler, int direction)
        {
            crawler.Direction = direction == 0 ? crawler.Direction : direction;
            crawler.TurnLock = DigCritterAiRules.CrawlerTurnCommit;
        }

        /// <summary>One burrower step: heads for a close player (else wanders), carving a radius-2 tunnel through anything but bedrock and magma.</summary>
        public static bool StepBurrower(World world, ref DigWorldComponent map, ref DigBurrowerComponent burrower, ref PositionComponent pos, ColliderComponent col, Vector2? player, float deltaTime)
        {
            var bounds = DigWorldUtils.GetBounds(pos, col);
            var center = new Vector2(bounds.Center.X, bounds.Center.Y);
            bool hunting = player.HasValue && Vector2.Distance(center, player.Value) < burrower.AggroRange;
            if (hunting)
            {
                var d = player.Value - center;
                if (d.LengthSquared() > 0.01f) burrower.Heading = Vector2.Normalize(Vector2.Lerp(burrower.Heading, Vector2.Normalize(d), MathHelper.Clamp(deltaTime * 2.5f, 0f, 1f)));
            }
            else
            {
                burrower.WanderTimer -= deltaTime;
                if (burrower.WanderTimer <= 0f)
                {
                    float a = WorldRandom.NextFloat(world) * MathF.Tau;
                    burrower.Heading = new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.5f);
                    burrower.WanderTimer = 2f + WorldRandom.NextFloat(world) * 2f;
                }
            }

            // It lives in the rock: across open cave it turns along the rock face instead of swimming through the air.
            var inGround = DigCritterSystem.KeepInGround(map, center, burrower.Heading, 4f);
            if (inGround.HasValue) burrower.Heading = inGround.Value;
            else burrower.Heading = Vector2.UnitY; // stranded in a cave: drop back to the floor and dig in
            float speed = hunting ? burrower.Speed : burrower.Speed * 0.35f;
            Vector2 move = burrower.Heading * speed * deltaTime + burrower.Remainder;
            var whole = new Vector2(MathF.Truncate(move.X), MathF.Truncate(move.Y));
            burrower.Remainder = move - whole;
            var next = pos.Value + whole;
            var nb = new Rectangle((int)next.X, (int)next.Y, bounds.Width, bounds.Height);
            if (nb.Left < 9 || nb.Right > map.Width - 9 || nb.Bottom > map.Height - 4 || nb.Top < map.SurfaceY + 8 || DigRunSystem.Touches(map, nb, DigCellType.Bedrock) || DigRunSystem.Touches(map, nb, DigCellType.Magma))
            {
                burrower.Heading = -burrower.Heading;
                burrower.WanderTimer = 1f;
                return false;
            }
            pos.Value = next;

            bool carved = false;
            if (whole != Vector2.Zero)
            {
                int cx = nb.Center.X, cy = nb.Center.Y;
                int dug = 0;
                for (int y = cy - 3; y <= cy + 3; y++)
                    for (int x = cx - 3; x <= cx + 3; x++)
                    {
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > 9) continue;
                        var cell = DigWorldUtils.GetCell(map, x, y);
                        if (cell == DigCellType.Empty || cell == DigCellType.Bedrock || cell == DigCellType.Magma) continue;
                        DigWorldUtils.SetCell(ref map, x, y, DigCellType.Empty);
                        dug++;
                    }
                carved = dug > 0;
            }

            // Tell: a rumble of dust while it tunnels near the player.
            burrower.RumbleTimer -= deltaTime;
            if (hunting && burrower.RumbleTimer <= 0f)
            {
                burrower.RumbleTimer = 0.35f;
                DigFeedbackUtils.TriggerCollapseDust(world, center, 2);
            }
            return carved;
        }
    }
}
