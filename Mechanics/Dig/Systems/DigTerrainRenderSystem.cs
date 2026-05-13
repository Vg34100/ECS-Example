using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Camera.Systems;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigTerrainRenderSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly CameraSystem _cameraSystem;
        private Texture2D[] _chunkTextures;
        private Color[][] _chunkBuffers;
        private int[] _chunkHashes;
        private int _chunkColumns;
        private int _chunkRows;
        private int _worldWidth;
        private int _worldHeight;
        private Texture2D _pixel;
        private float _time;

        public DigTerrainRenderSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _cameraSystem = cameraSystem;
        }

        public void Update(World world, float deltaTime)
        {
            _time += deltaTime;
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            EnsureTextures(worldEntity, ref digWorld, world);
        }

        public void Draw(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            EnsureTextures(worldEntity, ref digWorld, world);
            EnsurePixel();

            var viewMatrix = _cameraSystem.GetViewMatrix(world);
            _spriteBatch.Begin(transformMatrix: viewMatrix, samplerState: SamplerState.PointClamp);
            DrawCaveBackdrops(world, digWorld);

            for (int chunkY = 0; chunkY < _chunkRows; chunkY++)
            {
                for (int chunkX = 0; chunkX < _chunkColumns; chunkX++)
                {
                    int index = (chunkY * _chunkColumns) + chunkX;
                    var texture = _chunkTextures[index];
                    if (texture == null)
                        continue;

                    _spriteBatch.Draw(texture, new Vector2(chunkX * DigWorldComponent.ChunkSize, chunkY * DigWorldComponent.ChunkSize), Color.White);
                }
            }

            DrawAtmosphere(world, digWorld);
            DrawOreGlints(world, digWorld);
            _spriteBatch.End();
        }

        private void EnsureTextures(Entity worldEntity, ref DigWorldComponent digWorld, World world)
        {
            digWorld.EnsureDirtyChunks();

            if (_chunkTextures == null ||
                _worldWidth != digWorld.Width ||
                _worldHeight != digWorld.Height ||
                _chunkColumns != digWorld.ChunkColumns ||
                _chunkRows != digWorld.ChunkRows)
            {
                DisposeTextures();
                _worldWidth = digWorld.Width;
                _worldHeight = digWorld.Height;
                _chunkColumns = digWorld.ChunkColumns;
                _chunkRows = digWorld.ChunkRows;
                _chunkTextures = new Texture2D[_chunkColumns * _chunkRows];
                _chunkBuffers = new Color[_chunkTextures.Length][];
                _chunkHashes = new int[_chunkTextures.Length];

                for (int chunkY = 0; chunkY < _chunkRows; chunkY++)
                {
                    for (int chunkX = 0; chunkX < _chunkColumns; chunkX++)
                    {
                        int index = (chunkY * _chunkColumns) + chunkX;
                        int width = GetChunkWidth(digWorld, chunkX);
                        int height = GetChunkHeight(digWorld, chunkY);
                        _chunkTextures[index] = new Texture2D(_spriteBatch.GraphicsDevice, width, height);
                        _chunkBuffers[index] = new Color[width * height];
                        _chunkHashes[index] = int.MinValue;
                    }
                }

                digWorld.MarkAllChunksDirty();
            }

            bool uploadedAny = false;
            for (int chunkIndex = 0; chunkIndex < _chunkTextures.Length; chunkIndex++)
            {
                int chunkX = chunkIndex % _chunkColumns;
                int chunkY = chunkIndex / _chunkColumns;
                int hash = ComputeChunkHash(digWorld, chunkX, chunkY);
                bool markedDirty = digWorld.TextureDirty &&
                    digWorld.DirtyChunks != null &&
                    chunkIndex < digWorld.DirtyChunks.Length &&
                    digWorld.DirtyChunks[chunkIndex];

                if (!markedDirty && _chunkHashes[chunkIndex] == hash)
                    continue;

                UpdateChunk(digWorld, chunkX, chunkY, chunkIndex);
                _chunkHashes[chunkIndex] = hash;
                uploadedAny = true;
            }

            if (digWorld.TextureDirty || uploadedAny)
            {
                digWorld.ClearDirtyChunks();
                world.AddComponent(worldEntity, digWorld);
            }
        }

        private void UpdateChunk(DigWorldComponent digWorld, int chunkX, int chunkY, int chunkIndex)
        {
            int startX = chunkX * DigWorldComponent.ChunkSize;
            int startY = chunkY * DigWorldComponent.ChunkSize;
            int width = GetChunkWidth(digWorld, chunkX);
            int height = GetChunkHeight(digWorld, chunkY);
            var buffer = _chunkBuffers[chunkIndex];

            int write = 0;
            for (int y = 0; y < height; y++)
            {
                int worldY = startY + y;
                int row = worldY * digWorld.Width;
                for (int x = 0; x < width; x++)
                {
                    int worldX = startX + x;
                    buffer[write++] = GetCellColor((DigCellType)digWorld.Cells[row + worldX], worldX, worldY, digWorld);
                }
            }

            _chunkTextures[chunkIndex].SetData(buffer);
        }

        private static int ComputeChunkHash(DigWorldComponent digWorld, int chunkX, int chunkY)
        {
            int startX = chunkX * DigWorldComponent.ChunkSize;
            int startY = chunkY * DigWorldComponent.ChunkSize;
            int width = GetChunkWidth(digWorld, chunkX);
            int height = GetChunkHeight(digWorld, chunkY);

            unchecked
            {
                int hash = 17;
                for (int y = 0; y < height; y++)
                {
                    int row = (startY + y) * digWorld.Width;
                    for (int x = 0; x < width; x++)
                        hash = (hash * 31) + digWorld.Cells[row + startX + x];
                }
                return hash;
            }
        }

        private static int GetChunkWidth(DigWorldComponent digWorld, int chunkX)
        {
            int startX = chunkX * DigWorldComponent.ChunkSize;
            return System.Math.Min(DigWorldComponent.ChunkSize, digWorld.Width - startX);
        }

        private static int GetChunkHeight(DigWorldComponent digWorld, int chunkY)
        {
            int startY = chunkY * DigWorldComponent.ChunkSize;
            return System.Math.Min(DigWorldComponent.ChunkSize, digWorld.Height - startY);
        }

        private static Color GetCellColor(DigCellType cell, int x, int y, DigWorldComponent digWorld)
        {
            if (cell == DigCellType.Empty)
                return Color.Transparent;

            float depth = MathHelper.Clamp((float)(y - digWorld.SurfaceY) / Math.Max(1, digWorld.Height - digWorld.SurfaceY), 0f, 1f);
            int noise = Hash(x, y, digWorld.Seed);
            int shade = ((noise & 7) - 3);
            Color baseColor = cell switch
            {
                DigCellType.Dirt => new Color(105 + shade, 69 + shade, 42 + shade),
                DigCellType.Rock => new Color(76 + shade, 80 + shade, 88 + shade),
                DigCellType.Gold => new Color(212 + (shade * 2), 166 + shade, 45),
                DigCellType.Iron => new Color(142 + shade, 105 + shade, 84 + shade),
                DigCellType.Bedrock => new Color(28, 30, 38),
                _ => Color.Magenta
            };

            Color depthTint = depth < 0.38f
                ? Color.Lerp(new Color(130, 86, 48), new Color(95, 80, 72), depth / 0.38f)
                : Color.Lerp(new Color(84, 82, 92), new Color(42, 48, 66), (depth - 0.38f) / 0.62f);

            baseColor = Color.Lerp(baseColor, depthTint, cell == DigCellType.Dirt ? 0.18f : 0.28f);

            if (cell == DigCellType.Dirt)
            {
                if ((noise % 41) == 0)
                    baseColor = Darken(baseColor, 18);
                else if ((noise % 53) == 0)
                    baseColor = Lighten(baseColor, 12);
            }
            else if (cell == DigCellType.Rock || cell == DigCellType.Bedrock)
            {
                if (((x + (y * 2) + (noise & 3)) % 19) == 0)
                    baseColor = Darken(baseColor, cell == DigCellType.Bedrock ? 12 : 20);
                else if ((noise % 67) == 0)
                    baseColor = Lighten(baseColor, 10);
            }
            else if (cell == DigCellType.Gold || cell == DigCellType.Iron)
            {
                if ((noise % 17) == 0)
                    baseColor = Lighten(baseColor, cell == DigCellType.Gold ? 35 : 22);
                else if ((noise % 23) == 0)
                    baseColor = Darken(baseColor, 14);
            }

            return baseColor;
        }

        private void DrawCaveBackdrops(World world, DigWorldComponent digWorld)
        {
            if (!TryGetCamera(world, out var camera))
                return;

            var view = GetVisibleBounds(camera, digWorld, padding: 8);
            int step = 16;
            for (int y = AlignDown(view.Top, step); y < view.Bottom; y += step)
            {
                for (int x = AlignDown(view.Left, step); x < view.Right; x += step)
                {
                    if (DigWorldUtils.GetCell(digWorld, x, y) != DigCellType.Empty)
                        continue;

                    int hash = Hash(x / step, y / step, digWorld.Seed + 91);
                    if ((hash % 5) != 0)
                        continue;

                    float depth = MathHelper.Clamp((float)(y - digWorld.SurfaceY) / Math.Max(1, digWorld.Height - digWorld.SurfaceY), 0f, 1f);
                    var color = Color.Lerp(new Color(18, 22, 30, 95), new Color(10, 15, 28, 145), depth);
                    int width = 18 + (hash & 31);
                    int height = 5 + ((hash >> 5) & 15);
                    _spriteBatch.Draw(_pixel, new Rectangle(x, y, width, height), color);
                }
            }
        }

        private void DrawAtmosphere(World world, DigWorldComponent digWorld)
        {
            if (!TryGetCamera(world, out var camera))
                return;

            var view = GetVisibleBounds(camera, digWorld, padding: 0);
            float depth = MathHelper.Clamp((camera.Position.Y + (view.Height * 0.5f) - digWorld.SurfaceY) / Math.Max(1, digWorld.Height - digWorld.SurfaceY), 0f, 1f);
            int dustCount = 22 + (int)(depth * 34f);

            for (int i = 0; i < dustCount; i++)
            {
                int hash = Hash(i * 17, (int)(_time * 7f), digWorld.Seed + 311);
                float px = view.Left + PositiveModulo(hash, Math.Max(1, view.Width));
                float drift = (float)Math.Sin((_time * 0.7f) + (i * 1.73f)) * 5f;
                float fall = PositiveModulo((int)(_time * (7f + (i % 5))) + (hash >> 8), Math.Max(1, view.Height + 60)) - 30;
                float py = view.Top + fall;
                int alpha = (int)(28 + (depth * 42));
                _spriteBatch.Draw(_pixel, new Rectangle((int)(px + drift), (int)py, 1, 1), new Color(210, 190, 150, alpha));
            }

            int darkness = (int)(MathHelper.Clamp(depth * 95f, 0f, 95f));
            if (darkness > 0)
                _spriteBatch.Draw(_pixel, view, new Color(8, 12, 22, darkness));
        }

        private void DrawOreGlints(World world, DigWorldComponent digWorld)
        {
            if (!TryGetCamera(world, out var camera))
                return;

            var view = GetVisibleBounds(camera, digWorld, padding: 4);
            for (int y = view.Top; y < view.Bottom; y++)
            {
                int row = y * digWorld.Width;
                for (int x = view.Left; x < view.Right; x++)
                {
                    var cell = (DigCellType)digWorld.Cells[row + x];
                    if (cell != DigCellType.Gold && cell != DigCellType.Iron)
                        continue;

                    int hash = Hash(x, y, digWorld.Seed + 701);
                    if ((hash % 29) != 0)
                        continue;

                    float pulse = (float)Math.Sin(_time * 4.5f + (hash & 31));
                    if (pulse < 0.35f)
                        continue;

                    var color = cell == DigCellType.Gold
                        ? new Color(255, 247, 165, (int)(80 + pulse * 100))
                        : new Color(230, 220, 205, (int)(45 + pulse * 70));
                    _spriteBatch.Draw(_pixel, new Rectangle(x, y, 1, 1), color);
                }
            }
        }

        private bool TryGetCamera(World world, out CameraComponent camera)
        {
            foreach (var entity in world.Query<CameraComponent>())
            {
                camera = world.GetComponent<CameraComponent>(entity);
                if (camera.IsActive)
                    return true;
            }

            camera = default;
            return false;
        }

        private Rectangle GetVisibleBounds(CameraComponent camera, DigWorldComponent digWorld, int padding)
        {
            var viewport = _spriteBatch.GraphicsDevice.Viewport;
            int left = Math.Max(0, (int)Math.Floor(camera.Position.X) - padding);
            int top = Math.Max(0, (int)Math.Floor(camera.Position.Y) - padding);
            int right = Math.Min(digWorld.Width, (int)Math.Ceiling(camera.Position.X + (viewport.Width / camera.Zoom)) + padding);
            int bottom = Math.Min(digWorld.Height, (int)Math.Ceiling(camera.Position.Y + (viewport.Height / camera.Zoom)) + padding);
            return new Rectangle(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
        }

        private void EnsurePixel()
        {
            if (_pixel != null)
                return;

            _pixel = new Texture2D(_spriteBatch.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        private static int Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = seed;
                h = (h * 397) ^ x;
                h = (h * 397) ^ y;
                h ^= h >> 13;
                h *= 1274126177;
                return h & 0x7fffffff;
            }
        }

        private static int PositiveModulo(int value, int divisor)
        {
            int result = value % divisor;
            return result < 0 ? result + divisor : result;
        }

        private static int AlignDown(int value, int step)
        {
            return value - PositiveModulo(value, step);
        }

        private static Color Lighten(Color color, int amount)
        {
            return new Color(
                Math.Min(255, color.R + amount),
                Math.Min(255, color.G + amount),
                Math.Min(255, color.B + amount),
                color.A);
        }

        private static Color Darken(Color color, int amount)
        {
            return new Color(
                Math.Max(0, color.R - amount),
                Math.Max(0, color.G - amount),
                Math.Max(0, color.B - amount),
                color.A);
        }

        private void DisposeTextures()
        {
            if (_chunkTextures == null)
                return;

            foreach (var texture in _chunkTextures)
                texture?.Dispose();

            _chunkTextures = null;
            _chunkBuffers = null;
            _chunkHashes = null;
        }
    }
}
