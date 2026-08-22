using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Particles.Components;

namespace ECS_Base.Mechanics.Particles.Systems
{
    public class HikeParticleSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly Random _random = new Random();
        private float _spawnTimer = 0f;
        private readonly List<Entity> _expiredParticles = new List<Entity>();

        public HikeParticleSystem(GraphicsDevice graphicsDevice)
        {
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Update(World world, float deltaTime)
        {
            _spawnTimer += deltaTime;
            _expiredParticles.Clear();

            // 1. Spawn gliding contrail particles
            foreach (var entity in world.Query<PositionComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(entity, out var pos) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var vel))
                    continue;

                if (world.TryGetComponent<GlidingComponent>(entity, out var glide) && glide.IsGliding && _spawnTimer > 0.04f)
                {
                    var p = world.CreateEntity();
                    world.AddComponent(p, new PositionComponent(pos.Value.X - System.MathF.Sign(vel.Value.X) * 10f, pos.Value.Y + 12f));
                    world.AddComponent(p, new HikeParticleComponent(HikeParticleType.WindTrail, new Vector2(-vel.Value.X * 0.15f, -10f), 0.35f, new Color(180, 230, 255, 180), 3f));
                }
            }

            // 2. Spawn ambient weather snow/leaf particles in mountain region
            if (_spawnTimer > 0.15f)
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
                world.AddComponent(snow, new HikeParticleComponent(HikeParticleType.WeatherSnow, new Vector2(_random.Next(-30, 30), _random.Next(40, 90)), 4.0f, new Color(220, 240, 255, 160), 2f));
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

            // Remove expired particles safely outside Query loop
            foreach (var expired in _expiredParticles)
            {
                world.RemoveEntity(expired);
            }
        }

        public void Draw(World world)
        {
            // SystemManager reflection auto-discovers Draw method
        }
    }
}
