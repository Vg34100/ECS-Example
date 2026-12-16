using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// Coloured light over the darkness (additive, world space, styled looks only): the helmet lamp's warm beam in
    /// the facing direction, terminal and lantern glows, the lift beacon, the relic and nest heart, and the hot
    /// breath of magma on screen. Kept faint so silhouettes and collision always read (findings.md).
    /// </summary>
    public sealed class DigGlowRenderSystem : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _batch?.Dispose();
            _radial?.Dispose();
            _cone?.Dispose();
        }

        private readonly SpriteBatch _batch;
        private readonly CameraSystem _camera;
        private readonly Texture2D _radial;
        private readonly Texture2D _cone;
        private readonly Texture2D _pixel;
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

        public DigGlowRenderSystem(GraphicsDevice device, CameraSystem camera)
        {
            _batch = new SpriteBatch(device);
            _camera = camera;
            _radial = MakeRadial(device, 64);
            _cone = MakeCone(device, 96, 64);
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(device);
        }

        public void Draw(World world)
        {
            var style = DigArtStyles.GetActive(world);
            if (!style.UsesStyledRenderer || !DigWorldUtils.TryGetWorld(world, out _, out var map)) return;
            float time = (float)_clock.Elapsed.TotalSeconds;
            var view = _camera.GetViewMatrix(world);
            _batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, transformMatrix: view);

            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                var bounds = world.TryGetComponent<ColliderComponent>(e, out var col) ? col.Bounds : new Rectangle(0, 0, 6, 10);
                bool dead = world.TryGetComponent<DigMinerAnimStateComponent>(e, out var anim) && anim.Input.Dead;
                if (dead) break;
                int facing = player.Facing < 0 ? -1 : 1;
                var lamp = new Vector2(pos.X + bounds.X + bounds.Width / 2f + facing * 3.5f, pos.Y + bounds.Y + 1.5f);
                float depth = MathHelper.Clamp((lamp.Y - map.SurfaceY) / 60f, 0f, 1f);
                float reach = player.LanternRadius * 1.25f;
                float angle = facing > 0 ? 0.12f : MathF.PI - 0.12f;
                _batch.Draw(_cone, lamp, null, new Color(255, 214, 150) * (0.22f * depth), angle, new Vector2(0f, _cone.Height / 2f), new Vector2(reach / _cone.Width, reach * 0.62f / _cone.Height), SpriteEffects.None, 0f);
                Glow(lamp, 7f, new Color(255, 230, 160) * (0.55f * depth + 0.15f));
                Glow(lamp, player.LanternRadius * 0.9f, new Color(255, 190, 120) * (0.06f * depth));
                break;
            }

            foreach (var e in world.Query<DigDepositPointComponent, PositionComponent>())
            {
                var deposit = world.GetComponent<DigDepositPointComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                float flicker = 0.85f + 0.15f * MathF.Sin(time * 9f + pos.X);
                if (deposit.IsSurface)
                {
                    bool blink = ((int)(time * 2.5f) & 1) == 0;
                    Glow(pos + new Vector2(5f, -2f), blink ? 14f : 10f, style.Actors.DepositGlow * 0.5f);
                }
                else
                {
                    Glow(pos + new Vector2(3f, 4f), 16f, style.Actors.DepositGlow * 0.32f);
                    Glow(pos + new Vector2(13f, -1f), 20f * flicker, new Color(255, 190, 100) * 0.42f); // lantern on the support beam
                }
            }

            foreach (var e in world.Query<DigRelicComponent, PositionComponent>())
                Glow(world.GetComponent<PositionComponent>(e).Value + new Vector2(2.5f, 3f), 18f + 3f * MathF.Sin(time * 3f), new Color(120, 255, 220) * 0.45f);

            foreach (var e in world.Query<DigNestHeartComponent, PositionComponent>())
                Glow(world.GetComponent<PositionComponent>(e).Value + new Vector2(5f, 5f), 22f + 5f * MathF.Sin(time * 6f), new Color(255, 60, 120) * 0.45f);

            foreach (var e in world.Query<DigShopCounterComponent, PositionComponent, ColliderComponent>())
                Glow(world.GetComponent<PositionComponent>(e).Value + new Vector2(world.GetComponent<ColliderComponent>(e).Bounds.Width / 2f, -8f), 34f, new Color(255, 200, 130) * 0.22f);

            foreach (var e in world.Query<DigOutpostComponent, PositionComponent>())
            {
                var pos = world.GetComponent<PositionComponent>(e).Value;
                Glow(pos + new Vector2(57f, -21f), 10f, new Color(255, 244, 200) * 0.6f);
                _batch.Draw(_cone, pos + new Vector2(57f, -21f), null, new Color(255, 240, 200) * 0.12f, MathF.PI * 0.62f, new Vector2(0f, _cone.Height / 2f), new Vector2(40f / _cone.Width, 24f / _cone.Height), SpriteEffects.None, 0f);
                Glow(pos + new Vector2(0f, -10f), 10f, new Color(255, 140, 70) * (((int)(time * 9f) & 1) == 0 ? 0.5f : 0.35f)); // engine
            }

            DrawReasonsGlow(world, time);
            DrawMagmaGlow(map, view, time);
            DrawOreGlimmer(map, view, time);
            _batch.End();
        }

        /// <summary>
        /// Ore pockets glint through the dark until mined out (a slow pulse plus a few star twinkles on the rim, so a
        /// pocket reads from across the room; faint, never hiding terrain), dormant mimics twinkle like ore (the lure),
        /// fire bats, slugs, slime and globs glow.
        /// </summary>
        private void DrawReasonsGlow(World world, float time)
        {
            foreach (var e in world.Query<DigOrePocketComponent>())
            {
                var p = world.GetComponent<DigOrePocketComponent>(e);
                if (p.MinedOut) continue;
                var color = p.Gem ? new Color(255, 110, 190) : new Color(255, 210, 90);
                float pulse = 0.6f + 0.4f * MathF.Sin(time * 2.1f + p.Center.X * 0.05f);
                Glow(p.Center, Data.DigReasonsRules.GlintRadius * (0.9f + 0.2f * pulse), color * (Data.DigReasonsRules.GlintAlpha * pulse));
                for (int k = 0; k < 3; k++)
                {
                    float phase = (time * 0.9f + k * 0.37f + e.Id * 0.13f) % 1.4f;
                    if (phase > 0.35f) continue;
                    float a = k * 2.1f + MathF.Floor((time * 0.9f + k * 0.37f + e.Id * 0.13f) / 1.4f) * 1.7f;
                    var at = p.Center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * p.Radius * 0.5f;
                    float s = MathF.Sin(phase / 0.35f * MathF.PI);
                    Glow(at, 3.5f * s + 0.5f, Color.White * (0.7f * s));
                    Glow(at, 7f * s, color * (0.35f * s));
                }
            }
            foreach (var e in world.Query<DigMimicComponent, PositionComponent>())
            {
                var m = world.GetComponent<DigMimicComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value;
                if (m.Awake) continue;
                float phase = (time * 1.1f + e.Id * 0.31f) % 1.8f;
                if (phase < 0.3f) Glow(pos + new Vector2(3f, 1f), 3f, new Color(255, 240, 170) * (0.8f * MathF.Sin(phase / 0.3f * MathF.PI)));
            }
            foreach (var e in world.Query<DigFireBatComponent, PositionComponent>())
            {
                var bat = world.GetComponent<DigFireBatComponent>(e);
                var pos = world.GetComponent<PositionComponent>(e).Value + new Vector2(3f, 2f);
                bool windup = bat.State == DigFireBatState.Windup;
                Glow(pos, windup ? 16f + 4f * MathF.Sin(time * 30f) : 9f, new Color(255, 130, 40) * (windup ? 0.6f : 0.3f));
            }
            foreach (var e in world.Query<DigSlugComponent, PositionComponent>())
                Glow(world.GetComponent<PositionComponent>(e).Value + new Vector2(4f, 3f), 8f, new Color(255, 120, 40) * 0.3f);
            foreach (var e in world.Query<DigHazardSpotComponent, PositionComponent>())
            {
                var spot = world.GetComponent<DigHazardSpotComponent>(e);
                float life = 1f - spot.Age / System.Math.Max(0.01f, spot.Lifetime);
                Glow(world.GetComponent<PositionComponent>(e).Value + new Vector2(3f, 1f), 5f, new Color(255, 110, 30) * (0.3f * life));
            }
            foreach (var e in world.Query<ECS_Base.Mechanics.PixelTerrain.Components.PixelProjectileComponent, DigGlobComponent>())
                Glow(world.GetComponent<ECS_Base.Mechanics.PixelTerrain.Components.PixelProjectileComponent>(e).Position, 5f, new Color(150, 255, 90) * 0.4f);
        }

        /// <summary>Exposed magma on screen breathes a hot glow (sampled on a coarse grid, capped; magma buried in rock,
        /// e.g. an off-route MAGMA DEEP pocket nobody has dug to, does not glow through it).</summary>
        private void DrawMagmaGlow(in DigWorldComponent map, Matrix view, float time)
        {
            var viewport = _batch.GraphicsDevice.Viewport;
            var inverse = Matrix.Invert(view);
            var a = Vector2.Transform(Vector2.Zero, inverse);
            var b = Vector2.Transform(new Vector2(viewport.Width, viewport.Height), inverse);
            int x0 = Math.Max(0, (int)MathF.Min(a.X, b.X) - 8), x1 = Math.Min(map.Width, (int)MathF.Max(a.X, b.X) + 8);
            int y0 = Math.Max(0, (int)MathF.Min(a.Y, b.Y) - 8), y1 = Math.Min(map.Height, (int)MathF.Max(a.Y, b.Y) + 8);
            int drawn = 0;
            for (int y = y0 - (y0 % 6); y < y1 && drawn < 90; y += 6)
                for (int x = x0 - (x0 % 6); x < x1 && drawn < 90; x += 6)
                {
                    if (x < 0 || y < 0 || map.Cells[y * map.Width + x] != (byte)DigCellType.Magma) continue;
                    if (!Systems.DigMagmaLights.NearAir(map, x, y, 6)) continue; // buried magma does not glow through the rock
                    float breathe = 0.75f + 0.25f * MathF.Sin(time * 1.7f + x * 0.21f + y * 0.13f);
                    Glow(new Vector2(x, y), 13f * breathe, new Color(255, 96, 32) * 0.16f);
                    drawn++;
                }
        }

        /// <summary>
        /// Exposed ore (DigOres table) glimmers through the dark: the hand-drawn nuggets/veins (ores.png) of ore within
        /// a few cells of a tunnel are added again on top of the darkness in their own colour (self-lit, breathing
        /// slowly), and now and then a brief white twinkle. Additive and pixel-exact, so it never hides terrain.
        /// </summary>
        private void DrawOreGlimmer(in DigWorldComponent map, Matrix view, float time)
        {
            var viewport = _batch.GraphicsDevice.Viewport;
            var inverse = Matrix.Invert(view);
            var a = Vector2.Transform(Vector2.Zero, inverse);
            var b = Vector2.Transform(new Vector2(viewport.Width, viewport.Height), inverse);
            int x0 = Math.Max(1, (int)MathF.Min(a.X, b.X) - 4), x1 = Math.Min(map.Width - 1, (int)MathF.Max(a.X, b.X) + 4);
            int y0 = Math.Max(1, (int)MathF.Min(a.Y, b.Y) - 4), y1 = Math.Min(map.Height - 1, (int)MathF.Max(a.Y, b.Y) + 4);
            const int Step = 3, Reach = 6;
            bool tiles = DigArtAssets.Ores != null;
            for (int by = y0 - (y0 % Step); by < y1; by += Step)
                for (int bx = x0 - (x0 % Step); bx < x1; bx += Step)
                {
                    if (bx < 1 || by < 1) continue;
                    var ore = Data.DigOres.Of((DigCellType)map.Cells[by * map.Width + bx]);
                    if (ore == null || !NearAir(map, bx, by, Reach)) continue;
                    int h = DigArtMath.Hash(bx, by, map.Seed + 911);
                    float breathe = 0.75f + 0.25f * MathF.Sin(time * 1.6f + (h % 628) * 0.01f);
                    for (int y = by; y < by + Step && y < map.Height; y++)
                        for (int x = bx; x < bx + Step && x < map.Width; x++)
                        {
                            var cellOre = Data.DigOres.Of((DigCellType)map.Cells[y * map.Width + x]);
                            if (cellOre == null) continue;
                            Color px = cellOre.Light;
                            if (tiles)
                            {
                                px = DigArtAssets.OreAt(cellOre.Atlas, x, y, DigArtMath.Hash(x >> 4, y >> 4, map.Seed + 313) & 3);
                                if (px.A == 0) continue;
                            }
                            else if (((x + y) & 3) != 0) continue;
                            // Additive blending here multiplies by alpha: keep alpha opaque and scale the colour.
                            float k = 0.45f * breathe;
                            // Iron on DEEP's red basalt: rust vanishes in the red, so it glimmers steel-white and brighter.
                            if (cellOre.PaysIron && Data.DigBiomes.At(map, y) == Data.DigBiomes.Deep)
                            {
                                px = DigArtMath.Mix(px, DeepIronGlimmer, 0.6f);
                                k = 0.7f * breathe;
                            }
                            _batch.Draw(_pixel, new Rectangle(x, y, 1, 1), new Color((byte)(px.R * k), (byte)(px.G * k), (byte)(px.B * k), (byte)255));
                        }
                    float phase = (time + (h % 997) * 0.011f) % (2.4f + (h % 7) * 0.3f);
                    if ((h % 4) == 0 && phase < 0.3f)
                    {
                        float s = MathF.Sin(phase / 0.3f * MathF.PI);
                        Glow(new Vector2(bx + 1.5f, by + 1.5f), 2.5f * s + 0.5f, Color.White * (0.8f * s));
                        Glow(new Vector2(bx + 1.5f, by + 1.5f), 6f * s, ore.Light * (0.35f * s));
                    }
                }
        }

        private static readonly Color DeepIronGlimmer = new Color(200, 210, 236);

        private static bool NearAir(in DigWorldComponent map, int x, int y, int reach)
        {
            for (int dy = -reach; dy <= reach; dy += 2)
                for (int dx = -reach; dx <= reach; dx += 2)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < map.Width && ny < map.Height && map.Cells[ny * map.Width + nx] == 0) return true;
                }
            return false;
        }

        private void Glow(Vector2 center, float radius, Color color)
        {
            if (radius <= 0f || color.A == 0) return;
            float scale = radius * 2f / _radial.Width;
            _batch.Draw(_radial, center, null, color, 0f, new Vector2(_radial.Width / 2f, _radial.Height / 2f), scale, SpriteEffects.None, 0f);
        }

        private static Texture2D MakeRadial(GraphicsDevice device, int size)
        {
            var data = new Color[size * size];
            float r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                    float v = MathHelper.Clamp(1f - d, 0f, 1f);
                    v *= v;
                    data[y * size + x] = new Color(v, v, v, v);
                }
            var texture = new Texture2D(device, size, size);
            texture.SetData(data);
            return texture;
        }

        /// <summary>A soft wedge pointing +X from its left-centre (the lamp beam).</summary>
        private static Texture2D MakeCone(GraphicsDevice device, int width, int height)
        {
            var data = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)(width - 1);
                    float half = 0.12f + 0.88f * u; // widening beam
                    float v = MathF.Abs((y + 0.5f) / height - 0.5f) * 2f;
                    float edge = MathHelper.Clamp(1f - v / Math.Max(0.01f, half), 0f, 1f);
                    float fall = MathHelper.Clamp(1f - u, 0f, 1f);
                    float value = edge * edge * fall * MathF.Sqrt(fall);
                    data[y * width + x] = new Color(value, value, value, value);
                }
            var texture = new Texture2D(device, width, height);
            texture.SetData(data);
            return texture;
        }
    }
}
