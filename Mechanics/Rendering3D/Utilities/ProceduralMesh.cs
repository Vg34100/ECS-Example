using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering3D.Utilities
{
    public static class ProceduralMesh
    {
        public static (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount) CreateBeveledCube(GraphicsDevice device, Vector3 size)
        {
            var vertices = new List<VertexPositionNormalTexture>();
            var indices = new List<short>();

            Vector3 half = size * 0.5f;

            // 6 Faces with smooth outward normal vectors
            AddQuad(vertices, indices, new Vector3(0, 0, 1),  new Vector3(-half.X, -half.Y,  half.Z), new Vector3( half.X, -half.Y,  half.Z), new Vector3( half.X,  half.Y,  half.Z), new Vector3(-half.X,  half.Y,  half.Z));
            AddQuad(vertices, indices, new Vector3(0, 0, -1), new Vector3( half.X, -half.Y, -half.Z), new Vector3(-half.X, -half.Y, -half.Z), new Vector3(-half.X,  half.Y, -half.Z), new Vector3( half.X,  half.Y, -half.Z));
            AddQuad(vertices, indices, new Vector3(-1, 0, 0), new Vector3(-half.X, -half.Y, -half.Z), new Vector3(-half.X, -half.Y,  half.Z), new Vector3(-half.X,  half.Y,  half.Z), new Vector3(-half.X,  half.Y, -half.Z));
            AddQuad(vertices, indices, new Vector3(1, 0, 0),  new Vector3( half.X, -half.Y,  half.Z), new Vector3( half.X, -half.Y, -half.Z), new Vector3( half.X,  half.Y, -half.Z), new Vector3( half.X,  half.Y,  half.Z));
            AddQuad(vertices, indices, new Vector3(0, 1, 0),  new Vector3(-half.X,  half.Y,  half.Z), new Vector3( half.X,  half.Y,  half.Z), new Vector3( half.X,  half.Y, -half.Z), new Vector3(-half.X,  half.Y, -half.Z));
            AddQuad(vertices, indices, new Vector3(0, -1, 0), new Vector3(-half.X, -half.Y, -half.Z), new Vector3( half.X, -half.Y, -half.Z), new Vector3( half.X, -half.Y,  half.Z), new Vector3(-half.X, -half.Y,  half.Z));

            var vb = new VertexBuffer(device, typeof(VertexPositionNormalTexture), vertices.Count, BufferUsage.WriteOnly);
            vb.SetData(vertices.ToArray());

            var ib = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Count, BufferUsage.WriteOnly);
            ib.SetData(indices.ToArray());

            return (vb, ib, indices.Count / 3);
        }

        private static void AddQuad(List<VertexPositionNormalTexture> verts, List<short> indices, Vector3 normal, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            short baseIndex = (short)verts.Count;

            verts.Add(new VertexPositionNormalTexture(v0, normal, new Vector2(0, 1)));
            verts.Add(new VertexPositionNormalTexture(v1, normal, new Vector2(1, 1)));
            verts.Add(new VertexPositionNormalTexture(v2, normal, new Vector2(1, 0)));
            verts.Add(new VertexPositionNormalTexture(v3, normal, new Vector2(0, 0)));

            indices.Add(baseIndex);
            indices.Add((short)(baseIndex + 1));
            indices.Add((short)(baseIndex + 2));

            indices.Add(baseIndex);
            indices.Add((short)(baseIndex + 2));
            indices.Add((short)(baseIndex + 3));
        }

        public static (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount) CreateUVSphere(GraphicsDevice device, float radius = 0.5f, int slices = 16, int stacks = 16)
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
                    indices.Add(second);
                    indices.Add((short)(first + 1));

                    indices.Add((short)(first + 1));
                    indices.Add(second);
                    indices.Add((short)(second + 1));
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
