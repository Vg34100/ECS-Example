using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Terminals and shops. Surface lift: EXTRACT (bank 100%, objective reward, end the run; CONTRACT only once the
    /// quota is met). Relays: bank carried gold at their rate and iron at 100% without ending the run. Shops: three
    /// wares each, paid with carried gold (gold spent here is gold not banked).
    /// </summary>
    public class DigShopSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;
        private readonly System.Func<DigMetaState> _meta;

        public DigShopSystem(System.Func<DigMetaState> meta = null) { _meta = meta; }

        public void Update(World world)
        {
            if (!DigWorldUtils.TryGetRun(world, out var runEntity, out var run) || run.Ended || ScreenBlocked(world))
            {
                _previousKeyboard = InputDevices.Keyboard();
                _previousGamePad = InputDevices.GamePad();
                return;
            }
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            bool interactPressed = (keyboard.IsKeyDown(Keys.F) && _previousKeyboard.IsKeyUp(Keys.F)) ||
                                  (gamePad.IsConnected && gamePad.Buttons.X == ButtonState.Pressed && _previousGamePad.Buttons.X == ButtonState.Released);
            bool cancelPressed = (keyboard.IsKeyDown(Keys.Escape) && _previousKeyboard.IsKeyUp(Keys.Escape)) ||
                                 (gamePad.IsConnected && gamePad.Buttons.B == ButtonState.Pressed && _previousGamePad.Buttons.B == ButtonState.Released);
            bool moveRight = (keyboard.IsKeyDown(Keys.D) && _previousKeyboard.IsKeyUp(Keys.D)) ||
                             (keyboard.IsKeyDown(Keys.Right) && _previousKeyboard.IsKeyUp(Keys.Right)) ||
                             (gamePad.IsConnected && gamePad.DPad.Right == ButtonState.Pressed && _previousGamePad.DPad.Right == ButtonState.Released);
            bool moveLeft = (keyboard.IsKeyDown(Keys.A) && _previousKeyboard.IsKeyUp(Keys.A)) ||
                            (keyboard.IsKeyDown(Keys.Left) && _previousKeyboard.IsKeyUp(Keys.Left)) ||
                            (gamePad.IsConnected && gamePad.DPad.Left == ButtonState.Pressed && _previousGamePad.DPad.Left == ButtonState.Released);

            Entity playerEntity = null;
            DigPlayerComponent player = default;
            StatsComponent stats = default;
            Rectangle playerBounds = Rectangle.Empty;
            foreach (var entity in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent, StatsComponent>().ToList())
            {
                playerEntity = entity;
                player = world.GetComponent<DigPlayerComponent>(entity);
                stats = world.GetComponent<StatsComponent>(entity);
                playerBounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(entity), world.GetComponent<ColliderComponent>(entity));
                break;
            }

            if (playerEntity == null)
            {
                _previousKeyboard = keyboard;
                _previousGamePad = gamePad;
                return;
            }

            Entity modalEntity = null;
            UIModalStateComponent modalState = default;
            foreach (var entity in world.Query<UIModalStateComponent>().ToList())
            {
                if (world.GetComponent<UIModalStateComponent>(entity).ScreenId != "Shop")
                    continue;
                modalEntity = entity;
                modalState = world.GetComponent<UIModalStateComponent>(entity);
                break;
            }

            Entity menuEntity = null;
            UISelectionMenuComponent shopMenu = default;
            foreach (var entity in world.Query<UISelectionMenuComponent>().ToList())
            {
                var candidate = world.GetComponent<UISelectionMenuComponent>(entity);
                if (candidate.Title != "Shop")
                    continue;
                menuEntity = entity;
                shopMenu = candidate;
                break;
            }

            if (modalEntity != null && menuEntity != null && modalState.IsOpen && shopMenu.Visible)
            {
                if (cancelPressed)
                {
                    modalState.IsOpen = false;
                    shopMenu.Visible = false;
                    world.AddComponent(modalEntity, modalState);
                    world.AddComponent(menuEntity, shopMenu);
                    _previousKeyboard = keyboard;
                    _previousGamePad = gamePad;
                    return;
                }

                if (shopMenu.Entries.Length > 0)
                {
                    if (moveRight)
                        shopMenu.SelectedIndex = (shopMenu.SelectedIndex + 1) % shopMenu.Entries.Length;
                    if (moveLeft)
                        shopMenu.SelectedIndex = (shopMenu.SelectedIndex - 1 + shopMenu.Entries.Length) % shopMenu.Entries.Length;

                    if (interactPressed && shopMenu.EntryEntityIds != null && shopMenu.SelectedIndex < shopMenu.EntryEntityIds.Length)
                    {
                        int targetId = shopMenu.EntryEntityIds[shopMenu.SelectedIndex];
                        foreach (var entity in world.Query<DigShopItemComponent, PositionComponent, ColliderComponent, ShapeComponent>().ToList())
                        {
                            if (entity.Id != targetId)
                                continue;

                            var item = world.GetComponent<DigShopItemComponent>(entity);
                            var shape = world.GetComponent<ShapeComponent>(entity);
                            if (!item.Purchased && player.Gold >= item.Cost)
                            {
                                player.Gold -= item.Cost;
                                item.Purchased = true;
                                ApplyItem(ref player, ref stats, item.Type);
                                shape.Color = GetItemColor(item.Type, true, false);
                                DigFeedbackUtils.TriggerRewardBurst(world, GetEntityCenter(world, entity), GetItemColor(item.Type, false, false), 9);
                                world.AddComponent(playerEntity, player);
                                world.AddComponent(playerEntity, stats);
                                world.AddComponent(entity, item);
                                world.AddComponent(entity, shape);
                                RebuildShopMenu(world, ref shopMenu, playerBounds);
                            }
                            break;
                        }
                    }
                }

                world.AddComponent(menuEntity, shopMenu);
                _previousKeyboard = keyboard;
                _previousGamePad = gamePad;
                return;
            }

            foreach (var entity in world.Query<DigShopItemComponent, PositionComponent, ColliderComponent, ShapeComponent>().ToList())
            {
                var item = world.GetComponent<DigShopItemComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                var shape = world.GetComponent<ShapeComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(position, collider);
                var interactionBounds = new Rectangle(bounds.X - 8, bounds.Y - 10, bounds.Width + 16, bounds.Height + 20);
                bool near = interactionBounds.Intersects(playerBounds);

                shape.Color = GetItemColor(item.Type, item.Purchased, near);

                world.AddComponent(entity, item);
                world.AddComponent(entity, shape);
            }

            // Banking wins over browsing: a relay in reach with something to bank (or the lift) takes the F press.
            bool depositAction = false;
            foreach (var entity in world.Query<DigDepositPointComponent, PositionComponent, ColliderComponent>())
            {
                var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(entity), world.GetComponent<ColliderComponent>(entity));
                var reach = new Rectangle(bounds.X - 10, bounds.Y - 10, bounds.Width + 20, bounds.Height + 20);
                if (reach.Intersects(playerBounds) && (world.GetComponent<DigDepositPointComponent>(entity).IsSurface || player.Gold > 0 || player.Iron > 0))
                    depositAction = true;
            }

            if (interactPressed && !depositAction && modalEntity != null && menuEntity != null)
            {
                var nearbyShopItems = GetNearbyShopItems(world, playerBounds);
                if (nearbyShopItems.Count > 0)
                {
                    modalState.IsOpen = true;
                    RebuildShopMenu(world, ref shopMenu, playerBounds);
                    shopMenu.Visible = shopMenu.Entries.Length > 0;
                    world.AddComponent(modalEntity, modalState);
                    world.AddComponent(menuEntity, shopMenu);
                    _previousKeyboard = keyboard;
                    _previousGamePad = gamePad;
                    return;
                }
            }

            foreach (var entity in world.Query<DigDepositPointComponent, PositionComponent, ColliderComponent, ShapeComponent>().ToList())
            {
                var deposit = world.GetComponent<DigDepositPointComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                var shape = world.GetComponent<ShapeComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(position, collider);
                var interactionBounds = new Rectangle(bounds.X - 10, bounds.Y - 10, bounds.Width + 20, bounds.Height + 20);
                bool near = interactionBounds.Intersects(playerBounds);
                shape.Color = near ? new Color(180, 255, 220) : new Color(90, 220, 170);

                if (near && interactPressed)
                {
                    var center = new Vector2(bounds.Center.X, bounds.Y - 2);
                    var meta = run.Mode == DigMode.Main ? _meta?.Invoke() : null;
                    if (deposit.IsSurface)
                    {
                        if (run.Mode == DigMode.Dive)
                            DigFeedbackUtils.Announce(world, "NO WAY BACK UP  -  DIVE!");
                        else if (run.Mode == DigMode.Contract && !DigVariantRules.QuotaMet(run, player))
                            DigFeedbackUtils.Announce(world, $"QUOTA NOT MET  -  {run.GoldBanked + player.Gold}/{run.Quota} GOLD");
                        else
                        {
                            int carried = player.Gold + player.Iron;
                            DigRunRules.Extract(meta, ref player, ref run);
                            DigFeedbackUtils.TriggerRewardBurst(world, center, new Color(140, 255, 215), System.Math.Clamp(8 + carried / 8, 10, 24));
                            world.AddComponent(playerEntity, player);
                            world.AddComponent(runEntity, run);
                        }
                    }
                    else if (player.Gold > 0 || player.Iron > 0)
                    {
                        int carried = player.Gold;
                        var result = DigRunRules.Deposit(meta, ref player, ref run, deposit.ConversionRate);
                        DigFeedbackUtils.TriggerRewardBurst(world, center, new Color(145, 215, 255), System.Math.Clamp(6 + (carried / 8), 8, 18));
                        DigFeedbackUtils.Announce(world, $"BANKED {result.DebtPaid} GOLD ({(int)System.MathF.Round(deposit.ConversionRate * 100f)}%)  +{result.IronIn} IRON");
                        world.AddComponent(playerEntity, player);
                        world.AddComponent(runEntity, run);
                    }
                }

                world.AddComponent(entity, shape);
            }

            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }

        private static List<Entity> GetNearbyShopItems(World world, Rectangle playerBounds)
        {
            var anchorItems = new List<(Entity entity, Rectangle bounds)>();
            foreach (var entity in world.Query<DigShopItemComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(entity), world.GetComponent<ColliderComponent>(entity));
                var interactionBounds = new Rectangle(bounds.X - 12, bounds.Y - 12, bounds.Width + 24, bounds.Height + 24);
                if (interactionBounds.Intersects(playerBounds))
                    anchorItems.Add((entity, bounds));
            }

            var items = new List<Entity>();
            if (anchorItems.Count == 0)
                return items;

            var anchor = anchorItems[0].bounds;
            foreach (var entity in world.Query<DigShopItemComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(entity), world.GetComponent<ColliderComponent>(entity));
                if (System.Math.Abs(bounds.Center.Y - anchor.Center.Y) <= 8 &&
                    System.Math.Abs(bounds.Center.X - anchor.Center.X) <= 40)
                {
                    items.Add(entity);
                }
            }

            items.Sort((a, b) => world.GetComponent<PositionComponent>(a).Value.X.CompareTo(world.GetComponent<PositionComponent>(b).Value.X));
            return items;
        }

        private static void RebuildShopMenu(World world, ref UISelectionMenuComponent menu, Rectangle playerBounds)
        {
            var nearby = GetNearbyShopItems(world, playerBounds);
            var entries = new List<string>();
            var details = new List<string>();
            var ids = new List<int>();
            var icons = new List<UIIconType>();

            foreach (var entity in nearby)
            {
                var item = world.GetComponent<DigShopItemComponent>(entity);
                entries.Add(item.Purchased ? $"{GetItemName(item.Type)} SOLD" : $"{GetItemName(item.Type)}");
                details.Add(GetItemDescription(item));
                ids.Add(entity.Id);
                icons.Add(GetItemIcon(item.Type));
            }

            menu.Entries = entries.ToArray();
            menu.Details = details.ToArray();
            menu.EntryEntityIds = ids.ToArray();
            menu.EntryIcons = icons.ToArray();
            menu.SelectedIndex = menu.Entries.Length == 0 ? 0 : System.Math.Clamp(menu.SelectedIndex, 0, menu.Entries.Length - 1);
        }

        private static Vector2 GetEntityCenter(World world, Entity entity)
        {
            var pos = world.GetComponent<PositionComponent>(entity);
            var col = world.GetComponent<ColliderComponent>(entity);
            var bounds = DigWorldUtils.GetBounds(pos, col);
            return new Vector2(bounds.Center.X, bounds.Center.Y);
        }

        public static void ApplyItem(ref DigPlayerComponent player, ref StatsComponent stats, DigShopItemType type)
        {
            switch (type)
            {
                case DigShopItemType.DrillMod:
                    player.HasDrillMod = true;
                    player.DrillTimer = 0f;
                    player.DrillInterval *= 0.75f;
                    player.DrillRadius = System.Math.Min(player.DrillRadius + 1, 5);
                    break;
                case DigShopItemType.BombPack:
                    player.HasBombPack = true;
                    player.Bombs += 3;
                    player.BombCooldown = 0f;
                    break;
                case DigShopItemType.ReinforcedSuit:
                    player.HasReinforcedSuit = true;
                    stats.MaxHealth += 1f;
                    stats.Health = System.Math.Min(stats.Health + 1f, stats.MaxHealth);
                    break;
                case DigShopItemType.PatchKit:
                    stats.Health = System.Math.Min(stats.Health + 2f, stats.MaxHealth);
                    break;
                case DigShopItemType.LanternOil:
                    player.LanternRadius += 20f;
                    break;
                case DigShopItemType.SatchelStrap:
                    player.CarryCap += 80;
                    break;
                case DigShopItemType.FuelCanister:
                    DigShiftRules.AddFuel(ref player, DigShiftRules.ShopCanisterFuel);
                    break;
            }
        }

        private static bool ScreenBlocked(World world)
        {
            foreach (var e in world.Query<DigScreenComponent>())
            {
                var screen = world.GetComponent<DigScreenComponent>(e);
                return screen.Screen != DigScreen.Run || screen.Paused;
            }
            return false;
        }

        public static Color GetItemColor(DigShopItemType type, bool purchased, bool near)
        {
            Color baseColor = type switch
            {
                DigShopItemType.DrillMod => new Color(100, 180, 255),
                DigShopItemType.BombPack => new Color(255, 140, 80),
                DigShopItemType.ReinforcedSuit => new Color(160, 220, 120),
                DigShopItemType.PatchKit => new Color(255, 110, 120),
                DigShopItemType.LanternOil => new Color(255, 236, 140),
                DigShopItemType.SatchelStrap => new Color(200, 160, 110),
                DigShopItemType.FuelCanister => new Color(120, 230, 255),
                _ => Color.White
            };

            if (purchased)
                return new Color(baseColor.R / 3, baseColor.G / 3, baseColor.B / 3);
            if (near)
                return Color.Lerp(baseColor, Color.White, 0.35f);
            return baseColor;
        }

        private static string GetItemName(DigShopItemType type)
        {
            return type switch
            {
                DigShopItemType.DrillMod => "Drill Mod",
                DigShopItemType.BombPack => "Bomb Pack",
                DigShopItemType.ReinforcedSuit => "Reinforced Suit",
                DigShopItemType.PatchKit => "Patch Kit",
                DigShopItemType.LanternOil => "Lantern Oil",
                DigShopItemType.SatchelStrap => "Satchel Strap",
                DigShopItemType.FuelCanister => "Fuel Canister",
                _ => type.ToString()
            };
        }

        private static string GetItemDescription(DigShopItemComponent item)
        {
            if (item.Purchased)
                return "Already purchased.";

            return item.Type switch
            {
                DigShopItemType.DrillMod => $"{item.Cost}g\nFaster cuts",
                DigShopItemType.BombPack => $"{item.Cost}g\nLarger blast",
                DigShopItemType.ReinforcedSuit => $"{item.Cost}g\nExtra hit",
                DigShopItemType.PatchKit => $"{item.Cost}g\nHeal 2",
                DigShopItemType.LanternOil => $"{item.Cost}g\nWider light",
                DigShopItemType.SatchelStrap => $"{item.Cost}g\nCarry +80",
                DigShopItemType.FuelCanister => $"{item.Cost}g\nDrill fuel +{(int)DigShiftRules.ShopCanisterFuel}",
                _ => "No description."
            };
        }

        private static UIIconType GetItemIcon(DigShopItemType type)
        {
            return type switch
            {
                DigShopItemType.DrillMod => UIIconType.Drill,
                DigShopItemType.BombPack => UIIconType.Bomb,
                DigShopItemType.ReinforcedSuit => UIIconType.Mushroom,
                DigShopItemType.PatchKit => UIIconType.Star,
                DigShopItemType.LanternOil => UIIconType.Star,
                DigShopItemType.SatchelStrap => UIIconType.Coin,
                DigShopItemType.FuelCanister => UIIconType.Drill,
                _ => UIIconType.Star
            };
        }
    }
}
