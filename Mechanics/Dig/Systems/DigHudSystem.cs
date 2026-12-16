using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.UI.Components;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigHudSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;
        private readonly System.Func<DigMetaState> _meta;

        public DigHudSystem(System.Func<DigMetaState> meta = null) { _meta = meta; }

        public void Update(World world)
        {
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            int gold = 0;
            int iron = 0;
            int depth = 0;
            int carryCap = 0;
            DigToolType tool = DigToolType.Pickaxe;
            int bombs = 0, props = 0;
            bool inventoryOpen = false;
            string inventoryText = string.Empty;
            string contextText = string.Empty;
            Rectangle playerBounds = Rectangle.Empty;
            bool modalOpen = false;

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
                carryCap = player.CarryCap;
                depth = (int)position.Value.Y;
                tool = player.SelectedTool;
                bombs = player.Bombs;
                props = player.Supports;
                inventoryOpen = player.InventoryOpen;
                playerBounds = DigWorldUtils.GetBounds(position, collider);
                inventoryText = BuildInventoryText(player);
                break;
            }

            foreach (var entity in world.Query<UIModalStateComponent>())
            {
                var modal = world.GetComponent<UIModalStateComponent>(entity);
                if (modal.ScreenId != "Shop") continue;
                modalOpen = modal.IsOpen;
                break;
            }

            contextText = FindContextText(world, playerBounds, modalOpen, gold > 0 || iron > 0);

            foreach (var entity in world.Query<DigHudLabelComponent, UITextComponent>())
            {
                var label = world.GetComponent<DigHudLabelComponent>(entity);
                var text = world.GetComponent<UITextComponent>(entity);
                switch (label.Kind)
                {
                    case DigHudLabelKind.Gold:
                        text.Text = string.Empty;
                        break;
                    case DigHudLabelKind.Iron:
                        text.Text = string.Empty;
                        break;
                    case DigHudLabelKind.Depth:
                        text.Text = string.Empty;
                        break;
                    case DigHudLabelKind.Tool:
                        text.Text = string.Empty;
                        break;
                    case DigHudLabelKind.Debt:
                        text.Text = string.Empty;
                        break;
                    case DigHudLabelKind.Context:
                        text.Text = string.Empty;
                        break;
                    case DigHudLabelKind.Inventory:
                        text.Text = string.Empty;
                        break;
                    case DigHudLabelKind.Help:
                        text.Text = string.Empty;
                        break;
                }
                world.AddComponent(entity, text);
            }

            UpdateResourceDisplays(world, gold, iron, carryCap);
            UpdateToolPalette(world, tool, bombs, props);
            UpdateContextPrompt(world, contextText, modalOpen);
            UpdateMenuAndInventory(world, inventoryOpen, inventoryText, modalOpen);

            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }

        private static string BuildInventoryText(DigPlayerComponent player)
        {
            string drill = player.DrillCutsStone ? "hardened" : (player.HasDrillMod ? "modded" : "basic");
            string bombs = player.HasBombPack ? "owned" : "none";
            string suit = player.HasReinforcedSuit ? "owned" : "none";
            return "+--------------------+\n" +
                   "| Inventory          |\n" +
                   $"| Drill Mod: {drill,-7} |\n" +
                   $"| Bombs: {player.Bombs,-7} |\n" +
                   $"| Reinforced: {suit,-7} |\n" +
                   $"| Gold: {player.Gold,-4} Iron: {player.Iron,-4} |\n" +
                   "+--------------------+";
        }

        private static string FindContextText(World world, Rectangle playerBounds, bool modalOpen, bool carrying)
        {
            if (modalOpen)
                return string.Empty;

            // CONTRACT site lift (DigContractSystem): the cage banks, the interact key twice leaves.
            if (DigContractSystem.TryGet(world, out _, out _, out _, out var contract))
            {
                if (DigShiftSystem.NearLift(world, playerBounds) && !NearShopItem(world, playerBounds))
                {
                    var player = world.Query<DigPlayerComponent>().Select(e => world.GetComponent<DigPlayerComponent>(e)).FirstOrDefault();
                    return DigContractRules.LiftPrompt(contract.State, player, contract.LeaveArmed > 0f);
                }
            }
            // Shift lift (DigShiftSystem opens its panel on F).
            else if (DigShiftSystem.TryGetLevel(world, out _, out var level))
            {
                if (level.PanelOpen || level.Leaving) return string.Empty;
                if (DigShiftSystem.NearLift(world, playerBounds))
                    return level.Last ? "SHIFT LIFT\nCLOCK OUT: SHIFT COMPLETE"
                        : level.Station ? "STATION LIFT\nCLOCK OUT, GO DEEPER, REFUEL, PATCH UP"
                        : "SHAFT LIFT\nCLOCK OUT OR GO DEEPER";
            }

            // Same priority as DigShopSystem: banking first, then the shop.
            foreach (var entity in world.Query<DigDepositPointComponent, PositionComponent, ColliderComponent>())
            {
                var deposit = world.GetComponent<DigDepositPointComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(entity), world.GetComponent<ColliderComponent>(entity));
                var interactionBounds = new Rectangle(bounds.X - 10, bounds.Y - 10, bounds.Width + 20, bounds.Height + 20);
                if (!interactionBounds.Intersects(playerBounds) || (!deposit.IsSurface && !carrying))
                    continue; // an empty-handed player at a relay inside a shop outpost browses the shop

                DigWorldUtils.TryGetRun(world, out _, out var run);
                if (deposit.IsSurface)
                    return run.Mode switch
                    {
                        DigMode.Dive => "Surface lift\nNo way back in a dive",
                        DigMode.Contract => "EXTRACT\nNeeds the gold quota",
                        _ => "EXTRACT  (end shift)\nBanks 100% + objective reward",
                    };
                return $"Bank gold and iron\nRelay pays {(int)System.MathF.Round(deposit.ConversionRate * 100f)}% of gold";
            }

            foreach (var entity in world.Query<DigShopItemComponent, PositionComponent, ColliderComponent>())
            {
                var item = world.GetComponent<DigShopItemComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(entity), world.GetComponent<ColliderComponent>(entity));
                var interactionBounds = new Rectangle(bounds.X - 8, bounds.Y - 10, bounds.Width + 16, bounds.Height + 20);
                if (!interactionBounds.Intersects(playerBounds))
                    continue;

                if (item.Purchased)
                    return $"Browse wares\n{GetItemName(item.Type)} is sold";

                return $"Browse wares\n{GetItemName(item.Type)}  {item.Cost} gold";
            }

            return string.Empty;
        }

        private static bool NearShopItem(World world, Rectangle playerBounds)
        {
            foreach (var e in world.Query<DigShopItemComponent, PositionComponent, ColliderComponent>())
            {
                var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                b.Inflate(12, 12);
                if (b.Intersects(playerBounds)) return true;
            }
            return false;
        }

        private void UpdateResourceDisplays(World world, int gold, int iron, int carryCap)
        {
            DigWorldUtils.TryGetRun(world, out _, out var run);
            var meta = _meta?.Invoke();
            foreach (var entity in world.Query<UIResourceDisplayComponent>().ToList())
            {
                var display = world.GetComponent<UIResourceDisplayComponent>(entity);
                switch (display.Icon)
                {
                    case UIIconType.Coin:
                        display.Value = $"{gold}/{carryCap}";
                        display.AccentColor = gold >= carryCap && carryCap > 0 ? new Color(255, 120, 90) : new Color(232, 190, 82);
                        break;
                    case UIIconType.Iron:
                        display.Value = iron.ToString();
                        display.Visible = run.Mode == DigMode.Main;
                        break;
                    case UIIconType.Debt:
                        if (run.Mode == DigMode.Contract) { display.Label = "Quota"; display.Value = $"{run.GoldBanked}/{run.Quota}"; }
                        else if (run.Mode == DigMode.Dive) { display.Label = "Best"; display.Value = $"{meta?.DiveBestMetres ?? 0} m"; }
                        else { display.Label = "Debt"; display.Value = meta != null ? $"{meta.DebtPaid}/{meta.DebtTotal}" : "0/0"; }
                        break;
                }
                world.AddComponent(entity, display);
            }
        }

        private static void UpdateToolPalette(World world, DigToolType selectedTool, int bombs, int props)
        {
            foreach (var entity in world.Query<UIToolPaletteComponent>())
            {
                var palette = world.GetComponent<UIToolPaletteComponent>(entity);
                palette.SelectedIndex = selectedTool switch
                {
                    DigToolType.Pickaxe => 0,
                    DigToolType.Drill => 1,
                    DigToolType.Grapple => 2,
                    DigToolType.Bomb => 3,
                    _ => 0
                };
                // Counts in the slot corners: bombs, and props (the prop slot is not a tool: R puts one up).
                if (palette.Icons != null && palette.Icons.Length >= 5)
                {
                    palette.Badges ??= new string[palette.Icons.Length];
                    palette.Badges[3] = bombs.ToString();
                    palette.Badges[4] = props.ToString();
                }
                world.AddComponent(entity, palette);
            }
        }

        private static void UpdateContextPrompt(World world, string contextText, bool modalOpen)
        {
            foreach (var entity in world.Query<UIContextPromptComponent>())
            {
                var prompt = world.GetComponent<UIContextPromptComponent>(entity);
                prompt.Visible = !modalOpen && !string.IsNullOrWhiteSpace(contextText);
                prompt.KeyText = DigPrompts.Interact(DigPrompts.Pad).Key;
                prompt.ActionText = string.Empty;
                prompt.DetailText = string.Empty;

                if (prompt.Visible)
                {
                    var lines = contextText.Split('\n');
                    prompt.ActionText = lines.Length > 0 ? lines[0] : contextText;
                    prompt.DetailText = lines.Length > 1 ? lines[1] : string.Empty;
                }

                world.AddComponent(entity, prompt);
            }
        }

        private static void UpdateMenuAndInventory(World world, bool inventoryOpen, string inventoryText, bool modalOpen)
        {
            foreach (var entity in world.Query<UISelectionMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                if (menu.Title == "Inventory")
                {
                    menu.Visible = inventoryOpen && !modalOpen;
                    if (menu.Visible)
                    {
                        var lines = inventoryText.Split('\n');
                        var entries = new List<string>();
                        foreach (var line in lines)
                        {
                            if (!line.StartsWith("|"))
                                continue;
                            if (line.Contains("Inventory"))
                                continue;
                            entries.Add(line.Trim('|', ' '));
                        }
                        menu.Entries = entries.ToArray();
                        menu.Details = System.Array.Empty<string>();
                        menu.EntryEntityIds = System.Array.Empty<int>();
                        menu.SelectedIndex = 0;
                    }
                }
                world.AddComponent(entity, menu);
            }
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
