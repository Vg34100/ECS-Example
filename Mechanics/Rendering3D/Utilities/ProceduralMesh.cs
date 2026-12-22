using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering3D.Utilities
{
    public static class ProceduralMesh
    {
        /// <summary>
        /// Creates a clean 3D Cube primitive with 100% correct outward face normals and Counter-Clockwise winding.
        /// </summary>
        public static (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount) CreateBeveledCube(GraphicsDevice device, Vector3 size)
        {
            var vertices = new List<VertexPositionNormalTexture>();
            var indices = new List<short>();

            Vector3 h = size * 0.5f;

            // 1. FRONT (+Z)
            AddFace(vertices, indices, new Vector3(0, 0, 1),
                new Vector3(-h.X, -h.Y, h.Z), new Vector3(h.X, -h.Y, h.Z),
                new Vector3(h.X, h.Y, h.Z), new Vector3(-h.X, h.Y, h.Z));

            // 2. BACK (-Z)
            AddFace(vertices, indices, new Vector3(0, 0, -1),
                new Vector3(h.X, -h.Y, -h.Z), new Vector3(-h.X, -h.Y, -h.Z),
                new Vector3(-h.X, h.Y, -h.Z), new Vector3(h.X, h.Y, -h.Z));

            // 3. LEFT (-X)
            AddFace(vertices, indices, new Vector3(-1, 0, 0),
                new Vector3(-h.X, -h.Y, -h.Z), new Vector3(-h.X, -h.Y, h.Z),
                new Vector3(-h.X, h.Y, h.Z), new Vector3(-h.X, h.Y, -h.Z));

            // 4. RIGHT (+X)
            AddFace(vertices, indices, new Vector3(1, 0, 0),
                new Vector3(h.X, -h.Y, h.Z), new Vector3(h.X, -h.Y, -h.Z),
                new Vector3(h.X, h.Y, -h.Z), new Vector3(h.X, h.Y, h.Z));

            // 5. TOP (+Y)
            AddFace(vertices, indices, new Vector3(0, 1, 0),
                new Vector3(-h.X, h.Y, h.Z), new Vector3(h.X, h.Y, h.Z),
                new Vector3(h.X, h.Y, -h.Z), new Vector3(-h.X, h.Y, -h.Z));

            // 6. BOTTOM (-Y)
            AddFace(vertices, indices, new Vector3(0, -1, 0),
                new Vector3(-h.X, -h.Y, -h.Z), new Vector3(h.X, -h.Y, -h.Z),
                new Vector3(h.X, -h.Y, h.Z), new Vector3(-h.X, -h.Y, h.Z));

            var vb = new VertexBuffer(device, typeof(VertexPositionNormalTexture), vertices.Count, BufferUsage.WriteOnly);
            vb.SetData(vertices.ToArray());

            var ib = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Count, BufferUsage.WriteOnly);
            ib.SetData(indices.ToArray());

            return (vb, ib, indices.Count / 3);
        }

        private static void AddFace(List<VertexPositionNormalTexture> verts, List<short> indices, Vector3 normal, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            short baseIndex = (short)verts.Count;

            verts.Add(new VertexPositionNormalTexture(v0, normal, new Vector2(0, 1)));
            verts.Add(new VertexPositionNormalTexture(v1, normal, new Vector2(1, 1)));
            verts.Add(new VertexPositionNormalTexture(v2, normal, new Vector2(1, 0)));
            verts.Add(new VertexPositionNormalTexture(v3, normal, new Vector2(0, 0)));

            // Counter-Clockwise Winding for MonoGame Default Rasterizer
            indices.Add(baseIndex);
            indices.Add((short)(baseIndex + 1));
            indices.Add((short)(baseIndex + 2));

            indices.Add(baseIndex);
            indices.Add((short)(baseIndex + 2));
            indices.Add((short)(baseIndex + 3));
        }

        /// <summary>
        /// Creates a smooth UV Sphere primitive with outward smooth normals.
        /// </summary>
        public static (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount) CreateUVSphere(GraphicsDevice device, float radius = 0.5f, int slices = 18, int stacks = 18)
        {
            var vertices = new List<VertexPositionNormalTexture>();
            var indices = new List<short>();

            for (int stack = 0; stack <= stacks; stack++)
            {
                float phi = MathHelper.Pi * stack / stacks;
                float sinPhi = MathF.Sin(phi);
                float cosPhi = MathF.Cos(phi);

                for (int slice = 0; slice <= slices; slice++)
                {
                    float theta = MathHelper.TwoPi * slice / slices;
                    float sinTheta = MathF.Sin(theta);
                    float cosTheta = MathF.Cos(theta);

                    Vector3 normal = new Vector3(sinPhi * cosTheta, cosPhi, sinPhi * sinTheta);
                    Vector3 position = normal * radius;
                    Vector2 uv = new Vector2((float)slice / slices, (float)stack / stacks);

                    vertices.Add(new VertexPositionNormalTexture(position, normal, uv));
                }
            }

            for (int stack = 0; stack < stacks; stack++)
            {
                for (int slice = 0; slice < slices; slice++)
                {
                    short first = (short)((stack * (slices + 1)) + slice);
                    short second = (short)(first + slices + 1);

                    indices.Add(first);
                    indices.Add((short)(first + 1));
                    indices.Add(second);

                    indices.Add((short)(first + 1));
                    indices.Add((short)(second + 1));
                    indices.Add(second);
                }
            }

            var vb = new VertexBuffer(device, typeof(VertexPositionNormalTexture), vertices.Count, BufferUsage.WriteOnly);
            vb.SetData(vertices.ToArray());

            var ib = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Count, BufferUsage.WriteOnly);
            ib.SetData(indices.ToArray());

            return (vb, ib, indices.Count / 3);
        }
    
        /// <summary>Cylinder of radius 0.5 and height 1 centred on the origin (Y up), with flat caps.</summary>
        public static (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount) CreateCylinder(GraphicsDevice device, int slices = 20)
        {
            var vertices = new List<VertexPositionNormalTexture>();
            var indices = new List<short>();
            const float r = 0.5f, h = 0.5f;
            for (int i = 0; i <= slices; i++)
            {
                float a = MathHelper.TwoPi * i / slices;
                var n = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
                vertices.Add(new VertexPositionNormalTexture(new Vector3(n.X * r, -h, n.Z * r), n, new Vector2(i / (float)slices, 1)));
                vertices.Add(new VertexPositionNormalTexture(new Vector3(n.X * r, h, n.Z * r), n, new Vector2(i / (float)slices, 0)));
            }
            for (int i = 0; i < slices; i++)
            {
                short b = (short)(i * 2);
                indices.Add(b); indices.Add((short)(b + 1)); indices.Add((short)(b + 2));
                indices.Add((short)(b + 1)); indices.Add((short)(b + 3)); indices.Add((short)(b + 2));
            }
            foreach (float y in new[] { h, -h })
            {
                var n = new Vector3(0f, MathF.Sign(y), 0f);
                short centre = (short)vertices.Count;
                vertices.Add(new VertexPositionNormalTexture(new Vector3(0f, y, 0f), n, new Vector2(.5f, .5f)));
                for (int i = 0; i <= slices; i++)
                {
                    float a = MathHelper.TwoPi * i / slices;
                    vertices.Add(new VertexPositionNormalTexture(new Vector3(MathF.Cos(a) * r, y, MathF.Sin(a) * r), n, Vector2.Zero));
                }
                for (int i = 0; i < slices; i++)
                {
                    indices.Add(centre); indices.Add((short)(centre + 1 + i)); indices.Add((short)(centre + 2 + i));
                }
            }
            var vb = new VertexBuffer(device, typeof(VertexPositionNormalTexture), vertices.Count, BufferUsage.WriteOnly);
            vb.SetData(vertices.ToArray());
            var ib = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Count, BufferUsage.WriteOnly);
            ib.SetData(indices.ToArray());
            return (vb, ib, indices.Count / 3);
        }
}
}
