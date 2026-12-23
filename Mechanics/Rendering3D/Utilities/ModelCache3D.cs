using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using ECS_Base.Mechanics.Rendering3D.Data;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering3D.Utilities
{
    /// <summary>A model part on the GPU (one vertex buffer, triangle list).</summary>
    public sealed class GpuModelPart
    {
        public ObjModelPart Source;
        public VertexBuffer Buffer;
        public int Triangles;
        public bool Glow;
    }

    /// <summary>A loaded model: its parsed data, one GPU part per OBJ object, and its texture atlas (mipmapped).</summary>
    public sealed class GpuModel : IDisposable
    {
        public ObjModelData Data;
        public Texture2D Atlas;
        public readonly Dictionary<ObjModelPart, GpuModelPart> Parts = new Dictionary<ObjModelPart, GpuModelPart>();

        public GpuModelPart Part(ObjModelPart part) => part != null && Parts.TryGetValue(part, out var g) ? g : null;

        public void Dispose()
        {
            foreach (var p in Parts.Values) p.Buffer?.Dispose();
            Parts.Clear();
            Atlas?.Dispose();
            Atlas = null;
        }
    }

    /// <summary>
    /// Session-lifetime cache of models loaded from disk, one per (device, path), like <c>Rendering/DeviceTextureCache</c>.
    /// A missing or broken file yields null (callers fall back to primitives); it is not retried every frame.
    /// </summary>
    public static class ModelCache3D
    {
        private static readonly ConditionalWeakTable<GraphicsDevice, Dictionary<string, GpuModel>> Caches = new ConditionalWeakTable<GraphicsDevice, Dictionary<string, GpuModel>>();
        private static readonly ConditionalWeakTable<GraphicsDevice, Dictionary<string, Texture2D>> Textures = new ConditionalWeakTable<GraphicsDevice, Dictionary<string, Texture2D>>();

        /// <summary>The model at <paramref name="objPath"/> (OBJ + MTL + atlas next to it), or null when it can't be read.</summary>
        public static GpuModel Get(GraphicsDevice device, string objPath)
        {
            if (device == null) return null;
            var cache = Caches.GetOrCreateValue(device);
            if (cache.TryGetValue(objPath, out var cached)) return cached;
            GpuModel model = null;
            try
            {
                if (File.Exists(objPath))
                {
                    var data = ObjModelData.Load(objPath);
                    model = new GpuModel { Data = data };
                    if (data.AtlasFile.Length > 0)
                        model.Atlas = LoadMipmapped(device, Path.Combine(Path.GetDirectoryName(objPath) ?? string.Empty, data.AtlasFile));
                    UploadParts(device, model, part => data.Materials.TryGetValue(part.Material, out var mat) && mat.Glow);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[model] could not load {objPath}: {ex.Message}");
                model?.Dispose();
                model = null;
            }
            cache[objPath] = model;
            return model;
        }

        /// <summary>
        /// Puts a model made in code on the GPU (not cached: the caller owns and disposes it). <paramref name="atlas"/> is
        /// kept as the model's atlas only when given (a shared atlas should be drawn explicitly instead, so Dispose leaves it).
        /// </summary>
        public static GpuModel Upload(GraphicsDevice device, ObjModelData data, Func<ObjModelPart, bool> glow = null, Texture2D atlas = null)
        {
            if (device == null || data == null) return null;
            var model = new GpuModel { Data = data, Atlas = atlas };
            UploadParts(device, model, glow);
            return model;
        }

        private static void UploadParts(GraphicsDevice device, GpuModel model, Func<ObjModelPart, bool> glow)
        {
            foreach (var g in model.Data.Groups)
                foreach (var p in g.Parts)
                {
                    if (p.Vertices.Length == 0) continue;
                    var vb = new VertexBuffer(device, VertexPositionNormalColorTexture.Declaration, p.Vertices.Length, BufferUsage.WriteOnly);
                    vb.SetData(p.Vertices);
                    model.Parts[p] = new GpuModelPart { Source = p, Buffer = vb, Triangles = p.Vertices.Length / 3, Glow = glow?.Invoke(p) ?? false };
                }
        }

        /// <summary>A texture from a PNG with a full box-filtered mip chain (shared per device and path), or null.</summary>
        public static Texture2D Texture(GraphicsDevice device, string path)
        {
            if (device == null) return null;
            var cache = Textures.GetOrCreateValue(device);
            if (cache.TryGetValue(path, out var t)) return t;
            Texture2D tex = null;
            try { if (File.Exists(path)) tex = LoadMipmapped(device, path); }
            catch (Exception ex) { Console.WriteLine($"[model] could not load {path}: {ex.Message}"); }
            cache[path] = tex;
            return tex;
        }

        /// <param name="grade">Optional color change applied to every pixel before the mips are built (palette grading).</param>
        public static Texture2D LoadMipmapped(GraphicsDevice device, string path, Func<Color, Color> grade = null)
        {
            Color[] data;
            int w, h;
            using (var stream = File.OpenRead(path))
            using (var flat = Texture2D.FromStream(device, stream))
            {
                w = flat.Width;
                h = flat.Height;
                data = new Color[w * h];
                flat.GetData(data);
            }
            if (grade != null)
                for (int i = 0; i < data.Length; i++) data[i] = grade(data[i]);
            var tex = new Texture2D(device, w, h, true, SurfaceFormat.Color);
            int level = 0;
            while (true)
            {
                tex.SetData(level, null, data, 0, data.Length);
                if (w == 1 && h == 1) break;
                int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
                var next = new Color[nw * nh];
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                    {
                        int r = 0, g = 0, b = 0, a = 0;
                        for (int dy = 0; dy < 2; dy++)
                            for (int dx = 0; dx < 2; dx++)
                            {
                                var c = data[Math.Min(h - 1, y * 2 + dy) * w + Math.Min(w - 1, x * 2 + dx)];
                                r += c.R; g += c.G; b += c.B; a += c.A;
                            }
                        next[y * nw + x] = new Color(r / 4, g / 4, b / 4, a / 4);
                    }
                data = next;
                w = nw;
                h = nh;
                level++;
                if (level >= tex.LevelCount) break;
            }
            return tex;
        }
    }
}
