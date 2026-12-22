using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Particles.Components;
using ECS_Base.Mechanics.Rendering3D.Utilities;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Particles.Systems
{
    /// <summary>Moves <see cref="Particle3DComponent"/>s (stops during hit stop like other gameplay) and removes dead ones.</summary>
    public class Particle3DSystem
    {
        public const int MaxParticles = 600;
        /// <summary>Cosmetic randomness only (never gameplay), so a shared Random is fine.</summary>
        private static readonly Random Random = new Random();

        public void Update(World world, float deltaTime)
        {
            var terrain = Terrain3D.Data.TerrainGround.For(world);
            foreach (var e in world.Query<Particle3DComponent>().ToList())
            {
                var p = world.GetComponent<Particle3DComponent>(e);
                p.Life -= deltaTime;
                if (p.Life <= 0f) { world.RemoveEntity(e); continue; }
                p.Velocity.Y -= p.Gravity * deltaTime;
                p.Velocity *= MathF.Max(0f, 1f - p.Drag * deltaTime);
                p.Position += p.Velocity * deltaTime;
                float floor = Terrain3D.Data.TerrainGround.Height(terrain, p.Position) + p.Size * .5f;
                if (p.Position.Y < floor) { p.Position.Y = floor; p.Velocity.Y *= -.3f; p.Velocity.X *= .7f; p.Velocity.Z *= .7f; }
                world.AddComponent(e, p);
            }
        }

        /// <summary>A burst of <paramref name="count"/> particles flying out from <paramref name="at"/>.</summary>
        public static void Burst(World world, Vector3 at, Color color, int count, float speed, float life = .6f, float size = .12f,
            float gravity = 14f, float upward = 1f, float emissive = 0f)
        {
            if (world.GetComponentCount<Particle3DComponent>() + count > MaxParticles) count = Math.Max(0, MaxParticles - world.GetComponentCount<Particle3DComponent>());
            for (int i = 0; i < count; i++)
            {
                float a = (float)Random.NextDouble() * MathHelper.TwoPi;
                float s = speed * (.4f + (float)Random.NextDouble() * .8f);
                var v = new Vector3(MathF.Cos(a) * s, (.5f + (float)Random.NextDouble()) * speed * upward, MathF.Sin(a) * s);
                var e = world.CreateEntity();
                world.AddComponent(e, new Particle3DComponent
                {
                    Position = at, Velocity = v, Color = color, Size = size * (.7f + (float)Random.NextDouble() * .6f),
                    Life = life * (.7f + (float)Random.NextDouble() * .6f), MaxLife = life, Gravity = gravity, Drag = 1.5f, Emissive = emissive,
                });
            }
        }

        /// <summary>Draws every particle as a shrinking cube.</summary>
        public static void DrawAll(World world, PrimitiveBatch3D batch)
        {
            foreach (var e in world.Query<Particle3DComponent>())
            {
                var p = world.GetComponent<Particle3DComponent>(e);
                float k = MathHelper.Clamp(p.Life / MathF.Max(.01f, p.MaxLife), 0f, 1f);
                float size = p.Size * (.35f + .65f * k);
                batch.Cube(p.Position, new Vector3(size), p.Color, p.Life * 7f, 1f, p.Emissive);
            }
        }
    }
}
