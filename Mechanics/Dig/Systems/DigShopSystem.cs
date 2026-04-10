using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigShopSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public void Update(World world)
        {
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            bool purchasePressed = (keyboard.IsKeyDown(Keys.F) && _previousKeyboard.IsKeyUp(Keys.F)) ||
                                  (gamePad.IsConnected && gamePad.Buttons.X == ButtonState.Pressed && _previousGamePad.Buttons.X == ButtonState.Released);

            Entity playerEntity = null;
            DigPlayerComponent player = default;
            StatsComponent stats = default;
            Rectangle playerBounds = Rectangle.Empty;
            foreach (var entity in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent, StatsComponent>())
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

            foreach (var entity in world.Query<DigShopItemComponent, PositionComponent, ColliderComponent, ShapeComponent>())
            {
                var item = world.GetComponent<DigShopItemComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                var shape = world.GetComponent<ShapeComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(position, collider);
                var interactionBounds = new Rectangle(bounds.X - 6, bounds.Y - 8, bounds.Width + 12, bounds.Height + 16);
                bool near = interactionBounds.Intersects(playerBounds);

                shape.Color = GetItemColor(item.Type, item.Purchased, near);

                if (near && purchasePressed && !item.Purchased && player.Gold >= item.Cost)
                {
                    player.Gold -= item.Cost;
                    item.Purchased = true;
                    ApplyUpgrade(ref player, ref stats, item.Type);
                    shape.Color = GetItemColor(item.Type, item.Purchased, false);
                    world.AddComponent(playerEntity, player);
                    world.AddComponent(playerEntity, stats);
                }

                world.AddComponent(entity, item);
                world.AddComponent(entity, shape);
            }

            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }

        private static void ApplyUpgrade(ref DigPlayerComponent player, ref StatsComponent stats, DigShopItemType type)
        {
            switch (type)
            {
                case DigShopItemType.DrillMod:
                    player.DrillTimer = 0f;
                    player.DrillRadius = System.Math.Min(player.DrillRadius + 1, 5);
                    break;
                case DigShopItemType.BombPack:
                    player.BombRadius = System.Math.Min(player.BombRadius + 2, 16);
                    player.BombCooldown = 0f;
                    break;
                case DigShopItemType.ReinforcedSuit:
                    stats.MaxHealth += 1f;
                    stats.Health = System.Math.Min(stats.Health + 1f, stats.MaxHealth);
                    break;
            }
        }

        private static Color GetItemColor(DigShopItemType type, bool purchased, bool near)
        {
            Color baseColor = type switch
            {
                DigShopItemType.DrillMod => new Color(100, 180, 255),
                DigShopItemType.BombPack => new Color(255, 140, 80),
                DigShopItemType.ReinforcedSuit => new Color(160, 220, 120),
                _ => Color.White
            };

            if (purchased)
                return new Color(baseColor.R / 3, baseColor.G / 3, baseColor.B / 3);
            if (near)
                return Color.Lerp(baseColor, Color.White, 0.35f);
            return baseColor;
        }
    }
}
