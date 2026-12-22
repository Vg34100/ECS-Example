using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Rendering3D.Utilities
{
    /// <summary>
    /// Draws textured, lit, fogged meshes (<see cref="VertexPositionNormalColorTexture"/>): model parts, static scenery
    /// buffers and small per-frame triangle lists. Tint multiplies the texture, emissive adds a glow / hit flash, alpha
    /// queues the draw back-to-front for <see cref="End"/>. Unlit draws (sky, glow) skip the lights but keep the fog.
    /// </summary>
    public sealed class MeshBatch3D : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly BasicEffect _effect;
        private readonly List<(VertexBuffer Buffer, VertexPositionNormalColorTexture[] User, int Triangles, Matrix World, Texture2D Texture, Color Tint, float Alpha, float Emissive, bool Unlit, float Depth)> _translucent = new();
        private Vector3 _cameraPosition, _ambient;
        private bool _begun;
        private bool _fog;

        public SamplerState Sampler = SamplerState.LinearWrap;
        public int DrawCalls { get; private set; }

        public MeshBatch3D(GraphicsDevice device)
        {
            _device = device;
            _effect = new BasicEffect(device)
            {
                LightingEnabled = true,
                PreferPerPixelLighting = true,
                VertexColorEnabled = true,
                TextureEnabled = true,
                SpecularColor = Vector3.Zero,
                SpecularPower = 1f,
            };
        }

        public void Dispose() => _effect.Dispose();

        public void ApplyEnvironment(Render3DEnvironmentComponent env)
        {
            _effect.DirectionalLight0.Enabled = true;
            _effect.DirectionalLight0.Direction = Vector3.Normalize(env.SunDirection == Vector3.Zero ? new Vector3(-.5f, -1f, -.4f) : env.SunDirection);
            _effect.DirectionalLight0.DiffuseColor = env.SunColor.ToVector3();
            _effect.DirectionalLight0.SpecularColor = Vector3.Zero;
            _effect.DirectionalLight1.Enabled = true;
            _effect.DirectionalLight1.Direction = -_effect.DirectionalLight0.Direction;
            _effect.DirectionalLight1.DiffuseColor = env.FillColor.ToVector3();
            _effect.DirectionalLight1.SpecularColor = Vector3.Zero;
            _effect.DirectionalLight2.Enabled = false;
            _ambient = env.AmbientColor.ToVector3();
            _effect.AmbientLightColor = _ambient;
            _fog = env.FogEnd > env.FogStart;
            _effect.FogEnabled = _fog;
            _effect.FogColor = env.FogColor.ToVector3();
            _effect.FogStart = env.FogStart;
            _effect.FogEnd = env.FogEnd;
        }

        public void Begin(Matrix view, Matrix projection, Vector3 cameraPosition)
        {
            _effect.View = view;
            _effect.Projection = projection;
            _cameraPosition = cameraPosition;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.BlendState = BlendState.Opaque;
            _device.SamplerStates[0] = Sampler;
            _translucent.Clear();
            DrawCalls = 0;
            _begun = true;
        }

        /// <summary>Draws a whole vertex buffer (triangle list).</summary>
        public void Draw(VertexBuffer buffer, int triangles, Matrix world, Texture2D texture, Color tint, float alpha = 1f, float emissive = 0f, bool unlit = false)
        {
            if (!_begun) throw new InvalidOperationException("Begin first.");
            if (buffer == null || triangles <= 0 || alpha <= 0f) return;
            if (alpha < .999f)
            {
                _translucent.Add((buffer, null, triangles, world, texture, tint, alpha, emissive, unlit, Vector3.DistanceSquared(world.Translation, _cameraPosition)));
                return;
            }
            DrawNow(buffer, null, triangles, world, texture, tint, 1f, emissive, unlit);
        }

        public void Draw(GpuModelPart part, Matrix world, Texture2D texture, Color tint, float alpha = 1f, float emissive = 0f) =>
            Draw(part?.Buffer, part?.Triangles ?? 0, world, texture, tint, alpha, part != null && part.Glow ? MathF.Max(emissive, .55f) : emissive);

        /// <summary>Draws vertices from memory (small dynamic meshes: water, rings, decals).</summary>
        public void DrawUser(VertexPositionNormalColorTexture[] vertices, int triangles, Matrix world, Texture2D texture, Color tint, float alpha = 1f, float emissive = 0f, bool unlit = false)
        {
            if (!_begun) throw new InvalidOperationException("Begin first.");
            if (vertices == null || triangles <= 0 || alpha <= 0f) return;
            if (alpha < .999f)
            {
                _translucent.Add((null, vertices, triangles, world, texture, tint, alpha, emissive, unlit, Vector3.DistanceSquared(world.Translation, _cameraPosition)));
                return;
            }
            DrawNow(null, vertices, triangles, world, texture, tint, 1f, emissive, unlit);
        }

        public void End()
        {
            if (!_begun) return;
            if (_translucent.Count > 0)
            {
                _translucent.Sort((x, y) => y.Depth.CompareTo(x.Depth));
                _device.BlendState = BlendState.AlphaBlend;
                _device.DepthStencilState = DepthStencilState.DepthRead;
                foreach (var t in _translucent) DrawNow(t.Buffer, t.User, t.Triangles, t.World, t.Texture, t.Tint, t.Alpha, t.Emissive, t.Unlit);
                _translucent.Clear();
                _device.BlendState = BlendState.Opaque;
                _device.DepthStencilState = DepthStencilState.Default;
            }
            _begun = false;
        }

        private void DrawNow(VertexBuffer buffer, VertexPositionNormalColorTexture[] user, int triangles, Matrix world, Texture2D texture, Color tint, float alpha, float emissive, bool unlit)
        {
            _effect.World = world;
            _effect.TextureEnabled = texture != null;
            _effect.Texture = texture;
            var c = tint.ToVector3();
            _effect.LightingEnabled = !unlit;
            _effect.FogEnabled = _fog && !unlit; // unlit = sky / glow: never fogged
            _effect.DiffuseColor = unlit ? Vector3.Zero : c;
            _effect.EmissiveColor = unlit ? c : c * MathHelper.Clamp(emissive, 0f, 1f);
            _effect.AmbientLightColor = unlit ? Vector3.Zero : _ambient;
            _effect.Alpha = alpha;
            _device.SamplerStates[0] = Sampler;
            foreach (var pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                if (buffer != null)
                {
                    _device.SetVertexBuffer(buffer);
                    _device.DrawPrimitives(PrimitiveType.TriangleList, 0, triangles);
                }
                else _device.DrawUserPrimitives(PrimitiveType.TriangleList, user, 0, triangles);
            }
            DrawCalls++;
        }
    }
}
