using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.UI.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigHudSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public void Update(World world)
        {
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            int gold = 0;
            int iron = 0;
            int depth = 0;
            int debtPaid = 0;
            int debtTarget = 0;
            DigToolType tool = DigToolType.Pickaxe;
            bool inventoryOpen = false;
            string inventoryText = string.Empty;
            string contextText = string.Empty;
            Rectangle playerBounds = Rectangle.Empty;

            foreach (var entity in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                if ((keyboard.IsKeyDown(Keys.Tab) && _previousKeyboard.IsKeyUp(Keys.Tab)) ||
                    (gamePad.IsConnected && gamePad.Buttons.Back == ButtonState.Pressed && _previousGamePad.Buttons.Back == ButtonState.Released))
                {
                    player.InventoryOpen = !player.InventoryOpen;
                    world.AddComponent(entity, player);
                }

                gold = player.Gold;
                iron = player.Iron;
                debtPaid = player.DebtPaid;
                debtTarget = player.DebtTarget;
                depth = (int)position.Value.Y;
                tool = player.SelectedTool;
                inventoryOpen = player.InventoryOpen;
                playerBounds = DigWorldUtils.GetBounds(position, collider);
                inventoryText = BuildInventoryText(player);
                break;
            }

            contextText = FindContextText(world, playerBounds);

            foreach (var entity in world.Query<DigHudLabelComponent, UITextComponent>())
            {
                var label = world.GetComponent<DigHudLabelComponent>(entity);
                var text = world.GetComponent<UITextComponent>(entity);
                switch (label.Kind)
                {
                    case DigHudLabelKind.Gold:
                        text.Text = $"Gold: {gold}";
                        break;
                    case DigHudLabelKind.Iron:
                        text.Text = $"Iron: {iron}";
                        break;
                    case DigHudLabelKind.Depth:
                        text.Text = $"Depth: {depth}";
                        break;
                    case DigHudLabelKind.Tool:
                        text.Text = $"Tool: {tool}";
                        break;
                    case DigHudLabelKind.Debt:
                        text.Text = $"Debt: {debtPaid}/{debtTarget}";
                        break;
                    case DigHudLabelKind.Context:
                        text.Text = contextText;
                        break;
                    case DigHudLabelKind.Inventory:
                        text.Text = inventoryOpen ? inventoryText : string.Empty;
                        break;
                    case DigHudLabelKind.Help:
                        text.Text = "Q/E or L1/R1 tool  A/D move  Space jump  Click/RT use  F/X interact  Tab/View inventory";
                        break;
                }
                world.AddComponent(entity, text);
            }

            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }

        private static string BuildInventoryText(DigPlayerComponent player)
        {
            string drill = player.HasDrillMod ? "owned" : "none";
            string bombs = player.HasBombPack ? "owned" : "none";
            string suit = player.HasReinforcedSuit ? "owned" : "none";
            return "+--------------------+\n" +
                   "| Inventory          |\n" +
                   $"| Drill Mod: {drill,-7} |\n" +
                   $"| Bomb Pack: {bombs,-7} |\n" +
                   $"| Reinforced: {suit,-7} |\n" +
                   $"| Gold: {player.Gold,-4} Iron: {player.Iron,-4} |\n" +
                   "+--------------------+";
        }

        private static string FindContextText(World world, Rectangle playerBounds)
        {
            foreach (var entity in world.Query<DigShopItemComponent, PositionComponent, ColliderComponent>())
            {
                var item = world.GetComponent<DigShopItemComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(entity), world.GetComponent<ColliderComponent>(entity));
                var interactionBounds = new Rectangle(bounds.X - 8, bounds.Y - 10, bounds.Width + 16, bounds.Height + 20);
                if (!interactionBounds.Intersects(playerBounds))
                    continue;

                string state = item.Purchased ? "sold" : $"{item.Cost} gold";
                return $"[F/X] {GetItemName(item.Type)} - {state}";
            }

            foreach (var entity in world.Query<DigDepositPointComponent, PositionComponent, ColliderComponent>())
            {
                var deposit = world.GetComponent<DigDepositPointComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(entity), world.GetComponent<ColliderComponent>(entity));
                var interactionBounds = new Rectangle(bounds.X - 10, bounds.Y - 10, bounds.Width + 20, bounds.Height + 20);
                if (!interactionBounds.Intersects(playerBounds))
                    continue;

                return deposit.IsSurface ? "[F/X] Surface terminal - deposit all carried gold" : "[F/X] Relay terminal - deposit all carried gold at 80% value";
            }

            return string.Empty;
        }

        private static string GetItemName(DigShopItemType type)
        {
            return type switch
            {
                DigShopItemType.DrillMod => "Drill Mod",
                DigShopItemType.BombPack => "Bomb Pack",
                DigShopItemType.ReinforcedSuit => "Reinforced Suit",
                _ => type.ToString()
            };
        }
    }
}
