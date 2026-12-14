using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// Background treatments behind the tunnels (2026-12-14 prototype; scenario bg:off|A|B|C, dev F12). The back wall
    /// of CARVED air cells goes through <see cref="Wall"/>: A darkens it toward the middle of a cave and lays broad
    /// strata over it (no parallax); B and C turn it see-through (fading in from the tunnel edge) so the far layers of
    /// <see cref="DigBackdropRenderSystem"/> show behind: B rock strata and boulders, C cave silhouettes in biome fog.
    /// Stone-brick walls (the cavern slate blocks, shop planks) are never passed in: they stay exactly as they are.
    /// </summary>
    public static class DigBackdrops
    {
        public sealed class Palette
        {
            public Color Deep, Mid, Light, Fog, FogLow;
        }

        public static readonly Palette Topsoil = new Palette { Deep = new Color(22, 13, 15), Mid = new Color(44, 27, 28), Light = new Color(68, 43, 40), Fog = new Color(72, 42, 54), FogLow = new Color(26, 14, 18) };
        public static readonly Palette Caverns = new Palette { Deep = new Color(12, 15, 24), Mid = new Color(26, 32, 48), Light = new Color(42, 52, 74), Fog = new Color(40, 58, 86), FogLow = new Color(12, 16, 26) };
        public static readonly Palette Deep = new Palette { Deep = new Color(18, 7, 9), Mid = new Color(40, 16, 18), Light = new Color(68, 27, 24), Fog = new Color(96, 34, 22), FogLow = new Color(22, 8, 9) };

        public static Palette For(DigBiome biome) => biome == DigBiomes.Deep ? Deep : biome == DigBiomes.Caverns ? Caverns : Topsoil;

        /// <summary>True for the variants whose back wall is see-through (the far layers draw behind the terrain).</summary>
        public static bool HasFarLayers(DigBackdropVariant variant) => variant == DigBackdropVariant.B || variant == DigBackdropVariant.C;

        /// <summary>The back wall colour at air cell (x, y), <paramref name="d"/> = its distance field value,
        /// <paramref name="body"/> = the style's own back wall there.</summary>
        public static Color Wall(in DigShadeContext c, int x, int y, int d, Color body)
        {
            var biome = c.BiomeAt(y);
            var pal = For(biome);
            switch (c.Backdrop)
            {
                case DigBackdropVariant.A:
                {
                    // Recedes toward the middle of a cave, broad soft strata (no fine lines), a few deep cracks.
                    float far = MathHelper.Clamp((d - 6) / 34f, 0f, 1f);
                    float wave = DigArtMath.Noise1(x * 0.035f, c.Seed + 61) * 7f + DigArtMath.Noise1(x * 0.11f, c.Seed + 62) * 2f;
                    int band = (int)MathF.Floor((y + wave) / 13f);
                    int tone = DigArtMath.Hash(band, 0, c.Seed + 63) % 3;
                    Color strata = tone == 0 ? pal.Light : tone == 1 ? pal.Mid : DigArtMath.Mix(pal.Mid, pal.Deep, 0.5f);
                    Color baseColor = DigArtMath.Mix(body, strata, 0.7f);
                    int h = c.Hash(x, y, 64);
                    if ((h % 61) == 0) baseColor = DigArtMath.Shift(baseColor, 6);
                    return DigArtMath.Mix(baseColor, pal.Deep, 0.1f + 0.45f * far);
                }
                case DigBackdropVariant.B:
                case DigBackdropVariant.C:
                {
                    // See-through, with a dark fade off the tunnel edge so the hole still reads as a hole.
                    float t = MathHelper.Clamp((d - 4) / 9f, 0f, 1f);
                    Color edge = DigArtMath.Mix(body, pal.Deep, 0.35f);
                    return DigArtMath.Mix(edge, Color.Transparent, t * t * (3f - 2f * t));
                }
                default:
                    return body;
            }
        }

        // ---------------- far layer textures (tileable, generated once) ----------------

        public const int Tile = 192;

        /// <summary>Periodic value noise in [0, 1] (period <paramref name="period"/> lattice cells, wraps on the tile).</summary>
        public static float PNoise(float x, float y, int period, int seed)
        {
            int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
            float fx = x - ix, fy = y - iy;
            float V(int a, int b) => (DigArtMath.Hash(((a % period) + period) % period, ((b % period) + period) % period, seed) & 1023) / 1023f;
            float sx = fx * fx * (3f - 2f * fx), sy = fy * fy * (3f - 2f * fy);
            float top = MathHelper.Lerp(V(ix, iy), V(ix + 1, iy), sx);
            float bottom = MathHelper.Lerp(V(ix, iy + 1), V(ix + 1, iy + 1), sx);
            return MathHelper.Lerp(top, bottom, sy);
        }

        /// <summary>Layer pixels: B0 far strata (opaque), B1 boulders (cut-out), C0 far silhouettes, C1 near
        /// silhouettes (cut-out; C's fog is a gradient drawn under them).</summary>
        public static Color[] LayerPixels(DigBackdropVariant variant, int layer, Palette pal, int seed)
        {
            var data = new Color[Tile * Tile];
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                    data[y * Tile + x] = LayerPixel(variant, layer, pal, seed, x, y);
            return data;
        }

        private static Color LayerPixel(DigBackdropVariant variant, int layer, Palette pal, int seed, int x, int y)
        {
            if (variant == DigBackdropVariant.B && layer == 0)
            {
                // Far strata: wavy horizontal layers in three tones, cracks that break off, sparse grit.
                float wave = PNoise(x / 24f, 0.5f, Tile / 24, seed + 1) * 8f;
                float yy = y + wave;
                int band = (int)MathF.Floor(yy / 16f);
                int bandWrap = ((band % (Tile / 16)) + Tile / 16) % (Tile / 16);
                int tone = DigArtMath.Hash(bandWrap, 0, seed + 2) % 3;
                Color c = tone == 0 ? pal.Light : tone == 1 ? pal.Mid : DigArtMath.Mix(pal.Mid, pal.Deep, 0.5f);
                float inBand = yy - band * 16f;
                if (inBand < 1f && PNoise(x / 6f, bandWrap, Tile / 6, seed + 3) > 0.62f) return DigArtMath.Mix(pal.Deep, c, 0.3f);
                if (inBand < 3f) c = DigArtMath.Mix(c, pal.Light, 0.2f);
                float grain = PNoise(x / 6f, y / 6f, Tile / 6, seed + 4);
                return DigArtMath.Shift(c, (int)((grain - 0.5f) * 6f));
            }
            if (variant == DigBackdropVariant.B)
            {
                // Boulders / rock masses: fbm threshold, lit top rim.
                float Mass(int px, int py) => PNoise(px / 32f, py / 32f, Tile / 32, seed + 5) * 0.65f + PNoise(px / 12f, py / 12f, Tile / 12, seed + 6) * 0.35f;
                float m = Mass(x, y);
                if (m < 0.6f) return Color.Transparent;
                bool rim = Mass(x, (y - 2 + Tile) % Tile) < 0.6f;
                bool shadow = Mass(x, (y + 3) % Tile) < 0.6f;
                Color c = DigArtMath.Mix(pal.Light, pal.Mid, 0.2f);
                if (rim) c = DigArtMath.Mix(pal.Light, Color.White, 0.16f);
                else if (shadow) c = pal.Deep;
                else if (m > 0.72f) c = DigArtMath.Mix(c, pal.Deep, 0.25f);
                return c;
            }
            // C: silhouettes of stalactites from above and stalagmites from below each tile row.
            int period = layer == 0 ? 16 : 24;
            float scale = layer == 0 ? 0.42f : 0.5f;
            float hang = PNoise(x / (float)(Tile / period), 0.2f, period, seed + 7 + layer * 10);
            float hangFine = PNoise(x / 4f, 0.7f, Tile / 4, seed + 8 + layer * 10);
            float stand = PNoise(x / (float)(Tile / period), 3.4f, period, seed + 9 + layer * 10);
            float standFine = PNoise(x / 4f, 2.1f, Tile / 4, seed + 11 + layer * 10);
            float top = Tile * scale * MathF.Pow(hang, 2.2f) + hangFine * 5f;
            float bottom = Tile * scale * MathF.Pow(stand, 2.4f) + standFine * 4f + 6f;
            bool solid = y < top || y > Tile - bottom;
            if (!solid) return Color.Transparent;
            Color body = layer == 0 ? DigArtMath.Mix(pal.Fog, pal.Deep, 0.45f) : DigArtMath.Mix(pal.Mid, pal.Deep, 0.55f);
            // A faint fog-lit edge on the near layer.
            if (layer == 1 && (y >= top - 1 && y < top || y <= Tile - bottom + 1 && y > Tile - bottom)) body = DigArtMath.Mix(body, pal.Fog, 0.5f);
            return body;
        }

        /// <summary>Parallax speed of each far layer (1 = moves with the terrain).</summary>
        public static float Speed(DigBackdropVariant variant, int layer) => variant == DigBackdropVariant.C ? (layer == 0 ? 0.25f : 0.5f) : (layer == 0 ? 0.3f : 0.6f);

        /// <summary>Source rectangle for drawing a tiled layer over world rectangle <paramref name="dest"/> with the
        /// camera's top-left at <paramref name="camera"/>: the pattern scrolls at <paramref name="speed"/> of the world.</summary>
        public static Rectangle Source(Rectangle dest, Vector2 camera, float speed, int offset) =>
            new Rectangle(dest.X - (int)MathF.Floor(camera.X * (1f - speed)) + offset, dest.Y - (int)MathF.Floor(camera.Y * (1f - speed)) + offset / 2, dest.Width, dest.Height);
    }

    /// <summary>
    /// Draws the far layers of background variants B and C behind the terrain (pipeline: right before
    /// DigTerrainRenderSystem). World space through the camera view (RenderResolution included), point-sampled and
    /// tiled with wrap addressing; one band per biome on depth-band maps, one for a shift level's fixed biome.
    /// </summary>
    public sealed class DigBackdropRenderSystem
    {
        private readonly SpriteBatch _batch;
        private readonly CameraSystem _camera;
        private readonly Texture2D _pixel;
        private readonly Dictionary<(DigBackdropVariant, int, DigBiome), Texture2D> _layers = new Dictionary<(DigBackdropVariant, int, DigBiome), Texture2D>();

        public DigBackdropRenderSystem(GraphicsDevice device, CameraSystem camera)
        {
            _batch = new SpriteBatch(device);
            _camera = camera;
            _pixel = new Texture2D(device, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Draw(World world)
        {
            var variant = DigPresentation.Get(world).Backdrop;
            if (!DigBackdrops.HasFarLayers(variant) || !DigArtStyles.GetActive(world).UsesStyledRenderer) return;
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map)) return;
            var view = DigAmbientSystem.ViewRect(world);
            view.Inflate(2, 2);
            var camera = new Vector2(view.X, view.Y);
            int under = Math.Max(view.Y, map.SurfaceY);
            if (view.Bottom <= under) return;

            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointWrap, transformMatrix: _camera.GetViewMatrix(world));
            foreach (var (biome, top, bottom) in Bands(map))
            {
                var dest = Rectangle.Intersect(view, new Rectangle(view.X, Math.Max(top, under), view.Width, bottom - Math.Max(top, under)));
                if (dest.Width <= 0 || dest.Height <= 0) continue;
                var pal = DigBackdrops.For(biome);
                if (variant == DigBackdropVariant.C)
                {
                    // Fog: brighter in the middle of the view, dark at its top and bottom edges.
                    int steps = 12;
                    for (int i = 0; i < steps; i++)
                    {
                        int y0 = view.Y + view.Height * i / steps, y1 = view.Y + view.Height * (i + 1) / steps;
                        var strip = Rectangle.Intersect(dest, new Rectangle(dest.X, y0, dest.Width, y1 - y0));
                        if (strip.Height <= 0) continue;
                        float t = 1f - Math.Abs((i + 0.5f) / steps - 0.5f) * 2f;
                        _batch.Draw(_pixel, strip, DigArtMath.Mix(pal.FogLow, pal.Fog, t * 0.85f));
                    }
                }
                else _batch.Draw(_pixel, dest, pal.Deep);
                for (int layer = 0; layer < 2; layer++)
                {
                    var texture = Layer(variant, layer, biome);
                    var source = DigBackdrops.Source(dest, camera, DigBackdrops.Speed(variant, layer), layer * 61);
                    _batch.Draw(texture, dest, source, Color.White);
                }
            }
            _batch.End();
        }

        private static IEnumerable<(DigBiome Biome, int Top, int Bottom)> Bands(DigWorldComponent map)
        {
            if (map.FixedBiome != null) { yield return (map.FixedBiome, 0, map.Height); yield break; }
            int caverns = DigBiomes.BandStartY(DigBiomes.CavernsStart, map.SurfaceY, map.Height);
            int deep = DigBiomes.BandStartY(DigBiomes.DeepStart, map.SurfaceY, map.Height);
            yield return (DigBiomes.Topsoil, 0, caverns);
            yield return (DigBiomes.Caverns, caverns, deep);
            yield return (DigBiomes.Deep, deep, map.Height);
        }

        private Texture2D Layer(DigBackdropVariant variant, int layer, DigBiome biome)
        {
            if (_layers.TryGetValue((variant, layer, biome), out var texture)) return texture;
            texture = new Texture2D(_batch.GraphicsDevice, DigBackdrops.Tile, DigBackdrops.Tile);
            texture.SetData(DigBackdrops.LayerPixels(variant, layer, DigBackdrops.For(biome), 4471 + layer * 13 + (int)variant * 7));
            _layers[(variant, layer, biome)] = texture;
            return texture;
        }
    }
}
