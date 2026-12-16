using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>
    /// Vector presentation for pattern bosses: boss telegraphs (King landing spots, Insect lanes, volley fans),
    /// confusion zones and the confused-player marker, and syncing the King's drawn size to its shrinking collider.
    /// Drawn after ArenaVisualSystem, so everything here is outlines and faint fills only.
    /// </summary>
    public class ArenaBossPresentationSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free its own GPU objects (masks and the white pixel are shared).</summary>
        public void Dispose() { _spriteBatch?.Dispose(); }

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly Texture2D _disc;
        private readonly CameraSystem _cameraSystem;
        private float _time;

        public ArenaBossPresentationSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _cameraSystem = cameraSystem;
            if (graphicsDevice == null) return;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
            _disc = ECS_Base.Mechanics.Rendering.DeviceTextureCache.Get(graphicsDevice, "arena-boss-disc-64", device => CreateDisc(device, 64));
        }

        public void Update(World world, float deltaTime)
        {
            _time += deltaTime;
            Tick(world, deltaTime);
        }

        /// <summary>Expires telegraphs and syncs visual size to <see cref="ScaleWithHealthComponent"/>. Static for tests.</summary>
        internal static void Tick(World world, float deltaTime)
        {
            var expired = new List<Entity>();
            foreach (var entity in world.Query<ArenaBossTelegraphComponent>())
            {
                var telegraph = world.GetComponent<ArenaBossTelegraphComponent>(entity);
                telegraph.Lifetime -= deltaTime;
                if (telegraph.Lifetime <= 0f) expired.Add(entity); else world.AddComponent(entity, telegraph);
            }
            foreach (var entity in expired) world.RemoveEntity(entity);

            foreach (var entity in world.Query<ScaleWithHealthComponent, ArenaVisualComponent>())
            {
                var scaling = world.GetComponent<ScaleWithHealthComponent>(entity);
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                Vector2 size = scaling.BaseSize * scaling.Scale;
                if (visual.BaseSize == size) continue;
                visual.BaseSize = size;
                world.AddComponent(entity, visual);
            }
        }

        public void Draw(World world)
        {
            if (_spriteBatch == null) return;
            bool any = world.Query<ArenaBossTelegraphComponent>().Any() || world.Query<ConfusionZoneComponent>().Any() || world.Query<MovementConfusionComponent>().Any()
                || world.Query<LinkedShieldComponent>().Any() || world.Query<ShockwaveRingComponent>().Any() || world.Query<ArenaEliteComponent>().Any();
            if (!any) return;
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            _spriteBatch.Begin(transformMatrix: _cameraSystem.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);

            // VOLTAGE elites: a slow gold dashed ring around the body.
            foreach (var entity in world.Query<ArenaEliteComponent, PositionComponent, ArenaVisualComponent>())
            {
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                Vector2 eliteCenter = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                float radius = Math.Max(visual.BaseSize.X, visual.BaseSize.Y) * .72f + 6f;
                DrawRing(eliteCenter, radius, new Color(255, 196, 92) * .85f, 2f, dashed: true, rotation: steady ? 0f : _time * .8f);
            }

            foreach (var entity in world.Query<ConfusionZoneComponent, PositionComponent>())
            {
                var zone = world.GetComponent<ConfusionZoneComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value;
                var violet = new Color(186, 112, 255);
                if (!zone.IsArmed)
                {
                    // Arming: a dashed ring that closes as the zone arms.
                    float p = zone.ArmProgress;
                    DrawRing(center, zone.Radius, violet * (.35f + .5f * p), 1.5f, dashed: true, rotation: _time * 1.4f);
                    DrawDisc(center, zone.Radius * p, violet * .08f);
                }
                else
                {
                    float pulse = steady ? 0f : .03f * MathF.Sin(_time * 5f);
                    DrawDisc(center, zone.Radius, violet * (.16f + pulse));
                    DrawRing(center, zone.Radius, violet * .85f, 2f);
                    // Two counter-rotating arrow ticks: "your controls are flipped".
                    for (int i = 0; i < 4; i++)
                    {
                        float a = _time * (i % 2 == 0 ? 1.6f : -1.6f) + i * MathF.PI * .5f;
                        Vector2 dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                        DrawLine(center + dir * zone.Radius * .45f, center + dir * zone.Radius * .7f, violet * .7f, 2f);
                    }
                }
            }

            DrawLinkedShields(world, steady);
            DrawShockwaves(world, steady);

            foreach (var entity in world.Query<ArenaBossTelegraphComponent, PositionComponent>())
            {
                var t = world.GetComponent<ArenaBossTelegraphComponent>(entity);
                Vector2 at = world.GetComponent<PositionComponent>(entity).Value;
                float p = t.Progress;
                switch (t.Shape)
                {
                    case ArenaBossTelegraphShape.Landing:
                        // Full footprint outline from the start; the inner fill grows until touchdown.
                        DrawRing(at, t.Radius, t.Color * (.55f + .4f * p), 2f);
                        DrawDisc(at, t.Radius * p, t.Color * .16f);
                        DrawLine(at - new Vector2(10, 0), at + new Vector2(10, 0), t.Color * .8f, 2f);
                        DrawLine(at - new Vector2(0, 10), at + new Vector2(0, 10), t.Color * .8f, 2f);
                        break;
                    case ArenaBossTelegraphShape.Shockwave:
                        DrawRing(at, t.Radius * (.7f + .5f * p), t.Color * (1f - p), 3f);
                        break;
                    case ArenaBossTelegraphShape.Lane:
                    {
                        Vector2 dir = t.Direction.LengthSquared() > .001f ? Vector2.Normalize(t.Direction) : Vector2.UnitX;
                        Vector2 side = new Vector2(-dir.Y, dir.X) * t.Radius;
                        Vector2 end = at + dir * t.Length;
                        float alpha = .45f + .45f * p;
                        DrawLine(at + side, end + side, t.Color * alpha, 2f);
                        DrawLine(at - side, end - side, t.Color * alpha, 2f);
                        DrawLine(at, end, t.Color * (.07f + .08f * p), t.Radius * 2f);
                        // Chevrons marching along the lane show the charge direction.
                        float spacing = 70f;
                        float offset = steady ? 0f : (_time * 160f) % spacing;
                        for (float d = offset; d < t.Length; d += spacing)
                        {
                            Vector2 tip = at + dir * (d + 14f);
                            DrawLine(tip, at + dir * d + side * .45f, t.Color * alpha, 2f);
                            DrawLine(tip, at + dir * d - side * .45f, t.Color * alpha, 2f);
                        }
                        break;
                    }
                    case ArenaBossTelegraphShape.Fan:
                    {
                        float baseAngle = MathF.Atan2(t.Direction.Y, t.Direction.X);
                        for (int i = 0; i < t.Count; i++)
                        {
                            float f = t.Count == 1 ? 0f : i / (float)(t.Count - 1) - .5f;
                            float a = baseAngle + f * t.Spread;
                            Vector2 dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                            DrawLine(at + dir * t.Radius, at + dir * MathHelper.Lerp(t.Radius + 20f, t.Length, p), t.Color * (.35f + .55f * p), 2f);
                        }
                        DrawRing(at, t.Radius + 6f + 10f * (1f - p), t.Color * (.3f + .6f * p), 2f);
                        break;
                    }
                }
            }

            foreach (var entity in world.Query<PlayerComponent, MovementConfusionComponent, PositionComponent>())
            {
                if (!world.GetComponent<MovementConfusionComponent>(entity).IsActive) continue;
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                Vector2 center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                for (int i = 0; i < 3; i++)
                {
                    float a = -_time * 4f + i * MathF.Tau / 3f;
                    DrawDisc(center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 24f, 3.2f, new Color(206, 140, 255) * .9f);
                }
            }
            _spriteBatch.End();
        }

        /// <summary>A shielded core: a faint bubble and a thin tether to every living link (fragment) holding it up.</summary>
        private void DrawLinkedShields(World world, bool steady)
        {
            var magenta = new Color(236, 92, 214);
            foreach (var owner in world.Query<LinkedShieldComponent, PositionComponent>())
            {
                var shield = world.GetComponent<LinkedShieldComponent>(owner);
                if (!shield.Shielded || (world.TryGetComponent<StatsComponent>(owner, out var ownerStats) && ownerStats.IsDead)) continue;
                Vector2 center = ArenaWorld.GetCenter(world, owner, world.GetComponent<PositionComponent>(owner).Value);
                float radius = EntityBounds.Radius(world, owner) + 14f;
                float shimmer = steady ? 0f : .04f * MathF.Sin(_time * 4.2f);
                DrawDisc(center, radius, magenta * (.10f + shimmer));
                DrawRing(center, radius, magenta * .75f, 2f, dashed: true, rotation: _time * .9f);
                foreach (var link in world.Query<ShieldLinkComponent, PositionComponent>())
                {
                    if (world.GetComponent<ShieldLinkComponent>(link).OwnerId != owner.Id) continue;
                    if (world.TryGetComponent<StatsComponent>(link, out var linkStats) && linkStats.IsDead) continue;
                    Vector2 from = ArenaWorld.GetCenter(world, link, world.GetComponent<PositionComponent>(link).Value);
                    Vector2 dir = center - from;
                    if (dir.LengthSquared() < 1f) continue;
                    DrawLine(from, center - Vector2.Normalize(dir) * radius, magenta * .32f, 1.5f);
                }
            }
        }

        /// <summary>Shockwave rings: a pale outline while waiting, then a bright rim with its safe gap left open.</summary>
        private void DrawShockwaves(World world, bool steady)
        {
            var magenta = new Color(236, 92, 214);
            foreach (var entity in world.Query<ShockwaveRingComponent, PositionComponent>())
            {
                var ring = world.GetComponent<ShockwaveRingComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value;
                if (!ring.IsExpanding) { DrawRing(center, ring.Radius + 6f, magenta * .35f, 1.5f, dashed: true, rotation: _time * 2f); continue; }
                float fade = 1f - .55f * ring.Progress;
                int segments = Math.Clamp((int)(ring.Radius * .35f), 24, 120);
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * MathF.Tau / segments, a1 = (i + 1) * MathF.Tau / segments;
                    if (ShockwaveRingSystem.InGap(ring, (a0 + a1) * .5f)) continue;
                    Vector2 p0 = center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * ring.Radius;
                    Vector2 p1 = center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * ring.Radius;
                    DrawLine(p0, p1, magenta * (.22f * fade), ring.Thickness);
                    DrawLine(p0, p1, Color.Lerp(magenta, Color.White, .45f) * fade, 3f);
                }
            }
        }

        private void DrawDisc(Vector2 center, float radius, Color color)
        {
            if (radius <= .5f) return;
            _spriteBatch.Draw(_disc, center, null, color, 0f, new Vector2(_disc.Width, _disc.Height) * .5f, radius * 2f / _disc.Width, SpriteEffects.None, 0f);
        }

        private void DrawRing(Vector2 center, float radius, Color color, float thickness, bool dashed = false, float rotation = 0f)
        {
            int segments = Math.Clamp((int)(radius * .5f), 16, 64);
            for (int i = 0; i < segments; i++)
            {
                if (dashed && i % 2 == 1) continue;
                float a0 = rotation + i * MathF.Tau / segments, a1 = rotation + (i + 1) * MathF.Tau / segments;
                DrawLine(center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius, center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius, color, thickness);
            }
        }

        private void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            if (delta.LengthSquared() < .01f) return;
            _spriteBatch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
        }

        private static Texture2D CreateDisc(GraphicsDevice device, int size)
        {
            var texture = new Texture2D(device, size, size);
            var data = new Color[size * size];
            float r = size * .5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(r, r));
                    float a = MathHelper.Clamp(r - d, 0f, 1f);
                    data[y * size + x] = Color.White * a;
                }
            texture.SetData(data);
            return texture;
        }
    }
}
