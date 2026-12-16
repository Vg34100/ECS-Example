using System;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.GameConfigs.Prototypes;

namespace ECS_Base.Mechanics.Hike.Presentation
{
    public class HikeMenuSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _spriteBatch?.Dispose();
            _roundedSquareMask?.Dispose();
            _diamondMask?.Dispose();
        }

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly Texture2D _roundedSquareMask;
        private readonly Texture2D _diamondMask;
        private readonly GraphicsDevice _graphicsDevice;
        private SpriteFont _font;

        private KeyboardState _previousKeyboard;
        private float _animTimer = 0f;

        private readonly string[] _menuOptions = new[]
        {
            "1. HIKE TEST & DEBUG GYM (25 Features Sector Map)",
            "2. UPWELL MODE (Upwards Downwell Vertical Shaft)",
            "3. SILKSONG ADVENTURE MODE (Metroidvania Exploration)"
        };

        public HikeMenuSystem(GraphicsDevice graphicsDevice, SpriteFont font = null)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);

            _roundedSquareMask = CreateRoundedSquareMask(graphicsDevice, 128, 0.25f);
            _diamondMask = CreateDiamondMask(graphicsDevice, 128);
            _font = font;
        }

        public void SetFont(SpriteFont font) => _font = font;

        public void Update(World world, float deltaTime)
        {
            if (HikeGameState.CurrentMode != HikeGameMode.MainMenu)
                return;

            _animTimer += deltaTime;
            var keyboard = InputDevices.Keyboard();

            bool upPressed = (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up)) &&
                            !(_previousKeyboard.IsKeyDown(Keys.W) || _previousKeyboard.IsKeyDown(Keys.Up));
            bool downPressed = (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) &&
                              !(_previousKeyboard.IsKeyDown(Keys.S) || _previousKeyboard.IsKeyDown(Keys.Down));
            bool selectPressed = (keyboard.IsKeyDown(Keys.Enter) || keyboard.IsKeyDown(Keys.Space)) &&
                                !(_previousKeyboard.IsKeyDown(Keys.Enter) || _previousKeyboard.IsKeyDown(Keys.Space));

            if (upPressed)
            {
                HikeGameState.SelectedMenuIndex = (HikeGameState.SelectedMenuIndex - 1 + _menuOptions.Length) % _menuOptions.Length;
            }
            else if (downPressed)
            {
                HikeGameState.SelectedMenuIndex = (HikeGameState.SelectedMenuIndex + 1) % _menuOptions.Length;
            }

            if (selectPressed)
            {
                switch (HikeGameState.SelectedMenuIndex)
                {
                    case 0:
                        HikeGameState.CurrentMode = HikeGameMode.HikeTestGym;
                        HikeConfig.LoadTestGymWorld(world);
                        break;
                    case 1:
                        HikeGameState.CurrentMode = HikeGameMode.UpwellMode;
                        HikeConfig.LoadTestGymWorld(world);
                        break;
                    case 2:
                        HikeGameState.CurrentMode = HikeGameMode.SilksongAdventureMode;
                        HikeConfig.LoadTestGymWorld(world);
                        break;
                }
            }

            _previousKeyboard = keyboard;
        }

        public void Draw()
        {
            if (HikeGameState.CurrentMode != HikeGameMode.MainMenu)
                return;

            Vector2 screenSize = new Vector2(
                _graphicsDevice.Viewport.Width > 0 ? _graphicsDevice.Viewport.Width : 1280,
                _graphicsDevice.Viewport.Height > 0 ? _graphicsDevice.Viewport.Height : 720
            );

            _spriteBatch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp);

            // Clean Vector Arena Dark Standalone Menu Screen
            _spriteBatch.Draw(_pixel, new Rectangle(0, 0, (int)screenSize.X, (int)screenSize.Y), new Color(15, 20, 32));

            Rectangle titlePanel = new Rectangle((int)(screenSize.X / 2f - 360), 60, 720, 110);
            _spriteBatch.Draw(_roundedSquareMask, titlePanel, new Color(25, 38, 60, 230));

            if (_font != null)
            {
                string title = "VECTOR HIKE PLATFORMER ENGINE";
                string sub = "Select a Game Mode to Launch:";
                Vector2 tSize = _font.MeasureString(title);
                Vector2 sSize = _font.MeasureString(sub) * 0.70f;

                _spriteBatch.DrawString(_font, title, new Vector2(screenSize.X / 2f - tSize.X / 2f, 80), new Color(255, 215, 0));
                _spriteBatch.DrawString(_font, sub, new Vector2(screenSize.X / 2f - sSize.X / 2f, 125), new Color(180, 220, 255), 0f, Vector2.Zero, 0.70f, SpriteEffects.None, 0f);
            }

            int startY = 220;
            int buttonW = 680;
            int buttonH = 68;
            int spacing = 24;

            for (int i = 0; i < _menuOptions.Length; i++)
            {
                bool isSelected = i == HikeGameState.SelectedMenuIndex;
                Rectangle bRect = new Rectangle((int)(screenSize.X / 2f - buttonW / 2f), startY + i * (buttonH + spacing), buttonW, buttonH);

                Color bgColor = isSelected ? new Color(55, 140, 240, 240) : new Color(30, 42, 65, 200);
                Color textColor = isSelected ? Color.White : new Color(170, 195, 225);

                _spriteBatch.Draw(_roundedSquareMask, bRect, bgColor);

                if (isSelected)
                {
                    float pulse = (MathF.Sin(_animTimer * 10f) + 1f) * 0.5f;
                    int dSize = (int)(20 + pulse * 6);
                    _spriteBatch.Draw(_diamondMask, new Rectangle(bRect.X + 24, bRect.Y + buttonH / 2 - dSize / 2, dSize, dSize), new Color(255, 230, 80));
                }

                if (_font != null)
                {
                    _spriteBatch.DrawString(_font, _menuOptions[i], new Vector2(bRect.X + 60, bRect.Y + 20), textColor, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);
                }
            }

            if (_font != null)
            {
                string footer = "[W/S or Arrow Keys] Select Mode   |   [ENTER / SPACE] Launch Mode";
                Vector2 fSize = _font.MeasureString(footer) * 0.65f;
                _spriteBatch.DrawString(_font, footer, new Vector2(screenSize.X / 2f - fSize.X / 2f, screenSize.Y - 55), new Color(140, 170, 200), 0f, Vector2.Zero, 0.65f, SpriteEffects.None, 0f);
            }

            _spriteBatch.End();
        }

        private Texture2D CreateRoundedSquareMask(GraphicsDevice device, int size, float cornerRadiusRatio)
        {
            Texture2D tex = new Texture2D(device, size, size);
            Color[] data = new Color[size * size];

            float radius = size * cornerRadiusRatio;
            float minX = radius;
            float maxX = size - radius;
            float minY = radius;
            float maxY = size - radius;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;

                    float cx = MathHelper.Clamp(px, minX, maxX);
                    float cy = MathHelper.Clamp(py, minY, maxY);

                    float dist = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                    float alpha = MathHelper.Clamp((radius - dist) + 0.5f, 0f, 1f);

                    data[y * size + x] = Color.White * alpha;
                }
            }

            tex.SetData(data);
            return tex;
        }

        private Texture2D CreateDiamondMask(GraphicsDevice device, int size)
        {
            Texture2D tex = new Texture2D(device, size, size);
            Color[] data = new Color[size * size];

            float center = size * 0.5f;
            float radius = size * 0.45f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = MathF.Abs(x + 0.5f - center);
                    float dy = MathF.Abs(y + 0.5f - center);
                    float d = dx + dy;
                    float alpha = MathHelper.Clamp((radius - d) + 0.5f, 0f, 1f);

                    data[y * size + x] = Color.White * alpha;
                }
            }

            tex.SetData(data);
            return tex;
        }
    }
}
