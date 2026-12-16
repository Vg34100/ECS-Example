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
    /// Bomb footage on <see cref="DigBombCourse"/> (scenario <c>skip:hub/licenses:all/tremor:off/bombcourse/zoom:4</c>).
    /// <c>bombs-shell</c>: walk toward the hard shell, hold BOMB (the arc and blast ring show), let go at the shell, back
    /// off, then walk into the crater to pick up the nuggets and pick what is left.
    /// <c>bombs-ceiling</c>: walk up to the pillar under the slab, hold BOMB aimed at its foot, let go and back off; the
    /// slab cracks (outline flickers) and drops on the grub. Footage only.
    /// </summary>
    public sealed class DigBombBot
    {
        private readonly bool _ceiling;
        private bool _warped;

        public DigBombBot(string name) { _ceiling = name.Contains("ceiling"); }

        public void Step(World world, float t, float dt, BotInput input)
        {
            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>()) { player = e; break; }
            if (player == null) return;
            var collider = world.GetComponent<ColliderComponent>(player);
            if (!_warped)
            {
                _warped = true;
                DigFeelCourse.Warp(world, player, DigBombCourse.Stand(_ceiling ? 148 : 30, collider.Bounds.Height));
                return;
            }
            var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(player), collider);
            var pos = new Vector2(bounds.X + bounds.Width / 2f, bounds.Y + bounds.Height / 2f);
            float localX = pos.X - DigBombCourse.Origin.X;
            Vector2 aim = new Vector2(1f, 0f);
            bool pick = false, bomb = false;

            void WalkTo(float x) { if (localX < x - 1f) input.Hold(Keys.D, true); else if (localX > x + 1f) input.Hold(Keys.A, true); }

            if (!_ceiling)
            {
                if (t < 2f) WalkTo(48);
                else if (t < 3.6f) { aim = new Vector2(1f, -0.25f); bomb = true; }
                else if (t < 3.8f) aim = new Vector2(1f, -0.25f); // keep the aim on the release frame
                else if (t < 4.6f) WalkTo(30);
                else if (t < 6.5f) { }
                else if (t < 9f) WalkTo(80);
                else { WalkTo(84); aim = new Vector2(1f, 0.1f); pick = ((int)(t * 8f)) % 2 == 0; }
            }
            else
            {
                if (t < 1.5f) WalkTo(160);
                else if (t < 3.2f) { aim = new Vector2(1f, 0.05f); bomb = true; }
                else if (t < 3.4f) aim = new Vector2(1f, 0.05f);
                else if (t < 5f) WalkTo(144);
            }

            aim.Normalize();
            input.MousePosition = CameraSystem.WorldToScreen(world, pos + aim * 30f);
            if (pick) DigBotTools.Hold(input, DigToolType.Pickaxe, true);
            if (bomb) DigBotTools.Hold(input, DigToolType.Bomb, true);
        }
    }
}
