using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Playtest;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// Pilferer test course (scenario key <c>thiefcourse</c>, bot <c>thief</c>), stamped at <see cref="Origin"/> so
    /// before/after footage shows the same rock. Local 320 x 140: an upper hall (floor row 60) with a raised ledge on
    /// the right (floor row 50, a 10 px step), a 12 px shaft in the middle down to a lower tunnel (floor row 110) that
    /// ends in a dead end on the left. Enemies elsewhere are removed. Footage only.
    /// </summary>
    public static class DigThiefCourse
    {
        public static readonly Point Origin = new Point(170, 64);
        public const int Width = 320, Height = 140;
        public const int HallFloor = 60, LedgeFloor = 50, TunnelFloor = 110;
        public const int ShaftLeft = 120, ShaftRight = 131;

        public static void Build(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var map)) return;
            Fill(ref map, 0, 0, Width - 1, Height - 1, DigCellType.Rock);
            Fill(ref map, 8, 30, 311, HallFloor - 1, DigCellType.Empty);        // upper hall
            Fill(ref map, 220, LedgeFloor, 311, HallFloor - 1, DigCellType.Rock); // raised ledge on the right
            Fill(ref map, ShaftLeft, HallFloor, ShaftRight, TunnelFloor - 1, DigCellType.Empty); // shaft
            Fill(ref map, 20, 92, 262, TunnelFloor - 1, DigCellType.Empty);      // lower tunnel (dead end at x 20)
            world.AddComponent(worldEntity, map);

            foreach (var e in world.Query<DigEnemyComponent>().ToList()) world.RemoveEntity(e);
            foreach (var e in world.Query<DigPlayerComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(e);
                player.LanternRadius = 160f;
                world.AddComponent(e, player);
            }
        }

        public static Vector2 Stand(int localX, int floorRow, int hitboxHeight) => new Vector2(Origin.X + localX, Origin.Y + floorRow - hitboxHeight);
        public static Vector2 World(float localX, float localY) => new Vector2(Origin.X + localX, Origin.Y + localY);

        private static void Fill(ref DigWorldComponent map, int x0, int y0, int x1, int y1, DigCellType cell)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    DigWorldUtils.SetCell(ref map, Origin.X + x, Origin.Y + y, cell);
        }
    }

    /// <summary>
    /// Bot <c>thief</c> on <see cref="DigThiefCourse"/>: two 13 s beats. 1 the miner (150 gold) is in the upper hall
    /// below a pilferer on the raised ledge, walks to the shaft, drops down it and waits in the lower tunnel (the
    /// pilferer has to come off the ledge and down the shaft). 2 a pilferer starts in the lower tunnel beside the miner, steals and runs; the
    /// miner chases it swinging the pickaxe (the tunnel's only way out is up the shaft). Logs <c>[dig-thief]</c> lines.
    /// </summary>
    public sealed class DigThiefBot
    {
        public const float Beat = 13f;
        private int _beat = -1;
        private float _beatStart, _nextLog;

        public DigThiefBot() { DigCritterSystem.ThiefLog = line => Console.WriteLine("[dig-thief] " + line); }

        public void Step(World world, float runTime, float dt, BotInput input)
        {
            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>()) { player = e; break; }
            if (player == null) return;
            var collider = world.GetComponent<ColliderComponent>(player);
            int h = collider.Bounds.Height;
            int beat = (int)(runTime / Beat);
            if (beat != _beat)
            {
                _beat = beat;
                _beatStart = runTime;
                foreach (var e in world.Query<DigThiefComponent>().ToList()) world.RemoveEntity(e);
                var dig0 = world.GetComponent<DigPlayerComponent>(player);
                dig0.Gold = Math.Min(dig0.CarryCap, 150);
                dig0.Facing = beat % 2 == 0 ? 1 : -1;
                world.AddComponent(player, dig0);
                if (beat % 2 == 0)
                {
                    DigFeelCourse.Warp(world, player, DigThiefCourse.Stand(180, DigThiefCourse.HallFloor, h));
                    DigCritterFactory.Spawn(world, DigEnemyKind.Thief, DigThiefCourse.World(262, DigThiefCourse.LedgeFloor), 1f);
                }
                else
                {
                    DigFeelCourse.Warp(world, player, DigThiefCourse.Stand(200, DigThiefCourse.TunnelFloor, h));
                    DigCritterFactory.Spawn(world, DigEnemyKind.Thief, DigThiefCourse.World(178, DigThiefCourse.TunnelFloor), 1f);
                }
                Console.WriteLine($"[dig-thief] beat {beat + 1} at {runTime:0.0}s");
                return;
            }

            float t = runTime - _beatStart;
            var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(player), collider);
            var pos = new Vector2(bounds.Center.X, bounds.Center.Y);
            Vector2? thief = null;
            foreach (var e in world.Query<DigThiefComponent, PositionComponent, ColliderComponent>())
            {
                var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                thief = new Vector2(b.Center.X, b.Center.Y);
            }
            Vector2 aim = new Vector2(1f, 0f);
            bool swing = false;
            if (beat % 2 == 0)
            {
                if (t > 1.5f)
                {
                    // To the shaft, down it, then left along the lower tunnel.
                    float goalX = pos.Y < DigThiefCourse.World(0, DigThiefCourse.HallFloor).Y ? DigThiefCourse.World(125, 0).X : DigThiefCourse.World(70, 0).X;
                    if (MathF.Abs(pos.X - goalX) > 2f) input.Hold(pos.X < goalX ? Keys.D : Keys.A, true);
                }
            }
            else if (thief.HasValue && t > 1.2f)
            {
                // Chase the pilferer and swing at it when close.
                var d = thief.Value - pos;
                if (MathF.Abs(d.X) > 6f) input.Hold(d.X > 0 ? Keys.D : Keys.A, true);
                aim = d;
                swing = d.Length() < 18f;
            }
            if (aim.LengthSquared() < 0.01f) aim = Vector2.UnitX;
            aim.Normalize();
            input.MousePosition = CameraSystem.WorldToScreen(world, pos + aim * 30f);
            var dig = world.GetComponent<DigPlayerComponent>(player);
            if (dig.SelectedTool != DigToolType.Pickaxe && ((int)(runTime * 10f)) % 2 == 0) input.Tap(Keys.E);
            if (swing && dig.SelectedTool == DigToolType.Pickaxe) input.LeftButton = ((int)(runTime * 8f)) % 2 == 0;

            if (runTime >= _nextLog)
            {
                _nextLog = runTime + 0.5f;
                string at = thief.HasValue ? $"({thief.Value.X - DigThiefCourse.Origin.X:0},{thief.Value.Y - DigThiefCourse.Origin.Y:0})" : "gone";
                string state = "-";
                foreach (var e in world.Query<DigThiefComponent>()) { var th = world.GetComponent<DigThiefComponent>(e); state = $"{th.State} dir={th.Walk.Direction} stolen={th.Stolen}"; }
                Console.WriteLine($"[dig-thief] t={t:0.0} miner=({pos.X - DigThiefCourse.Origin.X:0},{pos.Y - DigThiefCourse.Origin.Y:0}) gold={dig.Gold} thief={at} {state}");
            }
        }
    }
}
