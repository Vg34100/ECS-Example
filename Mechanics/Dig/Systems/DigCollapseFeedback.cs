using System;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Cave-in feel: creak when rock starts to crack, dust and pebbles trickling from its underside, a low groan and
    /// shake just before a big span goes, debris when a falling slab breaks on someone, a thud and dust when it lands.
    /// Cosmetic randomness only. Sounds are never built while AudioOutput.Silent (autoplay, tests).
    /// </summary>
    public static class DigCollapseFeedback
    {
        private static readonly Random Random = new Random();
        private static SoundEffect _creak, _groan, _thud;

        private static void EnsureSounds()
        {
            if (AudioOutput.Silent) return;
            _creak ??= DigFeedbackUtils.CreateToneHit(118f, 74f, 0.22f, 0.16f);
            _groan ??= DigFeedbackUtils.CreateNoiseHit(60f, 0.3f, 0.22f);
            _thud ??= DigFeedbackUtils.CreateNoiseHit(95f, 0.12f, 0.3f);
        }

        public static void Creak(World world, Vector2 at, int cells)
        {
            EnsureSounds();
            DigFeedbackUtils.SpawnAudio(world, at, _creak, 0.18f, cells > 120 ? -0.35f : -0.1f);
            DigFeedbackUtils.EmitDust(world, at, new Color(130, 104, 82), 2);
        }

        /// <summary>A pebble or a wisp of dust dropping from a cracking ceiling (<paramref name="progress"/> 0..1 toward the fall).</summary>
        public static void Trickle(World world, Vector2 at, DigCellType material, float progress)
        {
            if (Random.NextDouble() < 0.55)
            {
                var color = DigFeedbackUtils.MaterialColor(DigFeedbackUtils.MaterialOf(material));
                DigFeedbackUtils.Spawn(world, new DigFxParticleComponent
                {
                    Kind = DigFxKind.Debris, Position = at, Velocity = new Vector2(((float)Random.NextDouble() - 0.5f) * 6f, 4f),
                    Gravity = 300f, Drag = 0.2f, Lifetime = 0.6f, StartSize = 1f + (float)Random.NextDouble() * (0.5f + progress),
                    EndSize = 0.8f, StartColor = Color.Lerp(color, Color.Black, 0.2f), EndColor = new Color(color, 0), Collides = true,
                });
            }
            else
                DigFeedbackUtils.Spawn(world, new DigFxParticleComponent
                {
                    Kind = DigFxKind.Dust, Position = at, Velocity = new Vector2(((float)Random.NextDouble() - 0.5f) * 4f, 10f + progress * 12f),
                    Gravity = 6f, Drag = 1.4f, Lifetime = 0.7f, StartSize = 1.4f, EndSize = 3.6f,
                    StartColor = new Color(140, 112, 90, 120), EndColor = new Color(140, 112, 90, 0),
                });
        }

        /// <summary>Last moments before a big span goes: a rumble you feel (light shake) and hear.</summary>
        public static void Groan(World world, float progress, int cells)
        {
            CameraShakeSystem.TriggerShake(world, Math.Min(0.06f, 0.012f + cells / 6000f) * progress);
            if (Random.NextDouble() < 0.08)
            {
                EnsureSounds();
                DigFeedbackUtils.SpawnAudio(world, Vector2.Zero, _groan, 0.12f, -0.5f);
            }
        }

        /// <summary>The group lets go: a puff along its underside and a shake by size.</summary>
        public static void Release(World world, Vector2 bottomCenter, int cells, bool nearPlayer)
        {
            DigFeedbackUtils.EmitDust(world, bottomCenter, new Color(130, 100, 76), Math.Clamp(cells / 30, 2, 6));
            if (nearPlayer && cells >= 40) CameraShakeSystem.TriggerShake(world, Math.Min(0.25f, 0.06f + cells / 2500f));
        }

        /// <summary>Cells breaking off a body (it hit someone, or a tiny group just crumbles): debris in the material's colour.</summary>
        public static void Crumble(World world, int x, int y, DigCellType material, float fallSpeed, int index)
        {
            if (index > 28) return; // cap per event
            var color = DigFeedbackUtils.MaterialColor(DigFeedbackUtils.MaterialOf(material));
            float angle = -MathF.PI / 2f + ((float)Random.NextDouble() - 0.5f) * 2.6f;
            float speed = 20f + (float)Random.NextDouble() * 40f;
            var v = new Vector2(MathF.Cos(angle) * speed, MathF.Sin(angle) * speed * 0.5f + fallSpeed * 0.25f);
            DigFeedbackUtils.EmitOne(world, new Vector2(x + 0.5f, y + 0.5f), v, Color.Lerp(color, Color.Black, (float)Random.NextDouble() * 0.3f),
                1.2f + (float)Random.NextDouble() * 1.4f, 0.4f + (float)Random.NextDouble() * 0.3f, true);
        }

        /// <summary>A body landed: dust along its foot, a thud, a shake by momentum when the player is near.</summary>
        public static void Landed(World world, Vector2 bottomCenter, int width, int mass, float speed, bool nearPlayer)
        {
            int puffs = Math.Clamp(width / 4, 1, 6);
            for (int i = 0; i < puffs; i++)
                DigFeedbackUtils.EmitDust(world, bottomCenter + new Vector2(((float)Random.NextDouble() - 0.5f) * width, 0f), new Color(120, 98, 80), 1);
            if (!nearPlayer) return;
            float momentum = mass * speed;
            if (momentum > 2500f) CameraShakeSystem.TriggerShake(world, Math.Min(0.3f, momentum / 40000f));
            EnsureSounds();
            DigFeedbackUtils.SpawnAudio(world, bottomCenter, _thud, Math.Min(0.3f, 0.08f + momentum / 60000f), -0.25f);
        }

        /// <summary>A slab broke on the player or an enemy: a burst and a kick.</summary>
        public static void Hit(World world, Vector2 at, int mass)
        {
            CameraShakeSystem.TriggerShake(world, Math.Min(0.35f, 0.1f + mass / 800f));
            DigFeedbackUtils.EmitDust(world, at, new Color(130, 104, 82), 3);
        }
    }
}
