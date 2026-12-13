using System;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Playtest;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// Footage-only Dig bot: a scripted tour of the tools (pickaxe, drill down and sideways, a bomb, grapple),
    /// jumping when it stops moving. Not a balance or AI test.
    /// </summary>
    public sealed class DigPlaytestBot : IPlaytestBot
    {
        private float _lastX;
        private float _stuckTime;
        private float _nextJump;

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>()) { player = e; break; }
            if (player == null)
                return;

            var dig = world.GetComponent<DigPlayerComponent>(player);
            var pos = world.GetComponent<PositionComponent>(player).Value;
            if (world.HasComponent<ColliderComponent>(player))
            {
                var c = world.GetComponent<ColliderComponent>(player).Bounds;
                pos += new Vector2(c.Width / 2f, c.Height / 2f);
            }

            // Script: (tool, aim direction, walk direction, hold the button)
            DigToolType tool;
            Vector2 aim;
            int walk;
            bool hold;
            float t = time % 40f;
            if (t < 6f) { tool = DigToolType.Pickaxe; aim = new Vector2(0.6f, 0.8f); walk = 1; hold = false; }
            else if (t < 14f) { tool = DigToolType.Drill; aim = new Vector2(0.15f, 1f); walk = 0; hold = true; }
            else if (t < 19f) { tool = DigToolType.Drill; aim = new Vector2(1f, 0.1f); walk = 1; hold = true; }
            else if (t < 22f) { tool = DigToolType.Bomb; aim = new Vector2(-0.4f, 0.9f); walk = -1; hold = false; }
            else if (t < 25f) { tool = DigToolType.Grapple; aim = new Vector2(0.5f, -1f); walk = 0; hold = true; }
            else if (t < 33f) { tool = DigToolType.Drill; aim = new Vector2(-0.5f, 0.85f); walk = -1; hold = true; }
            else { tool = DigToolType.Pickaxe; aim = new Vector2(-1f, 0.2f); walk = -1; hold = false; }

            input.ReleaseAll();
            // Cycle tools with E (one tap at a time; the system reads presses edge-triggered).
            if (dig.SelectedTool != tool && ((int)(time * 10f)) % 2 == 0)
                input.Tap(Keys.E);

            if (walk < 0) input.Hold(Keys.A, true);
            if (walk > 0) input.Hold(Keys.D, true);

            // Jump when walking but not moving.
            if (walk != 0 && MathF.Abs(pos.X - _lastX) < 0.2f) _stuckTime += deltaTime; else _stuckTime = 0f;
            _lastX = pos.X;
            if (_stuckTime > 0.35f && time >= _nextJump)
            {
                input.Tap(Keys.Space);
                _nextJump = time + 0.6f;
                _stuckTime = 0f;
            }

            aim.Normalize();
            Vector2 worldTarget = pos + aim * 40f;
            Vector2 screen = worldTarget;
            foreach (var e in world.Query<CameraComponent>())
            {
                var cam = world.GetComponent<CameraComponent>(e);
                if (!cam.IsActive) continue;
                screen = (worldTarget - cam.Position) * cam.Zoom;
                break;
            }
            input.MousePosition = screen;
            // Pickaxe and bomb are edge-triggered: pulse the button.
            input.LeftButton = hold || ((int)(time * 6f)) % 2 == 0;
        }
    }
}
