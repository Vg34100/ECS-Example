using System;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public enum DigImpactMaterial
    {
        Dirt,
        Rock,
        Gold,
        Iron,
        BarGold,
        BarIron,
        Crystal,
        Magma,
        Gem,
    }

    /// <summary>
    /// Digging feel (reference clip): chunky debris in the material's colour thrown back out of the cut, a short dashed
    /// impact ring, small camera shake plus a directional kick, a hit stop (Core/HitStop), continuous drill sparks,
    /// ore pops with a pickup chime. Sounds are synthesized once and never built while AudioOutput.Silent (autoplay).
    /// Cosmetic randomness only (never gameplay), so a shared Random is fine here.
    /// </summary>
    public static class DigFeedbackUtils
    {
        public const int MaxParticles = 900;
        private static readonly Random Random = new Random();
        private static SoundEffect _dirtHit, _rockHit, _oreHit, _barHit, _pickup, _explosion, _hurt, _kill, _drill;

        public static bool IsHitStopActive(World world) => HitStop.IsActive(world);

        /// <summary>Particle colours of the world's active art style (CLASSIC keeps the original fixed colours).</summary>
        public static ECS_Base.Mechanics.Dig.Presentation.DigFxPalette Fx(World world) =>
            ECS_Base.Mechanics.Dig.Presentation.DigArtStyles.GetActive(world).Fx;

        /// <summary>Style colour of a material (callers that pass <see cref="MaterialColor(DigImpactMaterial)"/> get restyled too).</summary>
        public static Color MaterialColor(World world, DigImpactMaterial material) => Fx(world).Material(material);

        /// <summary>Maps a legacy fixed material colour to the active style's colour for that material; other colours pass through.</summary>
        public static Color Restyle(World world, Color color)
        {
            foreach (DigImpactMaterial m in Enum.GetValues(typeof(DigImpactMaterial)))
                if (MaterialColor(m) == color) return Fx(world).Material(m);
            return color;
        }

        /// <summary>One tumbling chunk (presentation effects such as the burrower's dirt spray).</summary>
        public static void EmitChunk(World world, Vector2 center, Vector2 velocity, Color color, float size, float life) =>
            EmitOne(world, center, velocity, color, size, life, true);

        public static Color MaterialColor(DigImpactMaterial material) => material switch
        {
            DigImpactMaterial.Dirt => new Color(150, 98, 60),
            DigImpactMaterial.Rock => new Color(120, 124, 136),
            DigImpactMaterial.Gold => new Color(255, 210, 90),
            DigImpactMaterial.Iron => new Color(176, 128, 100),
            DigImpactMaterial.BarGold => new Color(255, 214, 96),
            DigImpactMaterial.BarIron => new Color(168, 120, 94),
            DigImpactMaterial.Crystal => new Color(140, 240, 245),
            DigImpactMaterial.Gem => new Color(255, 110, 190),
            DigImpactMaterial.Magma => new Color(255, 120, 50),
            _ => Color.White,
        };

        public static DigImpactMaterial MaterialOf(DigCellType cell) => cell switch
        {
            DigCellType.Dirt => DigImpactMaterial.Dirt,
            DigCellType.Gold or DigCellType.Copper or DigCellType.Cobalt or DigCellType.Emberite => DigImpactMaterial.Gold,
            DigCellType.Iron => DigImpactMaterial.Iron,
            DigCellType.Crystal => DigImpactMaterial.Crystal,
            DigCellType.Gem => DigImpactMaterial.Gem,
            DigCellType.Magma => DigImpactMaterial.Magma,
            _ => DigImpactMaterial.Rock,
        };

        /// <summary>
        /// A tool bit into terrain at <paramref name="center"/> moving along <paramref name="direction"/>.
        /// Pickaxe: big chunks, ring, 40 ms stop, kick. Drill (called per tick): a few chunks, sparks, light shake, rare short stops.
        /// </summary>
        public static void TriggerMiningImpact(World world, Vector2 center, Vector2 direction, DigImpactMaterial material, int removedCount, int oreCount, bool isDrill)
        {
            if (direction.LengthSquared() > 0.0001f) direction.Normalize(); else direction = Vector2.UnitY;
            var fx = Fx(world);
            Color color = fx.Material(material);

            if (isDrill)
            {
                HitStop.Trigger(world, 0.014f, minGap: 0.30f);
                CameraShakeSystem.TriggerShake(world, 0.045f);
                DigCameraSystem.Kick(world, direction, 0.18f);
                EmitDebris(world, center, direction, color, Math.Clamp(removedCount / 6 + 1, 1, 4), 0.8f);
                EmitSparks(world, center, direction, 3, material is DigImpactMaterial.Rock or DigImpactMaterial.Crystal ? fx.SparkStone : fx.Spark);
            }
            else
            {
                HitStop.Trigger(world, 0.045f, minGap: 0.08f);
                CameraShakeSystem.TriggerShake(world, 0.16f);
                DigCameraSystem.Kick(world, direction, 0.95f);
                EmitDebris(world, center, direction, color, Math.Clamp(removedCount / 6 + 4, 4, 12), 1.25f); // fewer since bites are bigger: chunks must not hide the player
                EmitRing(world, center, 7f, fx.ImpactRing * 0.9f, 0.16f);
                EmitDust(world, center, color, 3);
            }

            if (oreCount > 0)
            {
                Color glint = material is DigImpactMaterial.Gold or DigImpactMaterial.BarGold ? fx.GlintGold
                    : material == DigImpactMaterial.Crystal ? fx.GlintCrystal : fx.Glint;
                EmitSparks(world, center, -direction, 5, glint);
            }

            PlayMaterialSound(world, center, material, oreCount > 0, isDrill);
        }

        /// <summary>
        /// A pickaxe bite that only cracked hard material (no cell broke yet): a shorter stop, a clink of sparks, a few
        /// chips and a small ring, so each hit on stone reads even before it gives way.
        /// </summary>
        public static void TriggerCrackHit(World world, Vector2 center, Vector2 direction, DigImpactMaterial material)
        {
            if (direction.LengthSquared() > 0.0001f) direction.Normalize(); else direction = Vector2.UnitY;
            var fx = Fx(world);
            Color color = fx.Material(material);
            HitStop.Trigger(world, 0.03f, minGap: 0.08f);
            CameraShakeSystem.TriggerShake(world, 0.12f);
            DigCameraSystem.Kick(world, direction, 0.6f);
            EmitDebris(world, center, direction, color, 3, 0.8f);
            EmitSparks(world, center, direction, 6, fx.SparkStone);
            EmitRing(world, center, 4.5f, fx.ImpactRing * 0.7f, 0.12f);
            PlayMaterialSound(world, center, material, false, false);
        }

        /// <summary>A hard landing: a puff of dust at the feet and a little shake (<paramref name="impact"/> 0..1).</summary>
        public static void TriggerLanding(World world, Vector2 feet, float impact)
        {
            if (impact <= 0.15f) return;
            EmitDust(world, feet, Fx(world).Dust, 1 + (int)(impact * 4f));
            if (impact > 0.5f) CameraShakeSystem.TriggerShake(world, 0.1f * impact);
        }

        /// <summary>Ore collected: a little pop of glints rising off the cut and the pickup chime (pitch up for richer ore).</summary>
        public static void TriggerOrePop(World world, Vector2 center, Color color, int amount)
        {
            color = Restyle(world, color);
            for (int i = 0; i < Math.Clamp(amount, 2, 8); i++)
            {
                float angle = -MathF.PI / 2f + ((float)Random.NextDouble() - 0.5f) * 1.6f;
                var v = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (24f + (float)Random.NextDouble() * 22f);
                Spawn(world, new DigFxParticleComponent { Kind = DigFxKind.Debris, Position = center, Velocity = v, Gravity = 60f, Drag = 1.5f, Lifetime = 0.45f, StartSize = 1.8f, EndSize = 0.6f, StartColor = color, EndColor = Color.Transparent, Spin = 8f });
            }
            EnsureSounds();
            SpawnAudio(world, center, _pickup, 0.2f, Math.Clamp(-0.1f + amount * 0.04f, -0.2f, 0.5f));
        }

        public static void TriggerRewardBurst(World world, Vector2 center, Color color, int count = 8)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (float)Random.NextDouble() * MathF.Tau;
                float speed = 18f + (float)Random.NextDouble() * 20f;
                var v = new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.9f - 0.15f) * speed;
                Spawn(world, new DigFxParticleComponent { Kind = DigFxKind.Spark, Position = center, Velocity = v, Gravity = 18f, Drag = 2f, Lifetime = 0.3f + (float)Random.NextDouble() * 0.12f, StartSize = 2f, EndSize = 0.3f, StartColor = color, EndColor = Color.Transparent });
            }
            EmitRing(world, center, 10f, color, 0.25f);
            EnsureSounds();
            SpawnAudio(world, center, _pickup, 0.22f, 0.12f);
        }

        public static void TriggerExplosionBurst(World world, Vector2 center, float strength = 1.35f)
        {
            HitStop.Trigger(world, 0.06f);
            CameraShakeSystem.TriggerShake(world, 0.45f);
            DigCameraSystem.Kick(world, new Vector2(0f, -1f), strength);
            var fx = Fx(world);
            var ember = fx.Ember;
            for (int i = 0; i < 16; i++)
            {
                float angle = (float)Random.NextDouble() * MathF.Tau;
                EmitOne(world, center, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (30f + (float)Random.NextDouble() * 50f), fx.Smoke, 2.6f, 0.7f, true);
            }
            EmitSparks(world, center, -Vector2.UnitY, 12, ember, spread: MathF.PI);
            EmitRing(world, center, 20f, ember, 0.3f);
            EmitDust(world, center, fx.Dust, 8);
            EnsureSounds();
            SpawnAudio(world, center, _explosion, 0.3f, -0.18f);
        }

        public static void TriggerPlayerHurt(World world, Entity player)
        {
            Vector2 center = world.TryGetComponent<PositionComponent>(player, out var pos) ? pos.Value + new Vector2(3f, 5f) : Vector2.Zero;
            HitStop.Trigger(world, 0.07f);
            CameraShakeSystem.TriggerShake(world, 0.4f);
            var hurt = Fx(world).Hurt;
            EmitSparks(world, center, -Vector2.UnitY, 8, hurt, spread: MathF.PI);
            EmitRing(world, center, 12f, hurt, 0.2f);
            EnsureSounds();
            SpawnAudio(world, center, _hurt, 0.3f, 0f);
        }

        public static void TriggerKill(World world, Vector2 center, Color color, bool big)
        {
            HitStop.Trigger(world, big ? 0.12f : 0.035f, minGap: big ? 0f : 0.1f);
            CameraShakeSystem.TriggerShake(world, big ? 0.6f : 0.12f);
            for (int i = 0; i < (big ? 22 : 8); i++)
            {
                float angle = (float)Random.NextDouble() * MathF.Tau;
                EmitOne(world, center, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (24f + (float)Random.NextDouble() * (big ? 60f : 30f)), color, big ? 2.4f : 1.6f, 0.6f, true);
            }
            EmitRing(world, center, big ? 26f : 9f, color, big ? 0.4f : 0.18f);
            EnsureSounds();
            SpawnAudio(world, center, _kill, 0.24f, big ? -0.4f : 0.1f);
        }

        /// <summary>Cave-in dust where unsupported dirt is falling.</summary>
        public static void TriggerCollapseDust(World world, Vector2 center, int amount)
        {
            EmitDust(world, center, Fx(world).Collapse, Math.Clamp(amount, 1, 6));
            if (amount >= 4) CameraShakeSystem.TriggerShake(world, 0.08f);
        }

        /// <summary>Death: a big burst, long stop, heavy shake.</summary>
        public static void TriggerPlayerDeath(World world, Vector2 center)
        {
            HitStop.Trigger(world, 0.2f);
            CameraShakeSystem.TriggerShake(world, 0.8f);
            var fx = Fx(world);
            for (int i = 0; i < 26; i++)
            {
                float angle = (float)Random.NextDouble() * MathF.Tau;
                EmitOne(world, center, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (30f + (float)Random.NextDouble() * 70f), fx.Death, 2.2f, 0.9f, true);
            }
            EmitRing(world, center, 34f, fx.Hurt, 0.5f);
        }

        /// <summary>A line of text across the top of the screen for a moment (DigScreenRenderSystem).</summary>
        public static void Announce(World world, string text)
        {
            foreach (var e in world.Query<DigScreenComponent>())
            {
                var screen = world.GetComponent<DigScreenComponent>(e);
                screen.Notice = text;
                screen.NoticeTime = 2.4f;
                world.AddComponent(e, screen);
                return;
            }
        }

        public static void EmitSparks(World world, Vector2 center, Vector2 direction, int count, Color color, float spread = 0.9f)
        {
            float baseAngle = MathF.Atan2(-direction.Y, -direction.X); // back out of the cut
            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + ((float)Random.NextDouble() - 0.5f) * 2f * spread;
                float speed = 70f + (float)Random.NextDouble() * 70f;
                Spawn(world, new DigFxParticleComponent { Kind = DigFxKind.Spark, Position = center, Velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed, Gravity = 140f, Drag = 3f, Lifetime = 0.12f + (float)Random.NextDouble() * 0.12f, StartSize = 1f, EndSize = 0.5f, StartColor = color, EndColor = Fx(world).SparkEnd });
            }
        }

        private static void EmitDebris(World world, Vector2 center, Vector2 direction, Color color, int count, float power)
        {
            float baseAngle = MathF.Atan2(-direction.Y, -direction.X);
            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + ((float)Random.NextDouble() - 0.5f) * 2.4f;
                float speed = (40f + (float)Random.NextDouble() * 50f) * power;
                var v = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed + new Vector2(0f, -18f);
                Color shade = Color.Lerp(color, Color.Black, (float)Random.NextDouble() * 0.35f);
                EmitOne(world, center, v, shade, 1.4f + (float)Random.NextDouble() * 1.6f * power, 0.45f + (float)Random.NextDouble() * 0.35f, true);
            }
        }

        internal static void EmitOne(World world, Vector2 center, Vector2 velocity, Color color, float size, float life, bool collides)
        {
            Spawn(world, new DigFxParticleComponent
            {
                Kind = DigFxKind.Debris, Position = center, Velocity = velocity, Gravity = 260f, Drag = 0.8f, Lifetime = life,
                StartSize = size, EndSize = size * 0.6f, StartColor = color, EndColor = new Color(color, 0),
                Rotation = (float)Random.NextDouble() * MathF.Tau, Spin = ((float)Random.NextDouble() - 0.5f) * 24f, Collides = collides,
            });
        }

        public static void EmitRing(World world, Vector2 center, float radius, Color color, float life)
        {
            Spawn(world, new DigFxParticleComponent { Kind = DigFxKind.Ring, Position = center, Lifetime = life, StartSize = radius * 0.35f, EndSize = radius, StartColor = color, EndColor = new Color(color, 0), Rotation = (float)Random.NextDouble() });
        }

        internal static void EmitDust(World world, Vector2 center, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var v = new Vector2(((float)Random.NextDouble() - 0.5f) * 14f, -4f - (float)Random.NextDouble() * 9f);
                Spawn(world, new DigFxParticleComponent { Kind = DigFxKind.Dust, Position = center + new Vector2(((float)Random.NextDouble() - 0.5f) * 6f, 0f), Velocity = v, Gravity = -2f, Drag = 1.2f, Lifetime = 0.5f + (float)Random.NextDouble() * 0.3f, StartSize = 2.2f, EndSize = 4.5f, StartColor = new Color(color, 150), EndColor = new Color(color, 0) });
            }
        }

        private static int _particleCount;

        internal static void Spawn(World world, DigFxParticleComponent particle)
        {
            if (_particleCount >= MaxParticles) return;
            var entity = world.CreateEntity();
            world.AddComponent(entity, particle);
        }

        /// <summary>DigFeedbackSystem reports the live count each frame (caps spawning).</summary>
        public static void SetParticleCount(int count) => _particleCount = count;

        public static void TriggerDrillHum(World world, Vector2 center)
        {
            EnsureSounds();
            SpawnAudio(world, center, _drill, 0.08f, (float)Random.NextDouble() * 0.2f - 0.1f);
        }

        private static void PlayMaterialSound(World world, Vector2 position, DigImpactMaterial material, bool isPickup, bool isDrill)
        {
            EnsureSounds();
            SoundEffect sound = material switch
            {
                DigImpactMaterial.Dirt => _dirtHit,
                DigImpactMaterial.Rock => _rockHit,
                DigImpactMaterial.Gold => _oreHit,
                DigImpactMaterial.Iron => _oreHit,
                DigImpactMaterial.Crystal => _oreHit,
                DigImpactMaterial.Gem => _oreHit,
                DigImpactMaterial.BarGold => _barHit,
                DigImpactMaterial.BarIron => _barHit,
                _ => _dirtHit,
            };
            SpawnAudio(world, position, sound, isDrill ? 0.12f : 0.22f, PitchFor(material));
        }

        private static float PitchFor(DigImpactMaterial material) => material switch
        {
            DigImpactMaterial.Dirt => -0.15f,
            DigImpactMaterial.Rock => -0.28f,
            DigImpactMaterial.Gold => 0.18f,
            DigImpactMaterial.Crystal => 0.4f,
            DigImpactMaterial.Gem => 0.55f,
            DigImpactMaterial.Iron => -0.02f,
            DigImpactMaterial.BarGold => -0.08f,
            DigImpactMaterial.BarIron => -0.14f,
            _ => 0f,
        };

        internal static void SpawnAudio(World world, Vector2 position, SoundEffect sound, float volume, float pitch)
        {
            if (sound == null || AudioOutput.Silent)
                return;
            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(position.X, position.Y));
            world.AddComponent(entity, new AudioComponent(sound) { Volume = volume, Pitch = pitch, Is3D = false, PlayOnce = true, ShouldPlay = true });
        }

        private static void EnsureSounds()
        {
            if (AudioOutput.Silent) return; // autoplay / tests: never build or open audio
            _dirtHit ??= CreateNoiseHit(130f, 0.045f, 0.28f);
            _rockHit ??= CreateNoiseHit(220f, 0.035f, 0.16f);
            _oreHit ??= CreateToneHit(540f, 760f, 0.055f, 0.22f);
            _barHit ??= CreateToneHit(160f, 105f, 0.08f, 0.26f);
            _pickup ??= CreateToneHit(660f, 1180f, 0.07f, 0.16f);
            _explosion ??= CreateNoiseHit(78f, 0.14f, 0.34f);
            _hurt ??= CreateToneHit(300f, 120f, 0.12f, 0.24f);
            _kill ??= CreateToneHit(420f, 180f, 0.09f, 0.2f);
            _drill ??= CreateNoiseHit(900f, 0.03f, 0.1f);
        }

        internal static SoundEffect CreateNoiseHit(float lowpass, float duration, float volume)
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

        internal static SoundEffect CreateToneHit(float startFreq, float endFreq, float duration, float volume)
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
