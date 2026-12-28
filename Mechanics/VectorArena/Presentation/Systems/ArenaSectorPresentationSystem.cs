using System;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Elites.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>
    /// vr2 sectors, drawn over the world (under the HUD): rising walls as dashed outlines whose dashes light one by one
    /// (segmented, no smooth ring), BOMBARD strikes as a segmented octagon that fills in before it lands, elite trait
    /// corner brackets (SWIFT cyan, ARMORED steel, REGEN green, GIANT gold) and the BOUNTY marker. Thin lines that never
    /// cover a body or a shot.
    /// </summary>
    public class ArenaSectorPresentationSystem : IDisposable
    {
        public void Dispose() { _spriteBatch?.Dispose(); }

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly CameraSystem _camera;
        private float _clock;

        public ArenaSectorPresentationSystem(GraphicsDevice device, CameraSystem camera)
        {
            _camera = camera;
            if (device == null) return;
            _spriteBatch = new SpriteBatch(device);
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(device);
        }

        public void Update(World world, float deltaTime) => _clock += deltaTime;

        public void Draw(World world)
        {
            if (_spriteBatch == null || ArenaMetaSystem.IsHomeOpen(world)) return;
            bool rising = ArenaSectorSystem.TryGetState(world, out _, out var state) && state.Phase == ArenaSectorPhase.Rising && state.Applied >= 0;
            bool any = rising || world.Query<ArenaSectorStrikeComponent>().Any() || world.Query<EliteTraitComponent>().Any();
            if (!any) return;
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            _spriteBatch.Begin(transformMatrix: _camera.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);
            if (rising) DrawRising(state);
            foreach (var e in world.Query<ArenaSectorStrikeComponent>())
            {
                var strike = world.GetComponent<ArenaSectorStrikeComponent>(e);
                float t = 1f - MathHelper.Clamp(strike.Remaining / Math.Max(.01f, strike.Warning), 0f, 1f);
                DrawSegmentedOctagon(strike.Center, strike.Radius, t, new Color(255, 140, 72), steady);
            }
            foreach (var e in world.Query<EliteTraitComponent, PositionComponent, ColliderComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(e, out var stats) && stats.IsDead) continue;
                var trait = (ArenaEliteTrait)world.GetComponent<EliteTraitComponent>(e).Trait;
                var collider = world.GetComponent<ColliderComponent>(e).Bounds;
                Vector2 p = world.GetComponent<PositionComponent>(e).Value;
                var box = new Rectangle((int)p.X + collider.X - 7, (int)p.Y + collider.Y - 7, collider.Width + 14, collider.Height + 14);
                bool bounty = world.HasComponent<ArenaBountyComponent>(e);
                Color color = bounty ? ArenaRunEvents.Get(ArenaRunEventKind.Bounty).Accent : ArenaElites.Color(trait);
                DrawBrackets(box, color * .9f, trait == ArenaEliteTrait.Armored ? 3f : 2f, trait == ArenaEliteTrait.Giant ? 12f : 8f);
                if (bounty) DrawBountyMarker(new Vector2(box.Center.X, box.Top - 10f), color, steady);
            }
            _spriteBatch.End();
        }

        private void DrawRising(ArenaSectorStateComponent state)
        {
            var definition = ArenaSectors.Definition(state.Applied);
            float t = state.Duration > 0f ? 1f - MathHelper.Clamp(state.Timer / state.Duration, 0f, 1f) : 1f;
            foreach (var w in ArenaSectors.WallsFor(state.Applied))
            {
                var corners = new[] { new Vector2(w.Left, w.Top), new Vector2(w.Right, w.Top), new Vector2(w.Right, w.Bottom), new Vector2(w.Left, w.Bottom) };
                const int dashesPerSide = 4;
                int total = dashesPerSide * 4, lit = (int)MathF.Floor(t * total);
                for (int side = 0; side < 4; side++)
                {
                    Vector2 a = corners[side], b = corners[(side + 1) % 4];
                    for (int d = 0; d < dashesPerSide; d++)
                    {
                        float s0 = (d + .15f) / dashesPerSide, s1 = (d + .85f) / dashesPerSide;
                        bool on = side * dashesPerSide + d < lit;
                        DrawLine(Vector2.Lerp(a, b, s0), Vector2.Lerp(a, b, s1), definition.Accent * (on ? .95f : .35f), on ? 2.5f : 1.5f);
                    }
                }
            }
        }

        private void DrawSegmentedOctagon(Vector2 center, float radius, float t, Color color, bool steady)
        {
            const int segments = 12;
            int lit = (int)MathF.Floor(t * segments);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * MathF.Tau / segments + .06f, a1 = (i + 1) * MathF.Tau / segments - .06f;
                bool on = i < lit;
                DrawLine(center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius, center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius, color * (on ? .95f : .4f), on ? 2.5f : 1.5f);
            }
            float arm = 6f;
            DrawLine(center - new Vector2(arm, 0), center + new Vector2(arm, 0), color * .7f, 1.5f);
            DrawLine(center - new Vector2(0, arm), center + new Vector2(0, arm), color * .7f, 1.5f);
        }

        private void DrawBrackets(Rectangle box, Color color, float thickness, float arm)
        {
            Vector2 tl = new(box.Left, box.Top), tr = new(box.Right, box.Top), bl = new(box.Left, box.Bottom), br = new(box.Right, box.Bottom);
            DrawLine(tl, tl + new Vector2(arm, 0), color, thickness); DrawLine(tl, tl + new Vector2(0, arm), color, thickness);
            DrawLine(tr, tr - new Vector2(arm, 0), color, thickness); DrawLine(tr, tr + new Vector2(0, arm), color, thickness);
            DrawLine(bl, bl + new Vector2(arm, 0), color, thickness); DrawLine(bl, bl - new Vector2(0, arm), color, thickness);
            DrawLine(br, br - new Vector2(arm, 0), color, thickness); DrawLine(br, br - new Vector2(0, arm), color, thickness);
        }

        private void DrawBountyMarker(Vector2 at, Color color, bool steady)
        {
            float bob = steady ? 0f : MathF.Sin(_clock * 4f) * 2f;
            Vector2 c = at + new Vector2(0f, bob);
            Vector2 top = c + new Vector2(0, -7), right = c + new Vector2(6, 0), bottom = c + new Vector2(0, 7), left = c + new Vector2(-6, 0);
            DrawLine(top, right, color, 2f); DrawLine(right, bottom, color, 2f); DrawLine(bottom, left, color, 2f); DrawLine(left, top, color, 2f);
        }

        private void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            if (delta.LengthSquared() < .01f) return;
            _spriteBatch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
        }
    }
}
