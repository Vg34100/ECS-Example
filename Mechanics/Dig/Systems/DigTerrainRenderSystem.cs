using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Dig.Presentation;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigTerrainRenderSystem : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            DisposeTextures();
            _styled?.Dispose();
            _styled = null;
            _spriteBatch?.Dispose();
        }

        private readonly SpriteBatch _spriteBatch;
        private readonly CameraSystem _cameraSystem;
        private Texture2D[] _cellTextures;
        private Texture2D[] _wallTextures;
        private Color[][] _cellBuffers;
        private Color[][] _wallBuffers;
        private int[] _cellHashes;
        private int[] _wallHashes;
        private int _chunkColumns;
        private int _chunkRows;
        private int _worldWidth;
        private int _worldHeight;
        private DigStyledTerrainRenderer _styled;

        public DigTerrainRenderSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _cameraSystem = cameraSystem;
        }

        public void Update(World world, float deltaTime)
        {
            // Art styles other than CLASSIC draw through the styled renderer (Presentation/).
            var style = DigArtStyles.GetActive(world);
            if (style.UsesStyledRenderer)
            {
                (_styled ??= new DigStyledTerrainRenderer(_spriteBatch.GraphicsDevice)).Sync(world, style);
                return;
            }

            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            EnsureTextures(worldEntity, ref digWorld, world);
        }

        public void Draw(World world)
        {
            var style = DigArtStyles.GetActive(world);
            if (style.UsesStyledRenderer)
            {
                (_styled ??= new DigStyledTerrainRenderer(_spriteBatch.GraphicsDevice)).Draw(world, style, _spriteBatch, _cameraSystem.GetViewMatrix(world));
                return;
            }

            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            EnsureTextures(worldEntity, ref digWorld, world);

            var viewMatrix = _cameraSystem.GetViewMatrix(world);
            _spriteBatch.Begin(transformMatrix: viewMatrix, samplerState: SamplerState.PointClamp);
            for (int chunkY = 0; chunkY < _chunkRows; chunkY++)
            {
                for (int chunkX = 0; chunkX < _chunkColumns; chunkX++)
                {
                    int index = (chunkY * _chunkColumns) + chunkX;
                    var position = new Vector2(chunkX * DigWorldComponent.ChunkSize, chunkY * DigWorldComponent.ChunkSize);
                    _spriteBatch.Draw(_wallTextures[index], position, Color.White);
                    _spriteBatch.Draw(_cellTextures[index], position, Color.White);
                }
            }
            _spriteBatch.End();
        }

        private void EnsureTextures(Entity worldEntity, ref DigWorldComponent digWorld, World world)
        {
            digWorld.EnsureDirtyChunks();

            if (_cellTextures == null ||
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
                int chunkCount = _chunkColumns * _chunkRows;
                _cellTextures = new Texture2D[chunkCount];
                _wallTextures = new Texture2D[chunkCount];
                _cellBuffers = new Color[chunkCount][];
                _wallBuffers = new Color[chunkCount][];
                _cellHashes = new int[chunkCount];
                _wallHashes = new int[chunkCount];

                for (int chunkY = 0; chunkY < _chunkRows; chunkY++)
                {
                    for (int chunkX = 0; chunkX < _chunkColumns; chunkX++)
                    {
                        int index = (chunkY * _chunkColumns) + chunkX;
                        int width = GetChunkWidth(digWorld, chunkX);
                        int height = GetChunkHeight(digWorld, chunkY);
                        _cellTextures[index] = new Texture2D(_spriteBatch.GraphicsDevice, width, height);
                        _wallTextures[index] = new Texture2D(_spriteBatch.GraphicsDevice, width, height);
                        _cellBuffers[index] = new Color[width * height];
                        _wallBuffers[index] = new Color[width * height];
                        _cellHashes[index] = int.MinValue;
                        _wallHashes[index] = int.MinValue;
                    }
                }

                digWorld.MarkAllChunksDirty();
            }

            bool uploadedAny = false;
            for (int chunkIndex = 0; chunkIndex < _cellTextures.Length; chunkIndex++)
            {
                int chunkX = chunkIndex % _chunkColumns;
                int chunkY = chunkIndex / _chunkColumns;
                int cellHash = ComputeChunkHash(digWorld.Cells, digWorld, chunkX, chunkY, 17);
                int wallHash = ComputeChunkHash(digWorld.WallCells, digWorld, chunkX, chunkY, 23);
                bool markedDirty = digWorld.TextureDirty &&
                    digWorld.DirtyChunks != null &&
                    chunkIndex < digWorld.DirtyChunks.Length &&
                    digWorld.DirtyChunks[chunkIndex];

                if (markedDirty || _cellHashes[chunkIndex] != cellHash)
                {
                    UpdateCellChunk(digWorld, chunkX, chunkY, chunkIndex);
                    _cellHashes[chunkIndex] = cellHash;
                    uploadedAny = true;
                }

                if (markedDirty || _wallHashes[chunkIndex] != wallHash)
                {
                    UpdateWallChunk(digWorld, chunkX, chunkY, chunkIndex);
                    _wallHashes[chunkIndex] = wallHash;
                    uploadedAny = true;
                }
            }

            if (digWorld.TextureDirty || uploadedAny)
            {
                digWorld.ClearDirtyChunks();
                world.AddComponent(worldEntity, digWorld);
            }
        }

        private void UpdateCellChunk(DigWorldComponent digWorld, int chunkX, int chunkY, int chunkIndex)
        {
            int startX = chunkX * DigWorldComponent.ChunkSize;
            int startY = chunkY * DigWorldComponent.ChunkSize;
            int width = GetChunkWidth(digWorld, chunkX);
            int height = GetChunkHeight(digWorld, chunkY);
            var buffer = _cellBuffers[chunkIndex];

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

            _cellTextures[chunkIndex].SetData(buffer);
        }

        private void UpdateWallChunk(DigWorldComponent digWorld, int chunkX, int chunkY, int chunkIndex)
        {
            int startX = chunkX * DigWorldComponent.ChunkSize;
            int startY = chunkY * DigWorldComponent.ChunkSize;
            int width = GetChunkWidth(digWorld, chunkX);
            int height = GetChunkHeight(digWorld, chunkY);
            var buffer = _wallBuffers[chunkIndex];

            int write = 0;
            for (int y = 0; y < height; y++)
            {
                int worldY = startY + y;
                int row = worldY * digWorld.Width;
                for (int x = 0; x < width; x++)
                {
                    int worldX = startX + x;
                    buffer[write++] = GetWallColor((DigWallType)digWorld.WallCells[row + worldX], worldX, worldY, digWorld);
                }
            }

            _wallTextures[chunkIndex].SetData(buffer);
        }

        private static int ComputeChunkHash(byte[] source, DigWorldComponent digWorld, int chunkX, int chunkY, int seed)
        {
            if (source == null)
                return 0;

            int startX = chunkX * DigWorldComponent.ChunkSize;
            int startY = chunkY * DigWorldComponent.ChunkSize;
            int width = GetChunkWidth(digWorld, chunkX);
            int height = GetChunkHeight(digWorld, chunkY);

            unchecked
            {
                int hash = seed;
                for (int y = 0; y < height; y++)
                {
                    int row = (startY + y) * digWorld.Width;
                    for (int x = 0; x < width; x++)
                        hash = (hash * 31) + source[row + startX + x];
                }
                return hash;
            }
        }

        private static int GetChunkWidth(DigWorldComponent digWorld, int chunkX)
        {
            int startX = chunkX * DigWorldComponent.ChunkSize;
            return Math.Min(DigWorldComponent.ChunkSize, digWorld.Width - startX);
        }

        private static int GetChunkHeight(DigWorldComponent digWorld, int chunkY)
        {
            int startY = chunkY * DigWorldComponent.ChunkSize;
            return Math.Min(DigWorldComponent.ChunkSize, digWorld.Height - startY);
        }

        private static Color GetCellColor(DigCellType cell, int x, int y, DigWorldComponent digWorld)
        {
            if (cell == DigCellType.Empty)
                return Color.Transparent;

            int noise = Hash(x, y, digWorld.Seed);
            int shade = ((noise & 7) - 3);
            Color baseColor = cell switch
            {
                DigCellType.Dirt => new Color(105 + shade, 69 + shade, 42 + shade),
                DigCellType.Rock => new Color(76 + shade, 80 + shade, 88 + shade),
                DigCellType.Stone => new Color(76 + shade, 80 + shade, 88 + shade),
                DigCellType.Andesite => new Color(88 + shade, 94 + shade, 92 + shade),
                DigCellType.Diorite => new Color(112 + shade, 112 + shade, 108 + shade),
                DigCellType.Granite => new Color(104 + shade, 82 + shade, 74 + shade),
                DigCellType.Gold => new Color(212 + (shade * 2), 166 + shade, 45),
                DigCellType.Iron => new Color(142 + shade, 105 + shade, 84 + shade),
                DigCellType.Copper or DigCellType.Cobalt or DigCellType.Emberite => DigOres.Of(cell).Main,
                DigCellType.Bedrock => new Color(28, 30, 38),
                DigCellType.Magma => new Color(236 + shade * 2, 92 + shade * 4, 34),
                DigCellType.Crystal => new Color(120 + shade * 3, 230, 236),
                DigCellType.Gem => new Color(236 + shade * 2, 90 + shade * 3, 170),
                _ => Color.Magenta
            };

            float depth = MathHelper.Clamp((float)(y - digWorld.SurfaceY) / Math.Max(1, digWorld.Height - digWorld.SurfaceY), 0f, 1f);
            Color depthTint = Color.Lerp(new Color(116, 88, 58), new Color(60, 62, 70), depth);
            baseColor = Color.Lerp(baseColor, depthTint, cell == DigCellType.Dirt ? 0.08f : 0.12f);

            if (cell == DigCellType.Dirt)
            {
                if ((noise % 41) == 0)
                    baseColor = Darken(baseColor, 18);
                else if ((noise % 53) == 0)
                    baseColor = Lighten(baseColor, 12);
            }
            else if (DigWorldUtils.IsStoneLike(cell) || cell == DigCellType.Bedrock)
            {
                if ((noise % 83) == 0)
                    baseColor = Lighten(baseColor, 8);
                else if ((noise % 47) == 0)
                    baseColor = Darken(baseColor, 8);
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

        private static Color GetWallColor(DigWallType wall, int x, int y, DigWorldComponent digWorld)
        {
            if (wall == DigWallType.Empty)
                return Color.Transparent;

            int noise = Hash(x, y, digWorld.Seed + 811);
            int shade = (noise & 7) - 3;
            Color color = wall switch
            {
                DigWallType.Dirt => new Color(58 + shade, 42 + shade, 31 + shade, 132),
                DigWallType.Stone => new Color(42 + shade, 45 + shade, 52 + shade, 145),
                DigWallType.Andesite => new Color(48 + shade, 54 + shade, 52 + shade, 145),
                DigWallType.Diorite => new Color(68 + shade, 68 + shade, 65 + shade, 145),
                DigWallType.Granite => new Color(62 + shade, 46 + shade, 42 + shade, 145),
                DigWallType.Shop => new Color(55 + shade, 42 + shade, 34 + shade, 170),
                _ => Color.Transparent
            };

            if ((noise % 19) == 0)
                color = Lighten(color, 10);
            else if ((noise % 23) == 0)
                color = Darken(color, 12);

            return color;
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
            if (_cellTextures != null)
                foreach (var texture in _cellTextures)
                    texture?.Dispose();

            if (_wallTextures != null)
                foreach (var texture in _wallTextures)
                    texture?.Dispose();

            _cellTextures = null;
            _wallTextures = null;
            _cellBuffers = null;
            _wallBuffers = null;
            _cellHashes = null;
            _wallHashes = null;
        }
    }
}
