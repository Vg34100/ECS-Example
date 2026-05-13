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

        public DigTerrainRenderSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _cameraSystem = cameraSystem;
        }

        public void Update(World world, float deltaTime)
        {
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
            DrawCaveWalls(world, digWorld);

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

            Color depthTint = Color.Lerp(new Color(116, 88, 58), new Color(60, 62, 70), depth);
            float tintAmount = cell == DigCellType.Dirt ? 0.08f : 0.12f;
            baseColor = Color.Lerp(baseColor, depthTint, tintAmount);

            if (cell == DigCellType.Dirt)
            {
                if ((noise % 41) == 0)
                    baseColor = Darken(baseColor, 18);
                else if ((noise % 53) == 0)
                    baseColor = Lighten(baseColor, 12);
            }
            else if (cell == DigCellType.Rock || cell == DigCellType.Bedrock)
            {
                if (cell == DigCellType.Rock)
                    baseColor = GetRockVariantColor(x, y, digWorld, noise, baseColor);
                else if ((noise % 83) == 0)
                    baseColor = Lighten(baseColor, 8);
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

        private static Color GetRockVariantColor(int x, int y, DigWorldComponent digWorld, int noise, Color fallback)
        {
            int coarse = Hash(x / 9, y / 9, digWorld.Seed + 211) % 4;
            Color stone = coarse switch
            {
                0 => new Color(78, 82, 90),   // stone
                1 => new Color(88, 94, 92),   // andesite
                2 => new Color(112, 112, 108), // diorite
                3 => new Color(104, 82, 74),  // granite
                _ => fallback
            };

            int speckle = ((noise >> 3) & 5) - 2;
            stone = new Color(
                Math.Clamp(stone.R + speckle, 0, 255),
                Math.Clamp(stone.G + speckle, 0, 255),
                Math.Clamp(stone.B + speckle, 0, 255));

            if ((noise % 37) == 0)
                stone = Darken(stone, 12);
            else if ((noise % 61) == 0)
                stone = Lighten(stone, 10);

            return stone;
        }

        private void DrawCaveWalls(World world, DigWorldComponent digWorld)
        {
            if (!TryGetCamera(world, out var camera))
                return;

            var view = GetVisibleBounds(camera, digWorld, padding: 0);
            int step = 8;
            for (int y = AlignDown(view.Top, step); y < view.Bottom; y += step)
            {
                for (int x = AlignDown(view.Left, step); x < view.Right; x += step)
                {
                    if (!IsMostlyOpen(digWorld, x, y, step))
                        continue;

                    float depth = MathHelper.Clamp((float)(y - digWorld.SurfaceY) / Math.Max(1, digWorld.Height - digWorld.SurfaceY), 0f, 1f);
                    int hash = Hash(x / step, y / step, digWorld.Seed + 503);
                    Color baseWall = Color.Lerp(new Color(38, 31, 29, 150), new Color(28, 33, 39, 170), depth);
                    int shade = (hash & 7) - 3;
                    var color = new Color(
                        Math.Clamp(baseWall.R + shade, 0, 255),
                        Math.Clamp(baseWall.G + shade, 0, 255),
                        Math.Clamp(baseWall.B + shade, 0, 255),
                        baseWall.A);

                    _spriteBatch.Draw(_pixel, new Rectangle(x, y, step, step), color);

                    if ((hash % 11) == 0)
                        _spriteBatch.Draw(_pixel, new Rectangle(x + 1, y + 1, 2, 1), new Color(75, 66, 58, 95));
                    else if ((hash % 17) == 0)
                        _spriteBatch.Draw(_pixel, new Rectangle(x + 4, y + 2, 1, 3), new Color(18, 20, 24, 85));
                }
            }
        }

        private static bool IsMostlyOpen(DigWorldComponent digWorld, int x, int y, int size)
        {
            int open = 0;
            int total = 0;
            for (int yy = y; yy < y + size && yy < digWorld.Height; yy += 2)
            {
                for (int xx = x; xx < x + size && xx < digWorld.Width; xx += 2)
                {
                    total++;
                    if (DigWorldUtils.GetCell(digWorld, xx, yy) == DigCellType.Empty)
                        open++;
                }
            }

            return total > 0 && open >= total - 1;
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
