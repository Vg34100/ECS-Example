using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ECS_Base.Mechanics.Rendering3D.Utilities;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering3D.Data
{
    /// <summary>A material from an MTL file (diffuse color, texture file name; Ka 1 1 1 marks an unlit "glow" material).</summary>
    public sealed class ObjMaterial
    {
        public string Name = string.Empty;
        public Color Diffuse = Color.White;
        public string TextureFile = string.Empty;
        public bool Glow;
    }

    /// <summary>One object (<c>o</c>) of a model: a triangle list with its own bounds (rotation pivots for animation).</summary>
    public sealed class ObjModelPart
    {
        public string Name = string.Empty;
        public string Material = string.Empty;
        public VertexPositionNormalColorTexture[] Vertices = Array.Empty<VertexPositionNormalColorTexture>();
        public BoundingBox Bounds;
        public Vector3 Center => (Bounds.Min + Bounds.Max) * .5f;
        /// <summary>Center of the top face of the bounds (hips, shoulders: where a limb hangs from).</summary>
        public Vector3 TopCenter => new Vector3((Bounds.Min.X + Bounds.Max.X) * .5f, Bounds.Max.Y, (Bounds.Min.Z + Bounds.Max.Z) * .5f);
    }

    /// <summary>A group (<c>g</c>) of parts: one character / prop. Positions are relative to <see cref="Pivot"/>.</summary>
    public sealed class ObjModelGroup
    {
        public string Name = string.Empty;
        public readonly List<ObjModelPart> Parts = new List<ObjModelPart>();
        public BoundingBox Bounds;
        /// <summary>Where the group stood in the file (bounds center in X/Z, 0 in Y); subtracted from every vertex.</summary>
        public Vector3 Pivot;

        public ObjModelPart Part(string name)
        {
            foreach (var p in Parts) if (p.Name == name) return p;
            return null;
        }
    }

    /// <summary>
    /// A parsed Wavefront OBJ (+ MTL): groups of parts, ready to upload. Parsing is CPU-only (tests can read models
    /// without a GPU). Faces are fanned into triangles; missing normals are computed per face.
    /// </summary>
    public sealed class ObjModelData
    {
        public readonly List<ObjModelGroup> Groups = new List<ObjModelGroup>();
        public readonly Dictionary<string, ObjMaterial> Materials = new Dictionary<string, ObjMaterial>();
        /// <summary>Texture file of the first textured material (one atlas per model is the common case).</summary>
        public string AtlasFile = string.Empty;

        public ObjModelGroup Group(string name)
        {
            foreach (var g in Groups) if (g.Name == name) return g;
            return null;
        }

        /// <summary>
        /// A group made in code (no file): named parts from triangle lists, positions used as given (no recentering).
        /// Lets code-built models use the same GPU upload, rigs and drawing as loaded ones.
        /// </summary>
        public static ObjModelGroup GroupFromParts(string name, IEnumerable<(string Part, VertexPositionNormalColorTexture[] Vertices)> parts)
        {
            var group = new ObjModelGroup { Name = name ?? string.Empty };
            var all = new List<Vector3>();
            foreach (var (partName, vertices) in parts)
            {
                if (vertices == null || vertices.Length == 0) continue;
                var pts = new Vector3[vertices.Length];
                for (int k = 0; k < pts.Length; k++) pts[k] = vertices[k].Position;
                all.AddRange(pts);
                group.Parts.Add(new ObjModelPart { Name = partName ?? string.Empty, Vertices = vertices, Bounds = BoundingBox.CreateFromPoints(pts) });
            }
            group.Bounds = all.Count > 0 ? BoundingBox.CreateFromPoints(all) : new BoundingBox();
            return group;
        }

        /// <summary>
        /// A copy with new vertex colors (baked shading); names, materials, bounds and pivots are kept, so rigs built for
        /// this model work on the copy.
        /// </summary>
        public ObjModelData Recolored(Func<ObjModelGroup, ObjModelPart, VertexPositionNormalColorTexture, Color> color)
        {
            var copy = new ObjModelData { AtlasFile = AtlasFile };
            foreach (var kv in Materials) copy.Materials[kv.Key] = kv.Value;
            foreach (var g in Groups)
            {
                var ng = new ObjModelGroup { Name = g.Name, Bounds = g.Bounds, Pivot = g.Pivot };
                foreach (var p in g.Parts)
                {
                    var verts = (VertexPositionNormalColorTexture[])p.Vertices.Clone();
                    if (color != null) for (int k = 0; k < verts.Length; k++) verts[k].Color = color(g, p, verts[k]);
                    ng.Parts.Add(new ObjModelPart { Name = p.Name, Material = p.Material, Vertices = verts, Bounds = p.Bounds });
                }
                copy.Groups.Add(ng);
            }
            return copy;
        }

        /// <summary>Reads an OBJ file and its MTL library (same folder).</summary>
        public static ObjModelData Load(string objPath)
        {
            string dir = Path.GetDirectoryName(objPath) ?? string.Empty;
            return Parse(File.ReadAllText(objPath), lib => File.Exists(Path.Combine(dir, lib)) ? File.ReadAllText(Path.Combine(dir, lib)) : null);
        }

        /// <param name="readMtl">Returns the text of an MTL library by its name (null if missing).</param>
        /// <param name="centerGroups">Move each group so its bounds center (X/Z) sits at the origin, feet at Y = 0 kept as authored.</param>
        public static ObjModelData Parse(string objText, Func<string, string> readMtl = null, bool centerGroups = true)
        {
            var model = new ObjModelData();
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            ObjModelGroup group = null;
            ObjModelPart part = null;
            List<VertexPositionNormalColorTexture> verts = null;
            string material = string.Empty;
            var partVerts = new Dictionary<ObjModelPart, List<VertexPositionNormalColorTexture>>();

            void NewGroup(string name)
            {
                group = new ObjModelGroup { Name = name };
                model.Groups.Add(group);
                part = null;
            }
            void NewPart(string name)
            {
                if (group == null) NewGroup(string.Empty);
                part = new ObjModelPart { Name = name, Material = material };
                group.Parts.Add(part);
                verts = new List<VertexPositionNormalColorTexture>();
                partVerts[part] = verts;
            }

            using (var reader = new StringReader(objText))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    var p = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    switch (p[0])
                    {
                        case "v": positions.Add(new Vector3(F(p[1]), F(p[2]), F(p[3]))); break;
                        case "vn": normals.Add(new Vector3(F(p[1]), F(p[2]), F(p[3]))); break;
                        case "vt": uvs.Add(new Vector2(F(p[1]), 1f - F(p[2]))); break;
                        case "g": NewGroup(p.Length > 1 ? p[1] : string.Empty); break;
                        case "o": NewPart(p.Length > 1 ? p[1] : string.Empty); break;
                        case "usemtl":
                            material = p.Length > 1 ? p[1] : string.Empty;
                            if (part != null && verts.Count == 0) part.Material = material;
                            else if (part != null && part.Material != material) { NewPart(part.Name); part.Material = material; }
                            break;
                        case "mtllib":
                            if (readMtl != null && p.Length > 1) ParseMtl(model, readMtl(p[1]));
                            break;
                        case "f":
                            if (part == null) NewPart("part");
                            var corner = new VertexPositionNormalColorTexture[p.Length - 1];
                            bool hasNormal = true;
                            for (int k = 1; k < p.Length; k++)
                            {
                                var idx = p[k].Split('/');
                                var v = new VertexPositionNormalColorTexture { Color = Color.White };
                                v.Position = positions[Index(idx[0], positions.Count)];
                                if (idx.Length > 1 && idx[1].Length > 0) v.TextureCoordinate = uvs[Index(idx[1], uvs.Count)];
                                if (idx.Length > 2 && idx[2].Length > 0) v.Normal = normals[Index(idx[2], normals.Count)];
                                else hasNormal = false;
                                corner[k - 1] = v;
                            }
                            if (!hasNormal && corner.Length >= 3)
                            {
                                var n = Vector3.Cross(corner[1].Position - corner[0].Position, corner[2].Position - corner[0].Position);
                                n = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.Up;
                                for (int k = 0; k < corner.Length; k++) corner[k].Normal = n;
                            }
                            for (int k = 1; k + 1 < corner.Length; k++)
                            {
                                verts.Add(corner[0]);
                                verts.Add(corner[k]);
                                verts.Add(corner[k + 1]);
                            }
                            break;
                    }
                }
            }

            foreach (var g in model.Groups)
            {
                g.Parts.RemoveAll(x => partVerts[x].Count == 0);
                var all = new List<Vector3>();
                foreach (var pt in g.Parts) foreach (var v in partVerts[pt]) all.Add(v.Position);
                if (all.Count == 0) continue;
                var bounds = BoundingBox.CreateFromPoints(all);
                g.Pivot = centerGroups ? new Vector3((bounds.Min.X + bounds.Max.X) * .5f, 0f, (bounds.Min.Z + bounds.Max.Z) * .5f) : Vector3.Zero;
                g.Bounds = new BoundingBox(bounds.Min - g.Pivot, bounds.Max - g.Pivot);
                foreach (var pt in g.Parts)
                {
                    var list = partVerts[pt];
                    for (int k = 0; k < list.Count; k++) { var v = list[k]; v.Position -= g.Pivot; list[k] = v; }
                    pt.Vertices = list.ToArray();
                    var pts = new Vector3[pt.Vertices.Length];
                    for (int k = 0; k < pts.Length; k++) pts[k] = pt.Vertices[k].Position;
                    pt.Bounds = BoundingBox.CreateFromPoints(pts);
                }
            }
            model.Groups.RemoveAll(g => g.Parts.Count == 0);
            return model;
        }

        private static void ParseMtl(ObjModelData model, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            ObjMaterial m = null;
            using var reader = new StringReader(text);
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var p = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                switch (p[0])
                {
                    case "newmtl":
                        m = new ObjMaterial { Name = p.Length > 1 ? p[1] : string.Empty };
                        model.Materials[m.Name] = m;
                        break;
                    case "Kd" when m != null && p.Length >= 4:
                        m.Diffuse = new Color(F(p[1]), F(p[2]), F(p[3]));
                        break;
                    case "Ka" when m != null && p.Length >= 4:
                        m.Glow = F(p[1]) >= .99f && F(p[2]) >= .99f && F(p[3]) >= .99f;
                        break;
                    case "map_Kd" when m != null && p.Length > 1:
                        m.TextureFile = p[p.Length - 1];
                        if (model.AtlasFile.Length == 0) model.AtlasFile = m.TextureFile;
                        break;
                }
            }
        }

        private static int Index(string s, int count)
        {
            int i = int.Parse(s, CultureInfo.InvariantCulture);
            return i < 0 ? count + i : i - 1;
        }

        private static float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
