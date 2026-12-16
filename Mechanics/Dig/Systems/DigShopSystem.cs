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
    /// quota is met). Relays: bank carried gold at their rate and iron at 100% without ending the run. Shops (nooks,
    /// stations, DIVE, CONTRACT): the wares next to the counter, paid with carried gold (gold spent here is gold not
    /// banked), browsed in the one shop panel (<see cref="DigShop"/>): interact opens it; up/down choose, confirm (or
    /// interact, or a click on BUY) buys, back leaves.
    /// </summary>
    public class DigShopSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;
        private MouseState _previousMouse;
        private readonly System.Func<DigMetaState> _meta;

        public DigShopSystem(System.Func<DigMetaState> meta = null) { _meta = meta; }

        public void Update(World world)
        {
            if (!DigWorldUtils.TryGetRun(world, out var runEntity, out var run) || run.Ended || ScreenBlocked(world))
            {
                _previousKeyboard = InputDevices.Keyboard();
                _previousGamePad = InputDevices.GamePad();
                _previousMouse = InputDevices.Mouse();
                return;
            }
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            var mouse = InputDevices.Mouse();
            var menuInput = new DigFlowSystem.MenuInput(keyboard, _previousKeyboard, mouse, _previousMouse, gamePad, _previousGamePad, true);
            _previousMouse = mouse;
            bool interactPressed = (keyboard.IsKeyDown(Keys.F) && _previousKeyboard.IsKeyUp(Keys.F)) ||
                                  (gamePad.IsConnected && gamePad.Buttons.X == ButtonState.Pressed && _previousGamePad.Buttons.X == ButtonState.Released);
            bool cancelPressed = menuInput.Back;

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
                    int selected = shopMenu.SelectedIndex;
                    bool buy = DigShop.Navigate(DigShop.RunPanel, shopMenu.Entries.Length, ref selected,
                        menuInput.Up || menuInput.Left, menuInput.Down || menuInput.Right, menuInput.Confirm || interactPressed,
                        menuInput.Click, menuInput.Pointer, menuInput.PointerMoved);
                    shopMenu.SelectedIndex = selected;

                    if (buy && shopMenu.EntryEntityIds != null && shopMenu.SelectedIndex < shopMenu.EntryEntityIds.Length)
                    {
                        int targetId = shopMenu.EntryEntityIds[shopMenu.SelectedIndex];
                        foreach (var entity in world.Query<DigShopItemComponent, PositionComponent, ColliderComponent, ShapeComponent>().ToList())
                        {
                            if (entity.Id != targetId)
                                continue;

                            var item = world.GetComponent<DigShopItemComponent>(entity);
                            var shape = world.GetComponent<ShapeComponent>(entity);
                            if (item.Purchased || player.Gold < item.Cost)
                                DigFeedbackUtils.Announce(world, DigShop.StateText(DigShop.WareOffer(item, player.Gold)));
                            else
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
                entries.Add(DigWares.Name(item.Type));
                details.Add(DigWares.Get(item.Type).Line);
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
            Color baseColor = DigWares.Get(type).Color;
            if (purchased)
                return new Color(baseColor.R / 3, baseColor.G / 3, baseColor.B / 3);
            if (near)
                return Color.Lerp(baseColor, Color.White, 0.35f);
            return baseColor;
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
