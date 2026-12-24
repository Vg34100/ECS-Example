using System;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Companion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>Lookups and small effects shared by PIP &amp; MOTE's systems.</summary>
    public static class PipWorld
    {
        public static bool TryHero(World world, out Entity hero, out SideScrollerBodyComponent body)
        {
            foreach (var e in world.Query<PipHeroComponent, SideScrollerBodyComponent>())
            {
                hero = e;
                body = world.GetComponent<SideScrollerBodyComponent>(e);
                return true;
            }
            hero = null;
            body = default;
            return false;
        }

        public static Vector2? HeroCenter(World world) => TryHero(world, out _, out var body) ? body.Center : null;

        public static bool TryMote(World world, out Entity mote, out CompanionComponent companion)
        {
            foreach (var e in world.Query<CompanionComponent>())
            {
                mote = e;
                companion = world.GetComponent<CompanionComponent>(e);
                return true;
            }
            mote = null;
            companion = default;
            return false;
        }

        /// <summary>Per-world random (cosmetic effects); never a shared static, tests run worlds in parallel.</summary>
        public static float Rand(World world, float min, float max) => min + ECS_Base.Mechanics.Core.WorldRandom.NextFloat(world) * (max - min);

        public static void Burst(World world, Vector2 at, Color color, int count, float speed, float life = 0.45f, float gravity = 300f, float size = 2f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Rand(world, 0f, MathF.PI * 2f);
                float s = Rand(world, speed * 0.4f, speed);
                var e = world.CreateEntity();
                world.AddComponent(e, new PipParticleComponent
                {
                    Position = at, Velocity = new Vector2(MathF.Cos(a) * s, MathF.Sin(a) * s - speed * 0.3f),
                    Life = life * Rand(world, 0.7f, 1.1f), MaxLife = life, Color = color, Size = size, Gravity = gravity,
                });
            }
        }

        /// <summary>An even ring of sparks flying outward (no gravity): the pop when an enemy goes down.</summary>
        public static void Ring(World world, Vector2 at, Color color, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                float a = MathHelper.TwoPi * i / count;
                var e = world.CreateEntity();
                world.AddComponent(e, new PipParticleComponent { Position = at, Velocity = new Vector2(MathF.Cos(a), MathF.Sin(a)) * speed, Life = 0.25f, MaxLife = 0.25f, Color = color, Size = 2f, Gravity = 0f });
            }
        }

        /// <summary>Confetti in the level's colors raining from above the goal.</summary>
        public static void Confetti(World world, Vector2 at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var c = PipJuice.ConfettiColors[i % PipJuice.ConfettiColors.Length];
                float a = -MathHelper.PiOver2 + Rand(world, -1.1f, 1.1f);
                float sp = Rand(world, 120f, 280f);
                var e = world.CreateEntity();
                world.AddComponent(e, new PipParticleComponent { Position = at, Velocity = new Vector2(MathF.Cos(a), MathF.Sin(a)) * sp, Life = 1.4f, MaxLife = 1.4f, Color = c, Size = 3f, Gravity = 220f });
            }
        }

        public static void Dust(World world, Vector2 feet, int count = 5, float spread = 50f)
        {
            for (int i = 0; i < count; i++)
            {
                var e = world.CreateEntity();
                world.AddComponent(e, new PipParticleComponent
                {
                    Position = feet + new Vector2(Rand(world, -5f, 5f), 0f), Velocity = new Vector2(Rand(world, -spread, spread), Rand(world, -30f, -8f)),
                    Life = 0.35f, MaxLife = 0.35f, Color = new Color(235, 225, 200), Size = Rand(world, 1.5f, 3f), Gravity = -20f,
                });
            }
        }

        /// <summary>A flat ring of sparks spreading sideways (pound landings, enemy pops).</summary>
        public static void Ring(World world, Vector2 at, Color color, int count, float speed, float life = 0.35f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * MathF.PI * 2f;
                var e = world.CreateEntity();
                world.AddComponent(e, new PipParticleComponent
                {
                    Position = at, Velocity = new Vector2(MathF.Cos(a) * speed, MathF.Sin(a) * speed * 0.35f),
                    Life = life, MaxLife = life, Color = color, Size = 2.5f, Gravity = 0f,
                });
            }
        }

        public static void Popup(World world, Vector2 at, string text, Color color)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new PipPopupComponent { Position = at, Text = text, Color = color, Life = 0.9f });
        }

        public static void Shake(World world, float trauma) => CameraShakeSystem.TriggerShake(world, trauma);
    }
}
