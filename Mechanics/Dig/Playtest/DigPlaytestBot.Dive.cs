using System;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Playtest;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// DIVE part of the footage bot: follows the cheapest dig-path (the shift bot's planner) to the segment's drop
    /// shaft and falls through, drilling dirt and stone while it has fuel (the gauge moves), the pickaxe otherwise,
    /// swinging at anything that bites. Footage only, never balance.
    /// </summary>
    public sealed partial class DigPlaytestBot
    {
        private World _diveWorld;
        private float _diveSegmentStart, _diveNextPlan;

        private void StepDive(World world, float time, float dt, DigDiveComponent dive, DigScreenComponent screen, BotInput input)
        {
            if (!ReferenceEquals(world, _diveWorld)) { _diveWorld = world; _diveSegmentStart = time; _diveNextPlan = 0f; _path.Clear(); }
            if (screen.Paused || dive.Leaving) return;
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map)) return;
            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>()) { player = e; break; }
            if (player == null) return;
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(player), world.GetComponent<ColliderComponent>(player));
            var pos = new Vector2(bounds.Center.X, bounds.Center.Y);
            var goal = dive.Exit + new Vector2(0f, -6f);

            bool atDrop = Math.Abs(pos.X - dive.Exit.X) < DigDiveRules.DropHalfWidth - 2 && pos.Y > dive.Exit.Y - 20f;
            if (!atDrop && (time >= _diveNextPlan || _stuck > 1.2f))
            {
                Plan(map, pos, goal);
                _diveNextPlan = time + 1.2f;
                if (_stuck > 1.2f) _stuck = 0f;
            }
            while (_path.Count > 1 && Vector2.Distance(_path[0], pos) < 6f) _path.RemoveAt(0);
            var target = atDrop ? dive.Exit + new Vector2(0f, 40f) : _path.Count > 0 ? _path[0] : goal;

            var aim = target - pos;
            int walk = Math.Abs(aim.X) > 2f ? Math.Sign(aim.X) : 0;
            var tool = DigToolType.Pickaxe;
            bool hold = false;
            var ahead = aim.LengthSquared() > 0.01f ? pos + Vector2.Normalize(aim) * 9f : pos;
            var cell = DigWorldUtils.GetCell(map, (int)ahead.X, (int)ahead.Y);
            if (dig.Fuel > 0f && cell != DigCellType.Empty) { tool = DigToolType.Drill; hold = true; }
            if (aim.Y < -5f && time >= _nextJump && !dig.GrappleAttached) { Jump(time); _nextJump = time + 0.45f; }

            float moved = Math.Abs(pos.X - _lastX) + Math.Abs(pos.Y - _lastY);
            _stuck = moved < 0.15f ? _stuck + dt : 0f;
            _lastX = pos.X; _lastY = pos.Y;
            if (_stuck > 0.5f)
            {
                int side = walk != 0 ? walk : (((int)(time * 0.7f)) % 2 == 0 ? 1 : -1);
                var chops = new[] { new Vector2(side, -0.2f), new Vector2(side, 0.7f), new Vector2(side * 0.3f, -1f), new Vector2(0f, 1f) };
                aim = chops[((int)(_stuck * 3.5f)) % chops.Length];
                if (time >= _nextJump) { Jump(time); _nextJump = time + 0.6f; }
            }
            bool fighting = false;
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent>())
            {
                var enemyAt = world.GetComponent<PositionComponent>(e).Value + new Vector2(3, 3);
                if (Vector2.Distance(enemyAt, pos) > 16f) continue;
                aim = enemyAt - pos;
                tool = DigToolType.Pickaxe;
                hold = false;
                fighting = true;
                break;
            }
            if (aim.LengthSquared() < 0.01f) aim = new Vector2(0f, 1f);
            aim.Normalize();
            input.MousePosition = CameraSystem.WorldToScreen(world, pos + aim * 40f);
            if (walk < 0) input.Hold(Keys.A, true);
            if (walk > 0) input.Hold(Keys.D, true);
            if (!atDrop || fighting) DigBotTools.Hold(input, tool, hold || fighting || ((int)(time * 6f)) % 2 == 0);
            if (time < _jumpHoldUntil) input.Hold(Keys.Space, true);
        }
    }
}
