using System;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Playtest;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// Feel footage on <see cref="DigFeelCourse"/> (bot <c>feel</c> with scenario <c>skip:hub/feel/zoom:5</c>): eight
    /// 5-second beats, each starting with a warp so a failed move never derails the next one. 1 walk the bumps and the
    /// hill and back; 2 jump into the lip corner, into the stalactite, then a late jump onto the 12 px ledge; 3 pickaxe
    /// sideways through the dirt wall; 4 pickaxe straight down; 5 drill into stone; 6 grapple up and swing to the
    /// ledge (the first 30 s use mouse aim and clicks only, so they film the same on old and new builds); then 7 wall
    /// jumps up a ledge face and 8 keyboard digging (J + S, then J + D). Footage only.
    /// </summary>
    public sealed class DigFeelBot
    {
        public const float Beat = 5f;
        private int _beat = -1;
        private float _beatStart;
        private bool _jumped, _grappled;
        private float _jumpUntil; // jumps are held 0.3 s (a one-frame tap is a short hop)

        public void Step(World world, float runTime, float dt, BotInput input)
        {
            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>()) { player = e; break; }
            if (player == null) return;

            int beat = (int)(runTime / Beat);
            var collider = world.GetComponent<ColliderComponent>(player);
            int h = collider.Bounds.Height, w = collider.Bounds.Width;
            if (beat != _beat)
            {
                _beat = beat;
                _beatStart = runTime;
                _jumped = _grappled = false;
                Vector2? at = (beat % 8) switch
                {
                    0 => DigFeelCourse.Stand(8, DigFeelCourse.HallFloor, h),
                    1 => DigFeelCourse.Stand(106 - w, DigFeelCourse.HallFloor, h),
                    2 => DigFeelCourse.Stand(174 - w, DigFeelCourse.LedgeTop, h),
                    3 => DigFeelCourse.Stand(226, DigFeelCourse.Room3Floor, h),
                    4 => DigFeelCourse.Stand(234 - w, DigFeelCourse.LowerFloor, h),
                    5 => DigFeelCourse.Stand(186, DigFeelCourse.LowerFloor, h),
                    6 => DigFeelCourse.Stand(168, DigFeelCourse.LowerFloor, h),
                    7 => DigFeelCourse.Stand(214, DigFeelCourse.Room3Floor, h),
                    _ => null,
                };
                if (at.HasValue) DigFeelCourse.Warp(world, player, at.Value);
                return;
            }

            float t = runTime - _beatStart;
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(player), collider);
            var pos = new Vector2(bounds.Center.X, bounds.Center.Y);
            var origin = DigFeelCourse.Origin;
            DigToolType tool = DigToolType.Pickaxe;
            Vector2 aim = new Vector2(dig.Facing, 0f);
            bool click = false, hold = false, keyboardDig = false;

            switch (beat % 8)
            {
                case 0: // bumps and hill: right, then back left
                    if (t < 3.1f) input.Hold(Keys.D, true);
                    else if (t > 3.4f) input.Hold(Keys.A, true);
                    break;
                case 1:
                    if (t < 1.5f)
                    {
                        // Right two columns under the lip's corner: jump straight up.
                        if (t > 0.3f && !_jumped) { _jumpUntil = runTime + 0.3f; _jumped = true; }
                    }
                    else if (t < 2.9f)
                    {
                        if (t < 1.55f) { DigFeelCourse.Warp(world, player, DigFeelCourse.Stand(87, DigFeelCourse.HallFloor, h)); _jumped = false; }
                        else if (t > 1.8f && !_jumped) { _jumpUntil = runTime + 0.3f; _jumped = true; }
                    }
                    else
                    {
                        if (t < 2.95f) { DigFeelCourse.Warp(world, player, DigFeelCourse.Stand(118, DigFeelCourse.HallFloor, h)); _jumped = false; }
                        else
                        {
                            input.Hold(Keys.D, true);
                            // A late jump: two pixels from the ledge face.
                            if (!_jumped && bounds.Right >= origin.X + 138) { _jumpUntil = runTime + 0.3f; _jumped = true; }
                        }
                    }
                    break;
                case 2: // pickaxe sideways through the dirt wall
                    input.Hold(Keys.D, true);
                    aim = new Vector2(1f, 0f);
                    click = true;
                    break;
                case 3: // pickaxe straight down
                    aim = new Vector2(0f, 1f);
                    click = true;
                    break;
                case 4: // drill into stone
                    tool = DigToolType.Drill;
                    input.Hold(Keys.D, true);
                    aim = new Vector2(1f, 0f);
                    hold = true;
                    break;
                case 5: // grapple to the ceiling over the ledge, swing left, let go onto the ledge
                    tool = DigToolType.Grapple;
                    var anchor = DigFeelCourse.World(168, 63);
                    aim = anchor - pos;
                    // Fire at 0.5 s, hang until the jump lets go at 2.4 s.
                    if (t > 0.5f && t < 2.4f && (!_grappled || dig.GrappleAttached)) { DigBotTools.Hold(input, DigToolType.Grapple, true); _grappled = true; }
                    if (t > 0.9f && t < 3.2f) input.Hold(Keys.A, true);
                    if (t > 2.4f && t < 2.5f) _jumpUntil = runTime + 0.3f;
                    break;
                case 6: // wall jumps up the 20 px ledge face on the left, then onto the ledge
                    // Jump from the floor; then kick off the face whenever touching it near the top of a jump,
                    // steering back into it between kicks.
                    input.Hold(Keys.A, true);
                    bool ready = runTime >= _jumpUntil + 0.06f;
                    if (t > 0.3f && ready && dig.IsGrounded && !_jumped) { _jumpUntil = runTime + 0.3f; _jumped = true; }
                    else if (ready && !dig.IsGrounded && dig.WallContactTimer > 0f && dig.LastVelocity.Y > -25f) _jumpUntil = runTime + 0.22f;
                    break;
                case 7: // keyboard digging: hold the dig key J with S (down), then with D (sideways)
                    keyboardDig = true;
                    input.Hold(Keys.J, true);
                    input.Hold(t < 2.2f ? Keys.S : Keys.D, true);
                    break;
            }

            if (runTime < _jumpUntil) input.Hold(Keys.Space, true);
            if (aim.LengthSquared() < 0.01f) aim = Vector2.UnitY;
            aim.Normalize();
            input.MousePosition = CameraSystem.WorldToScreen(world, pos + aim * 30f);
            if (tool != DigToolType.Grapple && !keyboardDig)
            {
                if (hold) DigBotTools.Hold(input, tool, true);
                else if (click) DigBotTools.Hold(input, tool, ((int)(runTime * 8f)) % 2 == 0); // a press every 0.25 s
            }
        }
    }
}
