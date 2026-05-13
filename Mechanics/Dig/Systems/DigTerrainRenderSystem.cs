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

            _terrainTexture.SetData(_colorBuffer);
            digWorld.TextureDirty = false;
            world.AddComponent(worldEntity, digWorld);
        }
    }
}
