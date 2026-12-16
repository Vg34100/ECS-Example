using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dialogue.Components;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Dialogue.Systems
{
    public class DialoguePresentationSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free its own SpriteBatch (the white pixel is shared).</summary>
        public void Dispose() => _spriteBatch?.Dispose();

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;
        private SpriteFont _font;

        public DialoguePresentationSystem(GraphicsDevice graphicsDevice, SpriteFont font = null)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
            _font = font;
        }

        public void SetFont(SpriteFont font) => _font = font;

        public void Draw(World world)
        {
            Vector2 screenSize = new Vector2(
                _graphicsDevice.Viewport.Width > 0 ? _graphicsDevice.Viewport.Width : 1280,
                _graphicsDevice.Viewport.Height > 0 ? _graphicsDevice.Viewport.Height : 720
            );

            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);

            foreach (var entity in world.Query<DialogueComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<DialogueComponent>(entity, out var dialogue))
                    continue;

                // Draw interaction prompt above NPC head if in range but inactive
                if (!dialogue.IsActive && world.TryGetComponent<PositionComponent>(entity, out var pos))
                {
                    Rectangle promptBox = new Rectangle((int)pos.Value.X - 16, (int)pos.Value.Y - 45, 32, 22);
                    _spriteBatch.Draw(_pixel, promptBox, new Color(20, 24, 35, 220));
                    DrawOutline(promptBox, new Color(80, 220, 245), 2);

                    if (_font != null)
                    {
                        _spriteBatch.DrawString(_font, "[E]", new Vector2(promptBox.X + 6, promptBox.Y + 2), Color.Yellow, 0f, Vector2.Zero, 0.7f, SpriteEffects.None, 0f);
                    }
                }

                // Draw active dialogue box overlay
                if (dialogue.IsActive)
                {
                    int boxWidth = (int)(screenSize.X * 0.7f);
                    int boxHeight = 120;
                    int boxX = (int)((screenSize.X - boxWidth) * 0.5f);
                    int boxY = (int)(screenSize.Y - boxHeight - 30);

                    Rectangle dialogueRect = new Rectangle(boxX, boxY, boxWidth, boxHeight);

                    _spriteBatch.Draw(_pixel, dialogueRect, new Color(15, 18, 28, 235));
                    DrawOutline(dialogueRect, new Color(110, 215, 255), 3);

                    Rectangle headerLine = new Rectangle(boxX + 10, boxY + 34, boxWidth - 20, 2);
                    _spriteBatch.Draw(_pixel, headerLine, new Color(80, 160, 220));

                    if (_font != null)
                    {
                        _spriteBatch.DrawString(_font, dialogue.SpeakerName.ToUpper(), new Vector2(boxX + 16, boxY + 8), new Color(255, 210, 90), 0f, Vector2.Zero, 0.9f, SpriteEffects.None, 0f);
                        _spriteBatch.DrawString(_font, dialogue.CurrentText, new Vector2(boxX + 20, boxY + 44), Color.White, 0f, Vector2.Zero, 0.85f, SpriteEffects.None, 0f);

                        string prompt = dialogue.HasNextPage ? "Press [E] Next >" : "Press [E] Close";
                        Vector2 promptSize = _font.MeasureString(prompt) * 0.7f;
                        _spriteBatch.DrawString(_font, prompt, new Vector2(boxX + boxWidth - promptSize.X - 16, boxY + boxHeight - promptSize.Y - 8), new Color(160, 190, 220), 0f, Vector2.Zero, 0.7f, SpriteEffects.None, 0f);
                    }
                }
            }

            _spriteBatch.End();
        }

        private void DrawOutline(Rectangle rect, Color color, int thickness)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
            _spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
            _spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
            _spriteBatch.Draw(_pixel, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
        }
    }
}
