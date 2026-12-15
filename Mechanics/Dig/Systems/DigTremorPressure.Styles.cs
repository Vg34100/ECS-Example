using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// The three rockfall directions shown to the user on 2026-12-15 (numbers in <see cref="DigTremorRules"/>; scenario
    /// <c>tremorstyle:A|B|C</c>). All of them queue drops that crack and trickle first and then leave the grid as
    /// DigRubble bodies, so rocks hurt by the same mass x speed rule as any cave-in.
    /// A HUNTED: clusters aimed where the player will be, some on the way to the lift.
    /// B MINE IS FAILING: ceilings over tunnels between the player and the lift sag and fall piece by piece, thin floors
    /// drop, tunnels the player dug refill, and each failure shakes the settled stress off the rock around it.
    /// C CAVE-IN FRONT: a line advancing toward the lift; behind it rock falls all the time.
    /// </summary>
    public sealed partial class DigTremorPressure
    {
        public static string AnnounceText(DigTremorStyle style) => style switch
        {
            DigTremorStyle.Hunted => "TREMORS  -  ROCK FALLS WHERE YOU ARE HEADING, GET TO A LIFT",
            DigTremorStyle.Failing => "TREMORS  -  TUNNELS WILL CAVE IN AND BLOCK YOUR WAY, GET TO A LIFT",
            DigTremorStyle.Front => "TREMORS  -  A CAVE-IN IS COMING, STAY AHEAD OF IT TO THE LIFT",
            DigTremorStyle.CaveIn => "TREMORS  -  THE MINE IS CAVING IN BEHIND YOU, GET TO THE LIFT",
            _ => "TREMORS  -  THE ROCK IS COMING DOWN, GET TO A LIFT",
        };

        /// <summary>The big hazard banner while the mine starts shaking.</summary>
        public static string BannerText(DigTremorStyle style) => DigTremorRules.HasFront(style) ? "CAVE-IN! GET TO THE LIFT" : "TREMORS! GET TO A LIFT";

        private static void StepStyle(World world, ref DigTremorComponent tremor, Entity mapEntity, ref DigWorldComponent map, float dt, Random random)
        {
            tremor.Queue ??= new List<DigTremorDrop>();
            ProcessQueue(world, ref tremor, ref map, dt, random);
            var target = DigCritterSystem.FindTarget(world);
            if (target.Exists)
            {
                float since = tremor.SinceStart - DigReasonsRules.TremorWarning;
                switch (tremor.Style)
                {
                    case DigTremorStyle.Hunted: StepHunted(world, ref tremor, ref map, target, since, random); break;
                    case DigTremorStyle.Failing: StepFailing(world, ref tremor, ref map, target, since, random); break;
                    case DigTremorStyle.Front: StepFront(world, ref tremor, ref map, target, since, dt, random); break;
                    case DigTremorStyle.CaveIn: StepCaveIn(world, ref tremor, ref map, target, since, dt, random); break;
                }
            }
            world.AddComponent(mapEntity, map);
        }

        // ---------------- the drop queue (shared) ----------------

        /// <summary>Queues a drop: its cells crack at once (half their toughness), it trickles, and lets go after <paramref name="warning"/> s.</summary>
        public static void Enqueue(ref DigTremorComponent tremor, ref DigWorldComponent map, int[] cells, Vector2 at, float warning, string kind)
        {
            tremor.Queue ??= new List<DigTremorDrop>();
            tremor.Queue.Add(new DigTremorDrop { Cells = cells, At = at, Timer = warning, Warning = warning, Kind = kind });
            foreach (int i in cells)
            {
                int x = i % map.Width, y = i / map.Width;
                map.SetDamage(x, y, Math.Max(map.DamageAt(x, y), DigMaterials.Toughness((DigCellType)map.Cells[i]) / 2));
            }
        }

        /// <summary>Counts the queued drops down; trickles under them; detaches the ones whose time is up (public for tests).</summary>
        public static void ProcessQueue(World world, ref DigTremorComponent tremor, ref DigWorldComponent map, float dt, Random random)
        {
            if (tremor.Queue == null || tremor.Queue.Count == 0) return;
            DigCollapseState state = null;
            for (int k = tremor.Queue.Count - 1; k >= 0; k--)
            {
                var drop = tremor.Queue[k];
                drop.Timer -= dt;
                float progress = drop.Warning <= 0f ? 1f : Math.Clamp(1f - drop.Timer / drop.Warning, 0f, 1f);
                if (drop.Timer > 0f)
                {
                    // Trickle a little before it starts cracking for real (sequenced pieces wait their turn quietly).
                    if (drop.Timer < 1.4f && random.NextDouble() < 0.45)
                    {
                        var at = drop.Kind == "floor" && drop.Cells.Length > 0
                            ? new Vector2(drop.Cells[random.Next(drop.Cells.Length)] % map.Width + 0.5f, drop.At.Y)
                            : drop.At + new Vector2((float)(random.NextDouble() - 0.5) * 6f, 1f);
                        DigCollapseFeedback.Trickle(world, at, DigCellType.Stone, progress);
                    }
                    continue;
                }
                state ??= DigCollapse.GetState(world);
                if (DigRubble.Detach(world, ref map, state, drop.Cells))
                {
                    tremor.Drops++;
                    if (tremor.Drops == 1) CameraShakeSystem.TriggerShake(world, 0.22f); // the first one: everyone feels it
                    Console.WriteLine($"[dig-tremor] {DigTremorRules.Letter(tremor.Style)} drop {tremor.Drops} ({drop.Kind}): {drop.Cells.Length} cells at {drop.At.X:0},{drop.At.Y:0}");
                }
                tremor.Queue.RemoveAt(k);
            }
        }

        private static float PlayerVelocityX(World world, DigCritterSystem.Target target) =>
            world.TryGetComponent<VelocityComponent>(target.Entity, out var v) ? v.Value.X : 0f;

        public static bool TryGetLift(World world, out Vector2 lift)
        {
            foreach (var e in world.Query<DigLiftComponent, PositionComponent>())
            {
                var position = world.GetComponent<PositionComponent>(e);
                lift = position.Value;
                if (world.TryGetComponent<Collision.Components.ColliderComponent>(e, out var c))
                {
                    var b = DigWorldUtils.GetBounds(position, c);
                    lift = new Vector2(b.Center.X, b.Center.Y);
                }
                return true;
            }
            lift = Vector2.Zero;
            return false;
        }

        /// <summary>Px of air straight above (x, fromY) up to the first rock (capped at 200).</summary>
        public static int AirAbove(in DigWorldComponent map, int x, int fromY)
        {
            int air = 0;
            for (int y = fromY; y > map.SurfaceY && air < 200 && !DigWorldUtils.IsSolid(map, x, y); y--) air++;
            return air;
        }

        // ---------------- A: HUNTED ----------------

        private static void StepHunted(World world, ref DigTremorComponent tremor, ref DigWorldComponent map, DigCritterSystem.Target target, float since, Random random)
        {
            if (tremor.SinceStart < tremor.NextDrop) return;
            tremor.NextDrop = tremor.SinceStart + DigTremorRules.HuntInterval(since);
            tremor.Events++;
            var (width, height) = DigTremorRules.HuntSize(since);
            float warning = DigTremorRules.HuntWarning(since);
            var b = target.Bounds;
            float cx;
            Vector2 lift = Vector2.Zero;
            bool route = tremor.Events % DigTremorRules.HuntRouteEvery == 0 && TryGetLift(world, out lift);
            if (route)
            {
                float dx = lift.X - target.Center.X;
                float dir = MathF.Abs(dx) > 16f ? MathF.Sign(dx) : (PlayerVelocityX(world, target) >= 0f ? 1f : -1f);
                cx = target.Center.X + dir * (DigTremorRules.HuntRouteMin + (float)random.NextDouble() * (DigTremorRules.HuntRouteMax - DigTremorRules.HuntRouteMin));
            }
            else
            {
                float ceiling = AirAbove(map, b.Center.X, b.Top - 1) + b.Height;
                cx = DigTremorRules.LeadX(target.Center.X, PlayerVelocityX(world, target), warning, ceiling, DigRubble.FallFor(world).Gravity);
            }
            int count = DigTremorRules.HuntClusterSize(since, random);
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                int x = (int)MathF.Round(DigTremorRules.ClusterX(cx, i, count, width));
                if (!PickNear(map, x, b, width, height, out var cells, out var at)) continue;
                Enqueue(ref tremor, ref map, cells, at, warning + i * DigTremorRules.HuntClusterStagger, route ? "route" : "lead");
                placed++;
            }
            if (placed > 0) Console.WriteLine($"[dig-tremor] A cluster {tremor.Events}: {placed} drops at x={cx:0} (player {target.Center.X:0}, {(route ? "on the way to the lift" : "lead")})");
        }

        /// <summary>A ceiling over column x seen from the player's feet or middle (a few px to either side if that fails).</summary>
        private static bool PickNear(in DigWorldComponent map, int x, Rectangle player, int width, int height, out int[] cells, out Vector2 at)
        {
            foreach (int nudge in new[] { 0, 4, -4, 8, -8 })
                foreach (int fromY in new[] { player.Bottom - 1, player.Center.Y })
                    if (TryPickCeiling(map, x + nudge, fromY, player, width, height, 10, out cells, out at)) return true;
            cells = null;
            at = Vector2.Zero;
            return false;
        }

        // ---------------- B: MINE IS FAILING ----------------

        private static void RecordTrail(World world, ref DigTremorComponent tremor, float dt)
        {
            tremor.TrailTimer -= dt;
            if (tremor.TrailTimer > 0f) return;
            tremor.TrailTimer = DigTremorRules.TrailEvery;
            var target = DigCritterSystem.FindTarget(world);
            if (!target.Exists) return;
            tremor.Trail ??= new List<Vector2>();
            tremor.Trail.Add(target.Center);
            if (tremor.Trail.Count > DigTremorRules.TrailKeep) tremor.Trail.RemoveAt(0);
        }

        private static void StepFailing(World world, ref DigTremorComponent tremor, ref DigWorldComponent map, DigCritterSystem.Target target, float since, Random random)
        {
            if (tremor.SinceStart < tremor.NextDrop) return;
            tremor.NextDrop = tremor.SinceStart + DigTremorRules.FailInterval(since);
            RunFailure(world, ref tremor, ref map, target, random);
        }

        /// <summary>One B failure (sag / floor / refill, in <see cref="DigTremorRules.FailCycle"/> order) between the player and the lift.</summary>
        private static void RunFailure(World world, ref DigTremorComponent tremor, ref DigWorldComponent map, DigCritterSystem.Target target, Random random)
        {
            var kind = DigTremorRules.FailureAt(tremor.Events);
            tremor.Events++;
            Vector2 origin = RoutePoint(world, target.Center, random);
            List<(int[] Cells, Vector2 At)> pieces = null;
            bool ok = kind switch
            {
                DigFailureKind.Floor => TryFloor(map, origin, target.Bounds, random, out pieces) || TrySag(map, origin, target.Bounds, target.Center, random, out pieces),
                DigFailureKind.Refill => TryRefill(map, tremor.Trail, target.Bounds, target.Center, random, out pieces) || TrySag(map, origin, target.Bounds, target.Center, random, out pieces),
                _ => TrySag(map, origin, target.Bounds, target.Center, random, out pieces),
            };
            if (!ok) return;
            string label = pieces.Count > 1 ? "sag" : kind == DigFailureKind.Floor ? "floor" : kind == DigFailureKind.Refill ? "refill" : "sag";
            for (int i = 0; i < pieces.Count; i++)
            {
                float warning = label == "sag" ? DigTremorRules.SagDelay(i) : label == "floor" ? DigTremorRules.FloorWarning : DigTremorRules.RefillWarning;
                Enqueue(ref tremor, ref map, pieces[i].Cells, pieces[i].At, warning, label);
            }
            var center = pieces[0].At;
            DigCollapseFeedback.Creak(world, center, 120);
            DigCollapse.Shake(ref map, DigCollapse.GetState(world), center, DigTremorRules.FailShakeRadius);
            Console.WriteLine($"[dig-tremor] {DigTremorRules.Letter(tremor.Style)} failure {tremor.Events} ({label}): {pieces.Count} piece(s) from {center.X:0},{center.Y:0} (player {target.Center.X:0},{target.Center.Y:0})");
        }

        /// <summary>A point between the player and the lift (B picks its failures near it), at most <see cref="DigTremorRules.FailMaxDistance"/> away.</summary>
        private static Vector2 RoutePoint(World world, Vector2 player, Random random)
        {
            Vector2 p;
            if (TryGetLift(world, out var lift))
            {
                float t = DigTremorRules.FailRouteMin + (float)random.NextDouble() * (DigTremorRules.FailRouteMax - DigTremorRules.FailRouteMin);
                p = Vector2.Lerp(player, lift, t);
            }
            else p = player + new Vector2((random.Next(2) == 0 ? -1 : 1) * 80f, 0f);
            p += new Vector2((float)(random.NextDouble() * 2 - 1), (float)(random.NextDouble() * 2 - 1) * 0.5f) * DigTremorRules.FailRouteSpread;
            p = ClampTo(player, p, DigTremorRules.FailMaxDistance);
            return new Vector2(Math.Clamp(p.X, player.X - DigTremorRules.FailMaxDx, player.X + DigTremorRules.FailMaxDx),
                Math.Clamp(p.Y, player.Y - DigTremorRules.FailMaxDy, player.Y + DigTremorRules.FailMaxDy));
        }

        public static Vector2 ClampTo(Vector2 from, Vector2 p, float max)
        {
            var d = p - from;
            float len = d.Length();
            return len > max && len > 0f ? from + d * (max / len) : p;
        }

        /// <summary>Air near (x, y): the cell itself, else the nearest air up to 48 px up or down.</summary>
        private static bool FindAir(in DigWorldComponent map, int x, ref int y)
        {
            for (int k = 0; k <= 48; k++)
            {
                if (y - k > map.SurfaceY && !DigWorldUtils.IsSolid(map, x, y - k)) { y -= k; return true; }
                if (y + k < map.Height && !DigWorldUtils.IsSolid(map, x, y + k)) { y += k; return true; }
            }
            return false;
        }

        /// <summary>
        /// SAG: an open tunnel's ceiling near <paramref name="origin"/> (at least <see cref="DigTremorRules.SagMinAir"/> px of
        /// air from floor to ceiling), cut into pieces along the tunnel both ways, ordered from the piece furthest from the
        /// player to the nearest, so the collapse runs toward them (public for tests).
        /// </summary>
        public static bool TrySag(in DigWorldComponent map, Vector2 origin, Rectangle player, Vector2 playerCenter, Random random, out List<(int[] Cells, Vector2 At)> pieces)
        {
            pieces = null;
            for (int attempt = 0; attempt < 14; attempt++)
            {
                int x = (int)origin.X + random.Next(-24, 25), y = (int)origin.Y + random.Next(-16, 17);
                if (x < 2 || x >= map.Width - 2 || y <= map.SurfaceY || y >= map.Height) continue;
                if (!FindAir(map, x, ref y)) continue;
                int floor = y;
                while (floor < map.Height - 1 && !DigWorldUtils.IsSolid(map, x, floor + 1) && floor - y < 200) floor++;
                int ceil = y;
                while (ceil > map.SurfaceY + 4 && !DigWorldUtils.IsSolid(map, x, ceil - 1) && y - ceil < 200) ceil--;
                if (floor - ceil + 1 < DigTremorRules.SagMinAir || ceil <= map.SurfaceY + 4) continue;
                int under = ceil + 2;
                var found = new List<(int[] Cells, Vector2 At)>();
                if (TryPickCeiling(map, x, under, player, DigTremorRules.SagPieceWidth, DigTremorRules.SagDepth, 1, out var c0, out var a0)) found.Add((c0, a0));
                else continue;
                // Out along the tunnel both ways, alternating, while the ceiling goes on.
                bool leftOpen = true, rightOpen = true;
                for (int k = 1; found.Count < DigTremorRules.SagMaxPieces && (leftOpen || rightOpen); k++)
                {
                    foreach (int side in new[] { 1, -1 })
                    {
                        if (found.Count >= DigTremorRules.SagMaxPieces) break;
                        if (side > 0 ? !rightOpen : !leftOpen) continue;
                        int px = x + side * k * DigTremorRules.SagPieceWidth;
                        bool ok = false;
                        foreach (int fromY in new[] { under, under + 3, under - 3, under + 6 })
                        {
                            if (fromY <= map.SurfaceY || fromY >= map.Height || px < 0 || px >= map.Width || DigWorldUtils.IsSolid(map, px, fromY)) continue;
                            if (TryPickCeiling(map, px, fromY, player, DigTremorRules.SagPieceWidth, DigTremorRules.SagDepth, 1, out var c, out var a)) { found.Add((c, a)); ok = true; break; }
                        }
                        if (!ok) { if (side > 0) rightOpen = false; else leftOpen = false; }
                    }
                }
                if (found.Count < DigTremorRules.SagMinPieces) continue;
                found.Sort((p, q) => Vector2.DistanceSquared(q.At, playerCenter).CompareTo(Vector2.DistanceSquared(p.At, playerCenter)));
                pieces = found;
                return true;
            }
            return false;
        }

        /// <summary>FLOOR: a thin floor (at most <see cref="DigTremorRules.FloorMaxThickness"/> px) over a gap near <paramref name="origin"/> (public for tests).</summary>
        public static bool TryFloor(in DigWorldComponent map, Vector2 origin, Rectangle player, Random random, out List<(int[] Cells, Vector2 At)> pieces)
        {
            pieces = null;
            for (int attempt = 0; attempt < 14; attempt++)
            {
                int x = (int)origin.X + random.Next(-30, 31), y = (int)origin.Y + random.Next(-16, 17);
                if (x < 2 || x >= map.Width - 2 || y <= map.SurfaceY || y >= map.Height) continue;
                if (!FindAir(map, x, ref y)) continue;
                while (y < map.Height - 1 && !DigWorldUtils.IsSolid(map, x, y + 1)) y++;
                int top = y + 1, thick = 0;
                while (top + thick < map.Height && DigWorldUtils.IsSolid(map, x, top + thick) && thick <= DigTremorRules.FloorMaxThickness) thick++;
                if (thick > DigTremorRules.FloorMaxThickness || top + thick >= map.Height) continue;
                int gap = 0;
                while (top + thick + gap < map.Height && !DigWorldUtils.IsSolid(map, x, top + thick + gap) && gap < DigTremorRules.FloorMinGap) gap++;
                if (gap < DigTremorRules.FloorMinGap) continue;
                if (!TryCutBlock(map, x, top + thick - 1, player, DigTremorRules.FloorWidth, thick, out var cells, out var at)) continue;
                pieces = new List<(int[] Cells, Vector2 At)> { (cells, at) };
                return true;
            }
            return false;
        }

        /// <summary>REFILL: the ceiling over a tunnel the player passed through (their trail) comes down as a thick slab (public for tests).</summary>
        public static bool TryRefill(in DigWorldComponent map, List<Vector2> trail, Rectangle player, Vector2 playerCenter, Random random, out List<(int[] Cells, Vector2 At)> pieces)
        {
            pieces = null;
            if (trail == null || trail.Count == 0) return false;
            var candidates = new List<Vector2>();
            foreach (var p in trail)
            {
                float d = Vector2.Distance(p, playerCenter);
                if (d >= DigTremorRules.RefillMinDistance && d <= DigTremorRules.FailMaxDistance && MathF.Abs(p.Y - playerCenter.Y) <= DigTremorRules.FailMaxDy) candidates.Add(p);
            }
            for (int attempt = 0; attempt < 8 && candidates.Count > 0; attempt++)
            {
                var p = candidates[random.Next(candidates.Count)];
                int x = (int)p.X, y = (int)p.Y + 3;
                if (x < 0 || x >= map.Width || y < 0 || y >= map.Height || DigWorldUtils.IsSolid(map, x, y)) continue;
                if (!TryPickCeiling(map, x, y, player, DigTremorRules.RefillWidth, DigTremorRules.RefillDepth, 4, out var cells, out var at)) continue;
                pieces = new List<(int[] Cells, Vector2 At)> { (cells, at) };
                return true;
            }
            return false;
        }

        // ---------------- C: CAVE-IN FRONT ----------------

        /// <summary>Sets the front up: its direction (player toward the lift) and its start (behind the player, not past the level's far edge).</summary>
        public static void InitFront(ref DigTremorComponent tremor, in DigWorldComponent map, Vector2 player, Vector2? lift)
        {
            var l = lift ?? new Vector2(player.X, map.Height);
            var axis = DigTremorRules.FrontAxis(player, l);
            float far = float.MaxValue;
            foreach (var corner in new[] { new Vector2(0, map.SurfaceY), new Vector2(map.Width, map.SurfaceY), new Vector2(0, map.Height), new Vector2(map.Width, map.Height) })
                far = Math.Min(far, DigTremorRules.Along(corner, l, axis));
            tremor.FrontReady = true;
            tremor.FrontAxis = axis;
            tremor.FrontLift = l;
            tremor.FrontAt = Math.Min(-DigTremorRules.FrontStopShort, DigTremorRules.FrontStart(DigTremorRules.Along(player, l, axis), far));
        }

        private static void StepFront(World world, ref DigTremorComponent tremor, ref DigWorldComponent map, DigCritterSystem.Target target, float since, float dt, Random random)
        {
            if (!tremor.FrontReady)
            {
                InitFront(ref tremor, map, target.Center, TryGetLift(world, out var l) ? l : (Vector2?)null);
                Console.WriteLine($"[dig-tremor] C front starts {DigTremorRules.Along(target.Center, tremor.FrontLift, tremor.FrontAxis) - tremor.FrontAt:0} px behind the player, axis {tremor.FrontAxis.X:0.00},{tremor.FrontAxis.Y:0.00}");
            }
            tremor.FrontAt = DigTremorRules.AdvanceFront(tremor.FrontAt, since, dt);
            var axis = tremor.FrontAxis;
            var side = new Vector2(-axis.Y, axis.X);
            float playerAlong = DigTremorRules.Along(target.Center, tremor.FrontLift, axis);
            float playerSide = Vector2.Dot(target.Center - tremor.FrontLift, side);
            var liftAt = tremor.FrontLift;
            Vector2 Point(float along, float lateral) => liftAt + axis * along + side * lateral;

            // The line itself: a curtain of dust along it near the player.
            for (int i = 0; i < 2; i++)
            {
                var p = Point(tremor.FrontAt - (float)random.NextDouble() * 10f, playerSide + (float)(random.NextDouble() * 2 - 1) * DigTremorRules.FrontLateral);
                DigFeedbackUtils.EmitDust(world, p, new Color(150, 120, 96), 1);
            }
            tremor.FrontShakeTimer -= dt;
            if (tremor.FrontShakeTimer <= 0f)
            {
                tremor.FrontShakeTimer = DigTremorRules.FrontShakeEvery;
                DigCollapse.Shake(ref map, DigCollapse.GetState(world), Point(tremor.FrontAt, playerSide), DigTremorRules.FrontShakeRadius);
                float gap = playerAlong - tremor.FrontAt;
                if (gap < DigTremorRules.FrontCloseDistance) CameraShakeSystem.TriggerShake(world, gap < 0f ? 0.1f : 0.06f);
            }

            if (tremor.SinceStart < tremor.NextDrop) return;
            bool caught = playerAlong < tremor.FrontAt;
            if (caught)
            {
                tremor.NextDrop = tremor.SinceStart + DigTremorRules.FrontCaughtInterval;
                if (PickNear(map, (int)target.Center.X, target.Bounds, DigTremorRules.FrontCaughtWidth, DigTremorRules.FrontCaughtHeight, out var cells, out var at))
                    Enqueue(ref tremor, ref map, cells, at, DigTremorRules.FrontCaughtWarning, "caught");
                return;
            }
            tremor.NextDrop = tremor.SinceStart + DigTremorRules.FrontDropInterval;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                var p = Point(tremor.FrontAt - (float)random.NextDouble() * DigTremorRules.FrontBand, playerSide + (float)(random.NextDouble() * 2 - 1) * DigTremorRules.FrontLateral);
                int x = (int)p.X, y = (int)p.Y;
                if (x < 0 || x >= map.Width || y <= map.SurfaceY || y >= map.Height || DigWorldUtils.IsSolid(map, x, y)) continue;
                if (!TryPickCeiling(map, x, y, target.Bounds, DigTremorRules.FrontDropWidth, DigTremorRules.FrontDropHeight, 6, out var cells, out var at)) continue;
                Enqueue(ref tremor, ref map, cells, at, DigTremorRules.FrontDropWarning, "front");
                return;
            }
        }

        /// <summary>The front for the HUD: where it is and how far behind the player (negative = the player is caught).</summary>
        public static bool TryGetFront(World world, out DigTremorComponent tremor, out float playerGap)
        {
            playerGap = 0f;
            foreach (var e in world.Query<DigTremorComponent>())
            {
                tremor = world.GetComponent<DigTremorComponent>(e);
                if (!DigTremorRules.HasFront(tremor.Style) || !tremor.FrontReady || tremor.Phase != DigTremorPhase.Falling) return false;
                var target = DigCritterSystem.FindTarget(world);
                if (target.Exists) playerGap = DigTremorRules.Along(target.Center, tremor.FrontLift, tremor.FrontAxis) - tremor.FrontAt;
                return true;
            }
            tremor = default;
            return false;
        }

        private static string FrontWristText(World world, in DigTremorComponent t)
        {
            if (t.Phase == DigTremorPhase.Warning || !TryGetFront(world, out _, out float gap)) return "CAVE-IN COMING: GET TO THE LIFT";
            return gap < 0f ? "INSIDE THE CAVE-IN: GET AHEAD OF IT" : $"CAVE-IN {DigBiomes.Metres(gap)}M BEHIND: GET TO THE LIFT";
        }

        private static float FrontEdgeDust(World world, in DigTremorComponent t)
        {
            if (!TryGetFront(world, out _, out float gap)) return 0.55f;
            if (gap < 0f) return 1f;
            if (t.Style == DigTremorStyle.CaveIn) return Math.Clamp(1f - gap / DigCaveInRules.CaveGaugeRange, 0.2f, 0.8f);
            return Math.Clamp(1f - gap / 240f, 0.3f, 0.95f);
        }
    }
}
