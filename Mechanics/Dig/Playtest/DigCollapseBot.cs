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
    /// Cave-in footage on <see cref="DigCollapseCourse"/> (bot <c>collapse</c>, scenario <c>skip:hub/collapse/zoom:5/style:carved</c>):
    /// four 10-second beats, each starting with a warp. 1 one pickaxe bite into the dirt slab at your feet, then wait
    /// (the slab gives way and you fall with it), then dig straight down (where the slab held, you fall through it); 2 prop the ceiling (R) up and to the right, then one bite up and to
    /// the left (the far side falls, the prop holds); 3 one bite into the end of the trench roof (it drops on the
    /// crawler); 4 a bomb thrown at the stone ceiling, then step back. Footage only.
    /// </summary>
    public sealed class DigCollapseBot
    {
        public const float Beat = 10f;
        private int _beat = -1;
        private float _beatStart;
        private int _clicks;

        public void Step(World world, float runTime, float dt, BotInput input)
        {
            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>()) { player = e; break; }
            if (player == null) return;

            int beat = (int)(runTime / Beat);
            var collider = world.GetComponent<ColliderComponent>(player);
            int h = collider.Bounds.Height;
            if (beat != _beat)
            {
                _beat = beat;
                _beatStart = runTime;
                _clicks = 0;
                Vector2? at = (beat % 4) switch
                {
                    0 => DigCollapseCourse.Stand(33, DigCollapseCourse.HangerSlabTop, h),
                    1 => DigCollapseCourse.Stand(148, DigCollapseCourse.PropFloor, h),
                    2 => DigCollapseCourse.Stand(266, DigCollapseCourse.LedgeTop, h),
                    3 => DigCollapseCourse.Stand(22, DigCollapseCourse.BombFloor, h),
                    _ => null,
                };
                if (at.HasValue) DigFeelCourse.Warp(world, player, at.Value);
                return;
            }

            float t = runTime - _beatStart;
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(player), collider);
            var pos = new Vector2(bounds.X + bounds.Width / 2f, bounds.Y + bounds.Height / 2f);
            DigToolType tool = DigToolType.Pickaxe;
            Vector2 aim = new Vector2(0f, 1f);
            bool click = false;

            switch (beat % 4)
            {
                case 0: // cut the hanger beside you with one sideways bite, stand still; if the slab held, dig down through it
                {
                    bool stillUp = pos.Y < DigCollapseCourse.World(0, 50).Y;
                    aim = t < 3.5f ? new Vector2(-1f, -0.25f) : new Vector2(0f, 1f);
                    click = (t > 0.8f && _clicks < 1) || (t > 3.5f && t < 5.5f && stillUp && ((int)(t * 8f)) % 2 == 0);
                    break;
                }
                case 1: // prop up and to the left, then dig the pillar out on the right
                    aim = t < 1.4f ? new Vector2(-0.8f, -0.6f) : new Vector2(1f, 0f);
                    if (t > 0.8f && t < 0.85f) input.Tap(Keys.R);
                    click = t > 1.8f && t < 3.6f && ((int)(t * 8f)) % 2 == 0;
                    break;
                case 2: // one bite into the held end of the trench roof
                    aim = DigCollapseCourse.World(262, 58) - pos;
                    click = t > 0.8f && _clicks < 1;
                    break;
                case 3: // bomb at the ceiling, then step back to the wall
                    tool = DigToolType.Bomb;
                    aim = new Vector2(0.6f, -0.8f);
                    click = t > 1.2f && _clicks < 1;
                    if (t > 1.5f && t < 2.2f) input.Hold(Keys.A, true);
                    break;
            }

            if (dig.SelectedTool != tool && ((int)(runTime * 10f)) % 2 == 0) input.Tap(Keys.E);
            if (aim.LengthSquared() < 0.01f) aim = Vector2.UnitY;
            aim.Normalize();
            input.MousePosition = CameraSystem.WorldToScreen(world, pos + aim * 30f);
            if (click && dig.SelectedTool == tool)
            {
                input.LeftButton = true;
                _clicks++;
            }
        }
    }
}
