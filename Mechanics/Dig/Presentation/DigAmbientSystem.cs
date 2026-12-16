using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    public enum DigAmbientKind : byte { Mote, Drip, Splash, Grit, Ash, Firefly, Spore, Ember }

    /// <summary>The three ambient layers that run together in the mix (each was a single-select option before 2026-12-15).</summary>
    public enum DigAmbientLayer { Motes = 0, Falls = 1, Glow = 2 }

    /// <summary>One ambient particle (world pixels).</summary>
    public struct DigAmbientParticle
    {
        public Vector2 Position, Velocity;
        public float Age, Life, Phase, Hang;
        public DigAmbientKind Kind;
        public Color Color;
    }

    /// <summary>
    /// The ambient particles of the camera's view (scenario ambient:mix|off, dev F10): all three layers at once (lamp-lit
    /// motes; drips, grit and ash; biome glow), each thinner than when it ran alone, sharing one fixed pool
    /// (<see cref="Capacity"/>), spawned only in air cells inside the view, culled when they leave it or touch
    /// rock. Pure CPU (no GPU types) so tests can step it. Brightness comes from the lamp (motes, drips, grit) or the
    /// particle itself (fireflies, spores, embers); everything fades out next to actors so nothing covers a miner,
    /// enemy or telegraph.
    /// </summary>
    public sealed class DigAmbientField
    {
        public const int Capacity = 160;
        /// <summary>Target population per 100x100 world px of view, per layer in the mix (alone they were 9 / 2.5 / 5;
        /// together they share <see cref="Capacity"/>, scaled down evenly if the view is big).</summary>
        public const float MotesPer10k = 5f, DripsPer10k = 1.6f, GlowPer10k = 3f;
        public const float ActorClearRadius = 9f, ActorFadeRadius = 18f;

        private readonly DigAmbientParticle[] _pool = new DigAmbientParticle[Capacity];
        private int _count;
        private readonly Random _random;
        private float _spawnDebt;

        public DigAmbientField(int seed) { _random = new Random(seed); }

        public int Count => _count;
        public ReadOnlySpan<DigAmbientParticle> Particles => new ReadOnlySpan<DigAmbientParticle>(_pool, 0, _count);

        public void Clear() { _count = 0; _spawnDebt = 0f; }

        private readonly int[] _layerCount = new int[3];

        public static DigAmbientLayer LayerOf(DigAmbientKind kind) => kind switch
        {
            DigAmbientKind.Mote => DigAmbientLayer.Motes,
            DigAmbientKind.Firefly or DigAmbientKind.Spore or DigAmbientKind.Ember => DigAmbientLayer.Glow,
            _ => DigAmbientLayer.Falls,
        };

        /// <summary>Target count of one layer for the view (0 when off); the three targets together never pass Capacity.</summary>
        public static int TargetCount(DigAmbientMode mode, DigAmbientLayer layer, Rectangle view)
        {
            if (mode == DigAmbientMode.Off) return 0;
            float area = view.Width * (long)view.Height / 10000f;
            float total = area * (MotesPer10k + DripsPer10k + GlowPer10k);
            float scale = total > Capacity ? Capacity / total : 1f;
            float per = layer switch { DigAmbientLayer.Motes => MotesPer10k, DigAmbientLayer.Falls => DripsPer10k, _ => GlowPer10k };
            return (int)(area * per * scale);
        }

        public static int TargetCount(DigAmbientMode mode, Rectangle view) =>
            TargetCount(mode, DigAmbientLayer.Motes, view) + TargetCount(mode, DigAmbientLayer.Falls, view) + TargetCount(mode, DigAmbientLayer.Glow, view);

        public int CountOf(DigAmbientLayer layer)
        {
            int n = 0;
            for (int i = 0; i < _count; i++) if (LayerOf(_pool[i].Kind) == layer) n++;
            return n;
        }

        /// <summary>Advances every particle, culls the dead, tops the pool up toward the target for the view.</summary>
        public void Step(in DigWorldComponent map, Rectangle view, DigAmbientMode mode, float dt)
        {
            if (mode == DigAmbientMode.Off) { Clear(); return; }
            var area = view;
            area.Inflate(24, 24);
            for (int i = 0; i < _count; i++)
            {
                ref var p = ref _pool[i];
                Advance(ref p, map, dt);
                bool dead = p.Age >= p.Life || !area.Contains((int)p.Position.X, (int)p.Position.Y) || DigWorldUtils.IsSolid(map, (int)MathF.Floor(p.Position.X), (int)MathF.Floor(p.Position.Y));
                if (dead && p.Kind == DigAmbientKind.Drip && p.Hang <= 0f && p.Age < p.Life && area.Contains((int)p.Position.X, (int)p.Position.Y))
                    Splash(p.Position - new Vector2(0f, 1f), p.Color);
                if (dead) { _pool[i] = _pool[--_count]; i--; }
            }

            int target = TargetCount(mode, view);
            if (_count >= target) return;
            for (int l = 0; l < 3; l++) _layerCount[l] = 0;
            for (int i = 0; i < _count; i++) _layerCount[(int)LayerOf(_pool[i].Kind)]++;
            // Spawn a few per frame (no pop-in burst after a camera jump beyond one second's worth), always into the
            // layer furthest below its own target.
            _spawnDebt += Math.Max(1f, target * 0.6f) * dt;
            int tries = 0;
            while (_spawnDebt >= 1f && _count < target && tries++ < 24)
            {
                int pick = -1; float worst = 1f;
                for (int l = 0; l < 3; l++)
                {
                    int want = TargetCount(mode, (DigAmbientLayer)l, view);
                    if (want <= 0) continue;
                    float fill = _layerCount[l] / (float)want;
                    if (fill < worst) { worst = fill; pick = l; }
                }
                if (pick < 0) break;
                int before = _count;
                if (TrySpawn(map, view, (DigAmbientLayer)pick)) { _spawnDebt -= 1f; _layerCount[pick] += _count - before; }
            }
            _spawnDebt = Math.Min(_spawnDebt, 4f);
        }

        private void Advance(ref DigAmbientParticle p, in DigWorldComponent map, float dt)
        {
            p.Age += dt;
            if (p.Age < 0f) return; // a trickle's later grains wait their turn
            switch (p.Kind)
            {
                case DigAmbientKind.Mote:
                    p.Velocity += new Vector2(MathF.Sin(p.Phase + p.Age * 0.9f) * 1.6f, MathF.Cos(p.Phase * 1.7f + p.Age * 0.6f) * 1.1f) * dt;
                    p.Velocity *= 1f - 0.4f * dt;
                    break;
                case DigAmbientKind.Drip:
                    if (p.Hang > 0f) { p.Hang -= dt; return; }
                    p.Velocity.Y = Math.Min(180f, p.Velocity.Y + 260f * dt);
                    break;
                case DigAmbientKind.Splash:
                    p.Velocity.Y += 140f * dt;
                    break;
                case DigAmbientKind.Grit:
                    p.Velocity.Y = Math.Min(60f, p.Velocity.Y + 90f * dt);
                    break;
                case DigAmbientKind.Ash:
                    p.Velocity.X = MathF.Sin(p.Phase + p.Age * 1.3f) * 4f;
                    break;
                case DigAmbientKind.Firefly:
                    p.Velocity += new Vector2(MathF.Sin(p.Phase + p.Age * 1.7f), MathF.Cos(p.Phase * 1.3f + p.Age * 1.1f)) * (9f * dt);
                    p.Velocity *= 1f - 0.8f * dt;
                    break;
                case DigAmbientKind.Spore:
                    p.Velocity.X = MathF.Sin(p.Phase + p.Age * 0.8f) * 2.5f;
                    break;
                case DigAmbientKind.Ember:
                    p.Velocity.X += MathF.Sin(p.Phase + p.Age * 3f) * 6f * dt;
                    break;
            }
            p.Position += p.Velocity * dt;
        }

        private bool TrySpawn(in DigWorldComponent map, Rectangle view, DigAmbientLayer layer)
        {
            if (_count >= Capacity) return false;
            int x = view.X + _random.Next(Math.Max(1, view.Width));
            int y = view.Y + _random.Next(Math.Max(1, view.Height));
            if (y < map.SurfaceY || DigWorldUtils.IsSolid(map, x, y)) return false;
            var biome = DigBiomes.At(map, y);
            var p = new DigAmbientParticle { Position = new Vector2(x + 0.5f, y + 0.5f), Phase = (float)(_random.NextDouble() * MathF.Tau) };
            switch (layer)
            {
                case DigAmbientLayer.Motes:
                    // Floating dust: slow, long-lived, pale; the lamp makes it glint.
                    p.Kind = DigAmbientKind.Mote;
                    p.Life = 5f + (float)_random.NextDouble() * 6f;
                    p.Velocity = new Vector2((float)_random.NextDouble() * 4f - 2f, (float)_random.NextDouble() * 3f - 1.8f);
                    p.Color = biome == DigBiomes.Deep ? new Color(255, 196, 150) : biome == DigBiomes.Caverns ? new Color(210, 228, 240) : new Color(240, 220, 180);
                    break;
                case DigAmbientLayer.Falls:
                {
                    // Something falls from a ceiling: find the rock above this air cell (within 40 px).
                    int top = y;
                    while (top > y - 40 && !DigWorldUtils.IsSolid(map, x, top - 1)) top--;
                    if (top <= y - 40 || top < map.SurfaceY) return false;
                    p.Position = new Vector2(x + 0.5f, top + 0.5f);
                    if (biome == DigBiomes.Caverns)
                    {
                        p.Kind = DigAmbientKind.Drip; p.Hang = 0.5f + (float)_random.NextDouble() * 1.2f; p.Life = p.Hang + 3f;
                        p.Color = new Color(150, 210, 240);
                    }
                    else if (biome == DigBiomes.Deep)
                    {
                        p.Kind = DigAmbientKind.Ash; p.Life = 6f + (float)_random.NextDouble() * 4f;
                        p.Velocity = new Vector2(0f, 5f + (float)_random.NextDouble() * 5f);
                        p.Color = (_random.Next(5) == 0) ? new Color(255, 150, 70) : new Color(120, 104, 110);
                    }
                    else
                    {
                        p.Kind = DigAmbientKind.Grit; p.Life = 3f; p.Velocity = new Vector2((float)_random.NextDouble() * 2f - 1f, 4f);
                        p.Color = new Color(170, 120, 84);
                        // A little trickle: two more grains behind the first.
                        for (int k = 1; k <= 2 && _count < Capacity - 1; k++)
                        {
                            var g = p; g.Position.Y -= k * 0.5f; g.Age = -0.12f * k; g.Velocity.X += k * 0.3f;
                            _pool[_count++] = g;
                        }
                    }
                    break;
                }
                case DigAmbientLayer.Glow:
                    if (biome == DigBiomes.Deep)
                    {
                        p.Kind = DigAmbientKind.Ember; p.Life = 2.5f + (float)_random.NextDouble() * 2.5f;
                        p.Velocity = new Vector2((float)_random.NextDouble() * 4f - 2f, -(8f + (float)_random.NextDouble() * 10f));
                        p.Color = _random.Next(3) == 0 ? new Color(255, 210, 120) : new Color(255, 120, 50);
                    }
                    else if (biome == DigBiomes.Caverns)
                    {
                        p.Kind = DigAmbientKind.Spore; p.Life = 6f + (float)_random.NextDouble() * 5f;
                        p.Velocity = new Vector2(0f, -(2f + (float)_random.NextDouble() * 2.5f));
                        p.Color = _random.Next(3) == 0 ? new Color(236, 130, 214) : new Color(96, 236, 214);
                    }
                    else
                    {
                        p.Kind = DigAmbientKind.Firefly; p.Life = 6f + (float)_random.NextDouble() * 6f;
                        p.Color = new Color(200, 240, 110);
                    }
                    break;
                default:
                    return false;
            }
            _pool[_count++] = p;
            return true;
        }

        private void Splash(Vector2 at, Color color)
        {
            for (int k = 0; k < 2 && _count < Capacity; k++)
            {
                _pool[_count++] = new DigAmbientParticle
                {
                    Kind = DigAmbientKind.Splash, Position = at, Life = 0.35f, Color = color,
                    Velocity = new Vector2(k == 0 ? -14f : 14f, -22f - (float)_random.NextDouble() * 10f),
                };
            }
        }

        /// <summary>0..1 fade near an actor: invisible within <see cref="ActorClearRadius"/>, full beyond <see cref="ActorFadeRadius"/>.</summary>
        public static float ActorFade(Vector2 at, List<Vector2> actors)
        {
            float best = float.MaxValue;
            foreach (var a in actors) best = Math.Min(best, Vector2.DistanceSquared(at, a));
            float d = MathF.Sqrt(best);
            return MathHelper.Clamp((d - ActorClearRadius) / (ActorFadeRadius - ActorClearRadius), 0f, 1f);
        }

        /// <summary>Opacity of a particle before the actor fade: lamp-lit kinds by the nearest light, glowing kinds by
        /// their own pulse; all fade in and out over their life.</summary>
        public static float Brightness(in DigAmbientParticle p, float light)
        {
            float life = p.Life <= 0f ? 0f : MathHelper.Clamp(Math.Min(p.Age / 0.6f, (p.Life - p.Age) / 0.8f), 0f, 1f);
            switch (p.Kind)
            {
                case DigAmbientKind.Mote: return life * (0.14f + 0.8f * light);
                case DigAmbientKind.Drip: return Math.Max(0f, 0.25f + 0.65f * light) * (p.Hang > 0f ? 0.8f : 1f);
                case DigAmbientKind.Splash: return (0.3f + 0.6f * light) * MathHelper.Clamp((p.Life - p.Age) / p.Life, 0f, 1f);
                case DigAmbientKind.Grit: return life * (0.18f + 0.7f * light);
                case DigAmbientKind.Ash: return life * (p.Color.R > 200 ? 0.8f : 0.15f + 0.6f * light);
                case DigAmbientKind.Firefly: return life * (0.25f + 0.75f * MathF.Max(0f, MathF.Sin(p.Phase + p.Age * 2.2f)));
                case DigAmbientKind.Spore: return life * (0.45f + 0.25f * MathF.Sin(p.Phase + p.Age * 1.5f));
                case DigAmbientKind.Ember: return life * (0.6f + 0.4f * MathF.Sin(p.Phase + p.Age * 11f));
                default: return life;
            }
        }
    }

    /// <summary>
    /// Draws the ambient field over the darkness (world overlay, before the gameplay FX): 1-world-pixel points, a
    /// soft additive halo on the glowing kinds. Runs only in styled art and in a run (the field lives per world).
    /// </summary>
    public sealed class DigAmbientSystem : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _batch?.Dispose();
            _halo?.Dispose();
        }

        private readonly SpriteBatch _batch;
        private readonly CameraSystem _camera;
        private readonly Texture2D _pixel;
        private readonly Texture2D _halo;
        private DigAmbientField _field;
        private readonly List<Vector2> _actors = new List<Vector2>();
        private readonly List<(Vector2 At, float Radius)> _lights = new List<(Vector2, float)>();

        public DigAmbientSystem(GraphicsDevice device, CameraSystem camera)
        {
            _batch = new SpriteBatch(device);
            _camera = camera;
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(device);
            const int size = 9;
            var data = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(size / 2, size / 2)) / (size / 2f);
                    float a = MathHelper.Clamp(1f - d, 0f, 1f);
                    data[y * size + x] = Color.White * (a * a);
                }
            _halo = new Texture2D(device, size, size);
            _halo.SetData(data);
        }

        public DigAmbientField Field => _field;

        public static Rectangle ViewRect(World world)
        {
            var a = CameraSystem.ScreenToWorld(world, Vector2.Zero);
            var b = CameraSystem.ScreenToWorld(world, new Vector2(1280, 720));
            return new Rectangle((int)MathF.Floor(a.X), (int)MathF.Floor(a.Y), (int)MathF.Ceiling(b.X - a.X), (int)MathF.Ceiling(b.Y - a.Y));
        }

        public void Update(World world, float deltaTime)
        {
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map) || !DigWorldUtils.TryGetRun(world, out _, out _)) return;
            _field ??= new DigAmbientField(map.Seed);
            var mode = DigArtStyles.GetActive(world).UsesStyledRenderer ? DigPresentation.Get(world).Ambient : DigAmbientMode.Off;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            _field.Step(map, ViewRect(world), mode, Math.Min(deltaTime, 0.1f));
            _stepMs += timer.Elapsed.TotalMilliseconds;
            if (++_frames >= 600)
            {
                Console.WriteLine($"[dig-ambient] {DigPresentation.Name(mode)}: {_field.Count}/{DigAmbientField.Capacity} particles (motes {_field.CountOf(DigAmbientLayer.Motes)}, falls {_field.CountOf(DigAmbientLayer.Falls)}, glow {_field.CountOf(DigAmbientLayer.Glow)}), step {_stepMs / _frames:0.000} ms/frame, view {ViewRect(world)}");
                _frames = 0; _stepMs = 0;
            }
        }

        private int _frames;
        private double _stepMs;

        public void Draw(World world)
        {
            if (_field == null || _field.Count == 0 || !DigWorldUtils.TryGetRun(world, out _, out _)) return;
            _actors.Clear();
            foreach (var e in world.Query<StatsComponent, PositionComponent>())
                _actors.Add(world.GetComponent<PositionComponent>(e).Value + new Vector2(3f, 5f));
            _lights.Clear();
            // The helmet lamp first (the miner's own light catches the dust), then any other light source.
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>())
            {
                float lantern = world.GetComponent<DigPlayerComponent>(e).LanternRadius;
                _lights.Add((world.GetComponent<PositionComponent>(e).Value + new Vector2(3f, 2f), Math.Max(40f, lantern * 1.1f)));
            }
            foreach (var e in world.Query<LightSourceComponent, PositionComponent>())
            {
                var light = world.GetComponent<LightSourceComponent>(e);
                if (light.Radius > 1f) _lights.Add((world.GetComponent<PositionComponent>(e).Value + new Vector2(3f, 3f), light.Radius));
            }

            var view = _camera.GetViewMatrix(world);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, transformMatrix: view);
            foreach (var p in _field.Particles)
            {
                if (p.Age < 0f) continue;
                float alpha = DigAmbientField.Brightness(p, LightAt(p.Position)) * DigAmbientField.ActorFade(p.Position, _actors);
                if (alpha <= 0.01f) continue;
                var at = new Vector2(MathF.Floor(p.Position.X), MathF.Floor(p.Position.Y));
                var size = p.Kind == DigAmbientKind.Drip && p.Hang <= 0f ? new Vector2(1f, 2f) : Vector2.One;
                _batch.Draw(_pixel, at, null, p.Color * alpha, 0f, Vector2.Zero, size, SpriteEffects.None, 0f);
            }
            _batch.End();

            // Soft halos on the self-lit kinds (additive, faint).
            _batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, transformMatrix: view);
            foreach (var p in _field.Particles)
            {
                if (p.Age < 0f || (p.Kind != DigAmbientKind.Firefly && p.Kind != DigAmbientKind.Spore && p.Kind != DigAmbientKind.Ember && !(p.Kind == DigAmbientKind.Ash && p.Color.R > 200))) continue;
                float alpha = DigAmbientField.Brightness(p, 0f) * DigAmbientField.ActorFade(p.Position, _actors) * 0.35f;
                if (alpha <= 0.01f) continue;
                _batch.Draw(_halo, p.Position + new Vector2(0.5f), null, p.Color * alpha, 0f, new Vector2(_halo.Width / 2f), 0.8f, SpriteEffects.None, 0f);
            }
            _batch.End();
        }

        private float LightAt(Vector2 at)
        {
            float best = 0f;
            foreach (var (pos, radius) in _lights)
            {
                float d = Vector2.Distance(at, pos) / radius;
                if (d < 1f) best = Math.Max(best, (1f - d) * (1f - d));
            }
            return best;
        }
    }
}
