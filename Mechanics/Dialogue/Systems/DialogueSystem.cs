using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Dialogue.Components;

namespace ECS_Base.Mechanics.Dialogue.Systems
{
    public class DialogueSystem
    {
        private KeyboardState _previousKeyboard;

        public void Update(World world, float deltaTime)
        {
            var currentKeyboard = InputDevices.Keyboard();
            bool interactPressed = (currentKeyboard.IsKeyDown(Keys.E) && !_previousKeyboard.IsKeyDown(Keys.E)) ||
                                  (currentKeyboard.IsKeyDown(Keys.F) && !_previousKeyboard.IsKeyDown(Keys.F)) ||
                                  (currentKeyboard.IsKeyDown(Keys.Enter) && !_previousKeyboard.IsKeyDown(Keys.Enter));

            // Find active player position
            Vector2 playerPos = Vector2.Zero;
            bool foundPlayer = false;

            foreach (var playerEntity in world.Query<PlayerComponent, PositionComponent>())
            {
                if (world.TryGetComponent<PositionComponent>(playerEntity, out var pos))
                {
                    playerPos = pos.Value;
                    foundPlayer = true;
                    break;
                }
            }

            if (!foundPlayer)
            {
                _previousKeyboard = currentKeyboard;
                return;
            }

            // Check dialogue entities
            foreach (var npcEntity in world.Query<DialogueComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<DialogueComponent>(npcEntity, out var dialogue) ||
                    !world.TryGetComponent<PositionComponent>(npcEntity, out var npcPos))
                    continue;

                float distance = Vector2.Distance(playerPos, npcPos.Value);
                bool inRange = distance <= dialogue.TriggerRadius;

                if (inRange)
                {
                    if (!dialogue.IsActive && interactPressed)
                    {
                        dialogue.IsActive = true;
                        dialogue.CurrentLine = 0;
                        dialogue.IsCompleted = false;
                        world.AddComponent(npcEntity, dialogue);
                    }
                    else if (dialogue.IsActive && interactPressed)
                    {
                        if (dialogue.HasNextPage)
                        {
                            dialogue.CurrentLine++;
                            world.AddComponent(npcEntity, dialogue);
                        }
                        else
                        {
                            dialogue.IsActive = false;
                            dialogue.IsCompleted = true;
                            world.AddComponent(npcEntity, dialogue);
                        }
                    }
                }
                else if (dialogue.IsActive)
                {
                    // Player walked away; close dialogue
                    dialogue.IsActive = false;
                    world.AddComponent(npcEntity, dialogue);
                }
            }

            _previousKeyboard = currentKeyboard;
        }
    }
}
