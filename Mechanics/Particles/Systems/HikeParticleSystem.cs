using System.Linq;
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Particles.Components;

namespace ECS_Base.Mechanics.Particles.Systems
{
    public class HikeParticleSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _spriteBatch?.Dispose();
        }

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly CameraSystem _cameraSystem;
        private readonly Random _random = new Random();
        private float _spawnTimer = 0f;
        private readonly List<Entity> _expiredParticles = new List<Entity>();

        public HikeParticleSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem = null)
        {
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _cameraSystem = cameraSystem;
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
        }

        public void Update(World world, float deltaTime)
        {
            _spawnTimer += deltaTime;
            _expiredParticles.Clear();

            // 1. Spawn gliding contrail particles
            foreach (var entity in world.Query<PositionComponent, VelocityComponent>().ToList())
            {
                if (!world.TryGetComponent<PositionComponent>(entity, out var pos) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var vel))
                    continue;

                if (world.TryGetComponent<GlidingComponent>(entity, out var glide) && glide.IsGliding && _spawnTimer > 0.03f)
                {
                    var p = world.CreateEntity();
                    world.AddComponent(p, new PositionComponent(pos.Value.X - System.MathF.Sign(vel.Value.X) * 10f, pos.Value.Y + 12f));
                    world.AddComponent(p, new HikeParticleComponent(HikeParticleType.WindTrail, new Vector2(-vel.Value.X * 0.15f, -10f), 0.45f, new Color(160, 230, 255, 200), 4f));
                }
            }

            // 2. Spawn ambient weather snow particles in mountain region
            if (_spawnTimer > 0.12f)
            {
                _spawnTimer = 0f;

                Vector2 center = new Vector2(400, 200);
                foreach (var pEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent>())
                {
                    if (world.TryGetComponent<PositionComponent>(pEntity, out var playerPos))
                    {
                        center = playerPos.Value;
                        break;
                    }
                }

                var snow = world.CreateEntity();
                float spawnX = center.X + _random.Next(-600, 600);
                float spawnY = center.Y - 350f;
                world.AddComponent(snow, new PositionComponent(spawnX, spawnY));
                world.AddComponent(snow, new HikeParticleComponent(HikeParticleType.WeatherSnow, new Vector2(_random.Next(-30, 30), _random.Next(40, 90)), 4.5f, new Color(220, 240, 255, 180), 3f));
            }

            // Update particle physics & age out
            foreach (var particleEntity in world.Query<HikeParticleComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<HikeParticleComponent>(particleEntity, out var particle) ||
                    !world.TryGetComponent<PositionComponent>(particleEntity, out var pos))
                    continue;

                particle.Lifetime -= deltaTime;
                pos.Value += particle.Velocity * deltaTime;

                if (particle.Lifetime <= 0f)
                {
                    _expiredParticles.Add(particleEntity);
                }
                else
                {
                    world.AddComponent(particleEntity, particle);
                    world.AddComponent(particleEntity, pos);
                }
            }

            foreach (var expired in _expiredParticles)
            {
                world.RemoveEntity(expired);
            }
        }

        public void Draw(World world)
        {
            Matrix transform = _cameraSystem != null ? _cameraSystem.GetViewMatrix(world) : Matrix.Identity;
            _spriteBatch.Begin(transformMatrix: transform, samplerState: SamplerState.PointClamp);

            foreach (var particleEntity in world.Query<HikeParticleComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<HikeParticleComponent>(particleEntity, out var particle) ||
                    !world.TryGetComponent<PositionComponent>(particleEntity, out var pos))
                    continue;

                float alpha = MathHelper.Clamp(particle.Lifetime / particle.MaxLifetime, 0f, 1f);
                Color drawCol = particle.Color * alpha;
                int sz = (int)particle.Size;

                _spriteBatch.Draw(_pixel, new Rectangle((int)pos.Value.X, (int)pos.Value.Y, sz, sz), drawCol);
            }

            _spriteBatch.End();
        }
    }
}
