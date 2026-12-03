using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Interactive.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class CampfireSystem
    {
        private KeyboardState _previousKeyboard;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            bool restKeyPressed = (keyboard.IsKeyDown(Keys.E) && !_previousKeyboard.IsKeyDown(Keys.E));

            foreach (var campfireEntity in world.Query<CampfireComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(campfireEntity, out var firePos) ||
                    !world.TryGetComponent<CampfireComponent>(campfireEntity, out var fire))
                    continue;

                foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, StaminaComponent>())
                {
                    if (!world.TryGetComponent<PositionComponent>(playerEntity, out var playerPos) ||
                        !world.TryGetComponent<StaminaComponent>(playerEntity, out var stamina))
                        continue;

                    float dist = Vector2.Distance(playerPos.Value, firePos.Value);
                    if (dist <= fire.Radius && restKeyPressed)
                    {
                        // Instantly refill all feather stamina
                        stamina.CurrentStamina = stamina.MaxStamina;
                        world.AddComponent(playerEntity, stamina);
                    }
                }
            }

            _previousKeyboard = keyboard;
        }
    }
}
