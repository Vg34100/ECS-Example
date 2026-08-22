using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Camera3D.Systems;
using ECS_Base.Mechanics.Collision3D.Components;
using ECS_Base.Mechanics.Collision3D.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement3D.Components;
using ECS_Base.Mechanics.Movement3D.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Rendering3D.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.GameConfigs.Showcases
{
    public class Programmatic3DConfig : IGameConfig
    {
        public string Name => "Programmatic 3D";

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            systemManager.AddSystem(new PlayerInput3DSystem());
            systemManager.AddSystem(new Collision3DSystem());
            systemManager.AddSystem(new Camera3DSystem());
            systemManager.AddSystem(new Render3DSystem(game.GraphicsDevice));

            var player = world.CreateEntity();
            world.AddComponent(player, new PlayerComponent(moveSpeed: 6f, jumpForce: 8f));
            world.AddComponent(player, new Transform3DComponent(new Vector3(0f, 0.5f, 0f)));
            world.AddComponent(player, new CharacterController3DComponent(moveSpeed: 6f, jumpSpeed: 8f, gravity: 22f));
            world.AddComponent(player, new Collider3DComponent(new Vector3(0.45f, 0.5f, 0.45f), isStatic: false));
            world.AddComponent(player, new Primitive3DComponent(Primitive3DType.Cube, new Color(70, 140, 240), new Vector3(0.9f, 1f, 0.9f)));

            var camera = world.CreateEntity();
            world.AddComponent(camera, new Camera3DComponent(player.Id, distance: 12f));

            SpawnFloor(world);
            SpawnBlock(world, new Vector3(4f, 0.5f, 0f), new Vector3(2f, 1f, 2f), new Color(180, 120, 70));
            SpawnBlock(world, new Vector3(8f, 1.5f, -3f), new Vector3(2f, 3f, 2f), new Color(150, 180, 90));
            SpawnBlock(world, new Vector3(-5f, 1f, 4f), new Vector3(3f, 2f, 3f), new Color(130, 110, 90));
            SpawnBlock(world, new Vector3(0f, 0.25f, 8f), new Vector3(6f, 0.5f, 2f), new Color(210, 190, 120));
        }

        private static void SpawnFloor(World world)
        {
            var floor = world.CreateEntity();
            world.AddComponent(floor, new Transform3DComponent(new Vector3(0f, -0.5f, 0f)));
            world.AddComponent(floor, new Collider3DComponent(new Vector3(20f, 0.5f, 20f), isStatic: true));
            world.AddComponent(floor, new Primitive3DComponent(Primitive3DType.Cube, new Color(70, 120, 70), new Vector3(40f, 1f, 40f)));
        }

        private static void SpawnBlock(World world, Vector3 position, Vector3 size, Color color)
        {
            var block = world.CreateEntity();
            world.AddComponent(block, new Transform3DComponent(position));
            world.AddComponent(block, new Collider3DComponent(size * 0.5f, isStatic: true));
            world.AddComponent(block, new Primitive3DComponent(Primitive3DType.Cube, color, size));
        }
    }
}
