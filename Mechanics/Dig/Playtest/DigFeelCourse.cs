using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// The movement/digging test course (scenario key <c>feel</c>, bot <c>feel</c>): stamped into a run map at
    /// <see cref="Origin"/>, the same on every build, so before/after footage shows the same moves. Rooms (local
    /// coordinates, 280 x 110): a bumpy hall with a hill (walk), a bedrock lip and a one-pixel stalactite to jump into
    /// (corner correction), a 12 px ledge (late jump), a dirt wall (dig sideways), a dirt floor over a lower hall (dig
    /// down), a stone wall (drill) and a tall room with a ledge (grapple). Enemies are removed; the lantern is wide.
    /// </summary>
    public static class DigFeelCourse
    {
        public static readonly Point Origin = new Point(180, 60);
        public const int Width = 280, Height = 110;

        /// <summary>Local floor rows (first solid row under each spot).</summary>
        public const int HallFloor = 60, LedgeTop = 48, Room3Floor = 48, LowerFloor = 105;

        public static void Build(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var map)) return;

            Fill(ref map, 0, 0, Width - 1, Height - 1, DigCellType.Rock);
            // Dirt where the bot digs: the wall into room 3 and the floor between room 3 and the lower hall.
            Fill(ref map, 176, 8, 205, 47, DigCellType.Dirt);
            Fill(ref map, 206, 48, 252, 79, DigCellType.Dirt);
            // Hall (rooms 1+2): bumps on the left, lip + stalactite, 12 px ledge on the right.
            Fill(ref map, 4, 20, 95, HallFloor - 1, DigCellType.Empty);
            Fill(ref map, 96, 8, 175, HallFloor - 1, DigCellType.Empty);
            int[] bumps = { 1, 0, 2, 0, 0, 1, 3, 3, 0, 1, 0, 2, 2, 0, 1, 0 };
            for (int x = 12; x < 52; x++)
            {
                int h = bumps[((x - 12) / 3) % bumps.Length];
                if (h > 0) Fill(ref map, x, HallFloor - h, x, HallFloor - 1, DigCellType.Rock);
            }
            for (int x = 52; x <= 74; x++)
            {
                int h = x <= 66 ? (x - 52) / 2 : Math.Max(0, 7 - (x - 66));
                if (h > 0) Fill(ref map, x, HallFloor - h, x, HallFloor - 1, DigCellType.Rock);
            }
            for (int x = 78; x < 94; x += 5)
                Fill(ref map, x, HallFloor - 1 - (x / 5) % 2, x + 1, HallFloor - 1, DigCellType.Rock);
            Fill(ref map, 88, 20, 88, 43, DigCellType.Bedrock);   // one-pixel stalactite (tip at row 43)
            Fill(ref map, 104, 8, 113, 40, DigCellType.Bedrock);  // overhang lip (bottom row 40)
            Fill(ref map, 140, LedgeTop, 175, HallFloor - 1, DigCellType.Rock); // 12 px ledge
            // Room 3 (beyond the dirt wall), floor of dirt over the lower hall.
            Fill(ref map, 206, 20, 250, Room3Floor - 1, DigCellType.Empty);
            // Lower hall: tall on the left (grapple), a ledge on the far left, a stone wall to drill on the right.
            Fill(ref map, 150, 80, 272, LowerFloor - 1, DigCellType.Empty);
            Fill(ref map, 150, 64, 202, 79, DigCellType.Empty);
            Fill(ref map, 150, 85, 165, LowerFloor - 1, DigCellType.Rock);
            Fill(ref map, 236, 80, 251, LowerFloor - 1, DigCellType.Stone);
            world.AddComponent(worldEntity, map);

            // Clear the course of enemies and pickups; widen the lantern so footage reads.
            var region = new Rectangle(Origin.X - 40, Origin.Y - 40, Width + 80, Height + 80);
            var remove = new List<Entity>();
            foreach (var e in world.Query<DigEnemyComponent>()) remove.Add(e);
            foreach (var e in world.Query<DigResourceBarComponent, PositionComponent>())
                if (region.Contains(world.GetComponent<PositionComponent>(e).Value.ToPoint())) remove.Add(e);
            foreach (var e in remove) world.RemoveEntity(e);
            foreach (var e in world.Query<DigPlayerComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(e);
                player.LanternRadius = 140f;
                world.AddComponent(e, player);
            }
        }

        /// <summary>World position for a player whose hitbox's left column is local <paramref name="localX"/> and who stands on local floor row <paramref name="floorRow"/>.</summary>
        public static Vector2 Stand(int localX, int floorRow, int hitboxHeight) => new Vector2(Origin.X + localX, Origin.Y + floorRow - hitboxHeight);

        public static Vector2 World(float localX, float localY) => new Vector2(Origin.X + localX, Origin.Y + localY);

        /// <summary>Puts the player at <paramref name="at"/> at rest (and snaps the camera there).</summary>
        public static void Warp(World world, Entity player, Vector2 at)
        {
            world.AddComponent(player, new PositionComponent(at.X, at.Y));
            world.AddComponent(player, new VelocityComponent(0f, 0f));
            var dig = world.GetComponent<DigPlayerComponent>(player);
            dig.Remainder = Vector2.Zero;
            dig.GrappleAttached = false;
            dig.PreviousVelocityY = 0f;
            dig.FallStartY = at.Y;
            world.AddComponent(player, dig);
            foreach (var e in world.Query<DigCameraComponent>())
            {
                var cam = world.GetComponent<DigCameraComponent>(e);
                cam.Initialized = false;
                world.AddComponent(e, cam);
            }
        }

        private static void Fill(ref DigWorldComponent map, int x0, int y0, int x1, int y1, DigCellType cell)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    DigWorldUtils.SetCell(ref map, Origin.X + x, Origin.Y + y, cell);
        }
    }
}
