using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering3D.Utilities
{
    public static class ProceduralMesh
    {
        public static (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount) CreateBeveledCube(GraphicsDevice device, Vector3 size, float bevelRadius = 0.08f)
        {
            float hx = size.X * 0.5f - bevelRadius;
            float hy = size.Y * 0.5f - bevelRadius;
            float hz = size.Z * 0.5f - bevelRadius;

            var verticesList = new List<VertexPositionNormalTexture>();
            var indicesList = new List<short>();

            // Generate 8 corner positions
            Vector3[] corners = new Vector3[]
            {
                new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz),
                new Vector3(hx, hy, -hz),  new Vector3(-hx, hy, -hz),
                new Vector3(-hx, -hy, hz),  new Vector3(hx, -hy, hz),
                new Vector3(hx, hy, hz),   new Vector3(-hx, hy, hz)
            };

            // 6 Faces with rounded normal transitions
            AddQuadFace(verticesList, indicesList, new Vector3(0, 0, -1), corners[0], corners[1], corners[2], corners[3], size);
            AddQuadFace(verticesList, indicesList, new Vector3(0, 0, 1),  corners[5], corners[4], corners[7], corners[6], size);
            AddQuadFace(verticesList, indicesList, new Vector3(-1, 0, 0), corners[4], corners[0], corners[3], corners[7], size);
            AddQuadFace(verticesList, indicesList, new Vector3(1, 0, 0),  corners[1], corners[5], corners[6], corners[2], size);
            AddQuadFace(verticesList, indicesList, new Vector3(0, 1, 0),  corners[3], corners[2], corners[6], corners[7], size);
            AddQuadFace(verticesList, indicesList, new Vector3(0, -1, 0), corners[4], corners[5], corners[1], corners[0], size);

            var vb = new VertexBuffer(device, typeof(VertexPositionNormalTexture), verticesList.Count, BufferUsage.WriteOnly);
            vb.SetData(verticesList.ToArray());

            var ib = new IndexBuffer(device, IndexElementSize.SixteenBits, indicesList.Count, BufferUsage.WriteOnly);
            ib.SetData(indicesList.ToArray());

            return (vb, ib, indicesList.Count / 3);
        }

        private static void AddQuadFace(List<VertexPositionNormalTexture> verts, List<short> indices, Vector3 normal, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 size)
        {
            short baseIndex = (short)verts.Count;

            Vector3 offset = normal * 0.08f;
            verts.Add(new VertexPositionNormalTexture(v0 + offset, normal, new Vector2(0, 1)));
            verts.Add(new VertexPositionNormalTexture(v1 + offset, normal, new Vector2(1, 1)));
            verts.Add(new VertexPositionNormalTexture(v2 + offset, normal, new Vector2(1, 0)));
            verts.Add(new VertexPositionNormalTexture(v3 + offset, normal, new Vector2(0, 0)));

            indices.Add(baseIndex);
            indices.Add((short)(baseIndex + 1));
            indices.Add((short)(baseIndex + 2));

            indices.Add(baseIndex);
            indices.Add((short)(baseIndex + 2));
            indices.Add((short)(baseIndex + 3));
        }

        public static (VertexBuffer Vertices, IndexBuffer Indices, int TriangleCount) CreateUVSphere(GraphicsDevice device, float radius = 0.5f, int slices = 16, int stacks = 16)
        {
            var verticesList = new List<VertexPositionNormalTexture>();
            var indicesList = new List<short>();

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

                    verticesList.Add(new VertexPositionNormalTexture(position, normal, uv));
                }
            }

            for (int stack = 0; stack < stacks; stack++)
            {
                for (int slice = 0; slice < slices; slice++)
                {
                    short first = (short)((stack * (slices + 1)) + slice);
                    short second = (short)(first + slices + 1);

                    indicesList.Add(first);
                    indicesList.Add(second);
                    indicesList.Add((short)(first + 1));

                    indicesList.Add((short)(first + 1));
                    indicesList.Add(second);
                    indicesList.Add((short)(second + 1));
                }
            }

            var vb = new VertexBuffer(device, typeof(VertexPositionNormalTexture), verticesList.Count, BufferUsage.WriteOnly);
            vb.SetData(verticesList.ToArray());

            var ib = new IndexBuffer(device, IndexElementSize.SixteenBits, indicesList.Count, BufferUsage.WriteOnly);
            ib.SetData(indicesList.ToArray());

            return (vb, ib, indicesList.Count / 3);
        }
    }
}
