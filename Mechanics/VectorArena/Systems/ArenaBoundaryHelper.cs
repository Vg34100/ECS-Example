using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public static class ArenaBoundaryHelper
    {
        public static void CreateBoundaries(World world, Rectangle arena)
        {
            RemoveBoundaries(world);
            CreateBoundary(world, arena.Left - 16, arena.Top - 16, arena.Width + 32, 16);
            CreateBoundary(world, arena.Left - 16, arena.Bottom, arena.Width + 32, 16);
            CreateBoundary(world, arena.Left - 16, arena.Top, 16, arena.Height);
            CreateBoundary(world, arena.Right, arena.Top, 16, arena.Height);
        }

        public static void RemoveBoundaries(World world)
        {
            foreach (var entity in world.Query<ArenaBoundaryWallComponent>().ToList())
            {
                world.RemoveEntity(entity);
            }
        }

        private static void CreateBoundary(World world, int x, int y, int width, int height)
        {
            var wall = world.CreateEntity();
            world.AddComponent(wall, new ArenaBoundaryWallComponent());
            world.AddComponent(wall, new PositionComponent(x, y));
            world.AddComponent(wall, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(wall, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(53, 67, 84), new Vector2(width, height)));
        }
    }
}
