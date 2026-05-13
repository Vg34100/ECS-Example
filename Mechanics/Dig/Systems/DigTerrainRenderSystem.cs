using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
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

        public DigTerrainRenderSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _cameraSystem = cameraSystem;
        }

        public void Draw(World world)
        {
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
                    var texture = _chunkTextures[index];
                    if (texture == null)
                        continue;

                    _spriteBatch.Draw(texture, new Vector2(chunkX * DigWorldComponent.ChunkSize, chunkY * DigWorldComponent.ChunkSize), Color.White);
                }
            }
            _spriteBatch.End();
        }

        public void Update(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            EnsureTextures(worldEntity, ref digWorld, world);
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
                    buffer[write++] = GetCellColor((DigCellType)digWorld.Cells[row + startX + x]);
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

        private static Color GetCellColor(DigCellType cell)
        {
            return cell switch
            {
                DigCellType.Empty => Color.Transparent,
                DigCellType.Dirt => new Color(109, 72, 42),
                DigCellType.Rock => new Color(78, 80, 88),
                DigCellType.Gold => new Color(220, 182, 48),
                DigCellType.Iron => new Color(150, 110, 80),
                DigCellType.Bedrock => new Color(30, 30, 38),
                _ => Color.Magenta
            };
        }

        private void DisposeTextures()
        {
            if (_chunkTextures == null)
                return;

            foreach (var texture in _chunkTextures)
                texture?.Dispose();
        }
    }
}
