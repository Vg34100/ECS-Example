using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using ECS_Base.Mechanics.Audio.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public enum DigImpactMaterial
    {
        Dirt,
        Rock,
        Gold,
        Iron,
        BarGold,
        BarIron
    }

    public static class DigFeedbackUtils
    {
        private static readonly Random Random = new Random();
        private static SoundEffect _dirtHit;
        private static SoundEffect _rockHit;
        private static SoundEffect _oreHit;
        private static SoundEffect _barHit;
        private static SoundEffect _pickup;
        private static SoundEffect _explosion;

        public static bool IsHitStopActive(World world)
        {
            foreach (var entity in world.Query<DigFeedbackStateComponent>())
            {
                var feedback = world.GetComponent<DigFeedbackStateComponent>(entity);
                return feedback.HitStopTimer > 0f;
            }

            return false;
        }

        public static void TriggerMiningImpact(
            World world,
            Vector2 center,
            Vector2 direction,
            DigImpactMaterial material,
            int removedCount,
            int oreCount,
            bool isDrill)
        {
            Entity feedbackEntity = EnsureFeedbackEntity(world);
            var feedback = world.GetComponent<DigFeedbackStateComponent>(feedbackEntity);

            float hitStop = removedCount > 0 ? (isDrill ? 0.020f : 0.035f) : 0f;
            feedback.HitStopTimer = Math.Max(feedback.HitStopTimer, hitStop);
            feedback.CameraKickTimer = 0.10f;
            feedback.CameraKickDuration = 0.10f;
            feedback.CameraKickStrength = isDrill ? 0.55f : 0.95f;
            feedback.CameraKickDirection = direction;
            world.AddComponent(feedbackEntity, feedback);
            DigCameraSystem.Kick(world, direction, isDrill ? 0.55f : 0.95f);

            EmitMaterialBurst(world, center, material, removedCount, oreCount, isDrill);
            PlayMaterialSound(world, center, material, oreCount > 0);
        }

        public static void TriggerRewardBurst(World world, Vector2 center, Color color, int count = 8)
        {
            EnsureFeedbackEntity(world);

            for (int i = 0; i < count; i++)
            {
                float angle = ((float)Random.NextDouble() * MathF.Tau);
                float speed = 18f + ((float)Random.NextDouble() * 20f);
                Vector2 velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.9f - 0.15f) * speed;
                SpawnParticle(world, center, velocity, new Vector2(0f, 18f), 0.24f + ((float)Random.NextDouble() * 0.12f), 2.0f, 0.2f, color, Color.Transparent);
            }

            SpawnAudio(world, center, _pickup ?? CreateToneHit(520f, 860f, 0.06f, 0.16f), 0.22f, 0.12f);
        }

        public static void TriggerExplosionBurst(World world, Vector2 center, float strength = 1.35f)
        {
            Entity feedbackEntity = EnsureFeedbackEntity(world);
            var feedback = world.GetComponent<DigFeedbackStateComponent>(feedbackEntity);
            feedback.CameraKickTimer = 0.12f;
            feedback.CameraKickDuration = 0.12f;
            feedback.CameraKickStrength = Math.Max(feedback.CameraKickStrength, strength);
            feedback.CameraKickDirection = new Vector2(0f, -1f);
            world.AddComponent(feedbackEntity, feedback);
            DigCameraSystem.Kick(world, new Vector2(0f, -1f), strength);

            Color smoke = new Color(98, 88, 82);
            Color ember = new Color(255, 176, 92);

            for (int i = 0; i < 14; i++)
            {
                float angle = ((float)Random.NextDouble() * MathF.Tau);
                float speed = 18f + ((float)Random.NextDouble() * 26f);
                Vector2 velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed;
                SpawnParticle(world, center, velocity, new Vector2(0f, 22f), 0.18f + ((float)Random.NextDouble() * 0.16f), 2.3f, 0.3f, ember, Color.Transparent);
            }

            for (int i = 0; i < 10; i++)
            {
                Vector2 velocity = new Vector2(
                    ((float)Random.NextDouble() - 0.5f) * 10f,
                    -3f - ((float)Random.NextDouble() * 10f));
                SpawnParticle(world, center, velocity, new Vector2(0f, 8f), 0.38f + ((float)Random.NextDouble() * 0.18f), 2.8f, 1.0f, new Color(smoke, 180), Color.Transparent);
            }

            EnsureSounds();
            SpawnAudio(world, center, _explosion, 0.28f, -0.18f);
        }

        private static Entity EnsureFeedbackEntity(World world)
        {
            foreach (var entity in world.Query<DigFeedbackStateComponent>())
                return entity;

            var created = world.CreateEntity();
            world.AddComponent(created, new DigFeedbackStateComponent());
            return created;
        }

        private static void EmitMaterialBurst(World world, Vector2 center, DigImpactMaterial material, int removedCount, int oreCount, bool isDrill)
        {
            Color dust = material switch
            {
                DigImpactMaterial.Dirt => new Color(135, 88, 54),
                DigImpactMaterial.Rock => new Color(110, 110, 120),
                DigImpactMaterial.Gold => new Color(255, 214, 96),
                DigImpactMaterial.Iron => new Color(168, 120, 94),
                DigImpactMaterial.BarGold => new Color(255, 214, 96),
                DigImpactMaterial.BarIron => new Color(168, 120, 94),
                _ => Color.White
            };

            int count = Math.Clamp(removedCount + (isDrill ? 2 : 4), 4, 18);
            for (int i = 0; i < count; i++)
            {
                float angle = ((float)Random.NextDouble() * MathF.Tau);
                float speed = 14f + ((float)Random.NextDouble() * (isDrill ? 18f : 26f));
                Vector2 velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.8f - 0.2f) * speed;
                SpawnParticle(world, center, velocity, new Vector2(0f, 34f), 0.20f + ((float)Random.NextDouble() * 0.18f), 1.5f, 0.3f, dust, Color.Transparent);
            }

            if (removedCount >= 6)
            {
                for (int i = 0; i < 5; i++)
                {
                    Vector2 velocity = new Vector2(
                        ((float)Random.NextDouble() - 0.5f) * 8f,
                        -2f - ((float)Random.NextDouble() * 6f));
                    SpawnParticle(world, center, velocity, new Vector2(0f, 8f), 0.45f + ((float)Random.NextDouble() * 0.2f), 2.2f, 1.1f, new Color(dust, 180), Color.Transparent);
                }
            }

            if (oreCount > 0)
            {
                Color sparkle = material is DigImpactMaterial.Gold or DigImpactMaterial.BarGold
                    ? new Color(255, 244, 150)
                    : new Color(215, 210, 205);

                for (int i = 0; i < 8; i++)
                {
                    float angle = ((float)Random.NextDouble() * MathF.Tau);
                    float speed = 20f + ((float)Random.NextDouble() * 18f);
                    Vector2 velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed;
                    SpawnParticle(world, center, velocity, new Vector2(0f, 16f), 0.25f, 1.6f, 0.1f, sparkle, Color.Transparent);
                }
            }
        }

        private static void SpawnParticle(World world, Vector2 position, Vector2 velocity, Vector2 acceleration, float lifetime, float startScale, float endScale, Color startColor, Color endColor)
        {
            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(position.X, position.Y));
            world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, startColor, new Vector2(startScale, startScale)));
            world.AddComponent(entity, new DigFeedbackParticleComponent(velocity, acceleration, lifetime, startScale, endScale, startColor, endColor));
        }

        private static void PlayMaterialSound(World world, Vector2 position, DigImpactMaterial material, bool isPickup)
        {
            EnsureSounds();

            SoundEffect sound = material switch
            {
                DigImpactMaterial.Dirt => _dirtHit,
                DigImpactMaterial.Rock => _rockHit,
                DigImpactMaterial.Gold => _oreHit,
                DigImpactMaterial.Iron => _oreHit,
                DigImpactMaterial.BarGold => _barHit,
                DigImpactMaterial.BarIron => _barHit,
                _ => _dirtHit
            };

            SpawnAudio(world, position, sound, 0.22f, PitchFor(material));

            if (isPickup)
                SpawnAudio(world, position, _pickup, 0.18f, material is DigImpactMaterial.Gold or DigImpactMaterial.BarGold ? 0.25f : -0.08f);
        }

        private static float PitchFor(DigImpactMaterial material)
        {
            return material switch
            {
                DigImpactMaterial.Dirt => -0.15f,
                DigImpactMaterial.Rock => -0.28f,
                DigImpactMaterial.Gold => 0.18f,
                DigImpactMaterial.Iron => -0.02f,
                DigImpactMaterial.BarGold => -0.08f,
                DigImpactMaterial.BarIron => -0.14f,
                _ => 0f
            };
        }

        private static void SpawnAudio(World world, Vector2 position, SoundEffect sound, float volume, float pitch)
        {
            if (sound == null)
                return;

            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(position.X, position.Y));
            world.AddComponent(entity, new AudioComponent(sound)
            {
                Volume = volume,
                Pitch = pitch,
                Is3D = false,
                PlayOnce = true,
                ShouldPlay = true
            });
        }

        private static void EnsureSounds()
        {
            _dirtHit ??= CreateNoiseHit(130f, 0.045f, 0.28f);
            _rockHit ??= CreateNoiseHit(220f, 0.035f, 0.16f);
            _oreHit ??= CreateToneHit(540f, 760f, 0.055f, 0.22f);
            _barHit ??= CreateToneHit(160f, 105f, 0.08f, 0.26f);
            _pickup ??= CreateToneHit(520f, 860f, 0.06f, 0.16f);
            _explosion ??= CreateNoiseHit(78f, 0.14f, 0.34f);
        }

        private static SoundEffect CreateNoiseHit(float lowpass, float duration, float volume)
        {
            const int sampleRate = 22050;
            int samples = (int)(sampleRate * duration);
            byte[] buffer = new byte[samples * 2];
            float last = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float noise = ((float)Random.NextDouble() * 2f) - 1f;
                last += (noise - last) * MathF.Min(1f, lowpass / sampleRate * 4f);
                float env = MathF.Pow(1f - t, 2.6f) * volume;
                short sample = (short)Math.Clamp(last * env * short.MaxValue, short.MinValue, short.MaxValue);
                buffer[i * 2] = (byte)(sample & 0xff);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xff);
            }

            return new SoundEffect(buffer, sampleRate, AudioChannels.Mono);
        }

        private static SoundEffect CreateToneHit(float startFreq, float endFreq, float duration, float volume)
        {
            const int sampleRate = 22050;
            int samples = (int)(sampleRate * duration);
            byte[] buffer = new byte[samples * 2];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float freq = MathHelper.Lerp(startFreq, endFreq, t);
                phase += MathF.Tau * freq / sampleRate;
                float wave = MathF.Sin(phase) * 0.7f + MathF.Sin(phase * 0.5f) * 0.3f;
                float env = MathF.Pow(1f - t, 2.2f) * volume;
                short sample = (short)Math.Clamp(wave * env * short.MaxValue, short.MinValue, short.MaxValue);
                buffer[i * 2] = (byte)(sample & 0xff);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xff);
            }

            return new SoundEffect(buffer, sampleRate, AudioChannels.Mono);
        }
    }
}
