using System;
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
        private Texture2D _terrainTexture;
        private Color[] _colorBuffer;

        public DigTerrainRenderSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _cameraSystem = cameraSystem;
        }

        public void Draw(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            EnsureTexture(worldEntity, ref digWorld, world);

            var viewMatrix = _cameraSystem.GetViewMatrix(world);
            _spriteBatch.Begin(transformMatrix: viewMatrix, samplerState: SamplerState.PointClamp);
            _spriteBatch.Draw(_terrainTexture, Vector2.Zero, Color.White);
            _spriteBatch.End();
        }

        public void Update(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            EnsureTexture(worldEntity, ref digWorld, world);
        }

        private void EnsureTexture(Entity worldEntity, ref DigWorldComponent digWorld, World world)
        {
            if (_terrainTexture == null || _terrainTexture.Width != digWorld.Width || _terrainTexture.Height != digWorld.Height)
            {
                _terrainTexture?.Dispose();
                _terrainTexture = new Texture2D(_spriteBatch.GraphicsDevice, digWorld.Width, digWorld.Height);
                _colorBuffer = new Color[digWorld.Width * digWorld.Height];
                digWorld.TextureDirty = true;
                digWorld.HasDirtyBounds = true;
                digWorld.DirtyMinX = 0;
                digWorld.DirtyMinY = 0;
                digWorld.DirtyMaxX = digWorld.Width - 1;
                digWorld.DirtyMaxY = digWorld.Height - 1;
            }

            if (!digWorld.TextureDirty)
                return;

            for (int i = 0; i < digWorld.Cells.Length; i++)
            {
                _colorBuffer[i] = ((DigCellType)digWorld.Cells[i]) switch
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

            if (digWorld.HasDirtyBounds)
            {
                int minX = Math.Clamp(digWorld.DirtyMinX, 0, digWorld.Width - 1);
                int minY = Math.Clamp(digWorld.DirtyMinY, 0, digWorld.Height - 1);
                int maxX = Math.Clamp(digWorld.DirtyMaxX, 0, digWorld.Width - 1);
                int maxY = Math.Clamp(digWorld.DirtyMaxY, 0, digWorld.Height - 1);
                int rectWidth = Math.Max(1, maxX - minX + 1);
                int rectHeight = Math.Max(1, maxY - minY + 1);

                if ((rectWidth * rectHeight) < (digWorld.Width * digWorld.Height / 4))
                {
                    var dirtyData = new Color[rectWidth * rectHeight];
                    int offset = 0;
                    for (int y = 0; y < rectHeight; y++)
                    {
                        int sourceIndex = ((minY + y) * digWorld.Width) + minX;
                        Array.Copy(_colorBuffer, sourceIndex, dirtyData, offset, rectWidth);
                        offset += rectWidth;
                    }

                    _terrainTexture.SetData(0, new Rectangle(minX, minY, rectWidth, rectHeight), dirtyData, 0, dirtyData.Length);
                }
                else
                {
                    _terrainTexture.SetData(_colorBuffer);
                }
            }
            else
            {
                _terrainTexture.SetData(_colorBuffer);
            }

            digWorld.TextureDirty = false;
            digWorld.ClearDirtyBounds();
            world.AddComponent(worldEntity, digWorld);
        }
    }
}
