using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>Presentation-only transmission frame for generic campaign dialogue.</summary>
    public class ArenaStoryOverlaySystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        public ArenaStoryOverlaySystem(GraphicsDevice graphicsDevice)
        {
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Draw(World world)
        {
            bool active = false;
            foreach (var entity in world.Query<CampaignDialogueSequenceComponent>())
                if (world.GetComponent<CampaignDialogueSequenceComponent>(entity).Active) { active = true; break; }
            if (!active || !ArenaStorySystem.IsActive(world)) return;
            var panel = new Rectangle(232, 132, 816, 60);
            _spriteBatch.Begin();
            _spriteBatch.Draw(_pixel, panel, new Color(11, 20, 31, 218));
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, 5, panel.Height), new Color(126, 225, 246));
            _spriteBatch.Draw(_pixel, new Rectangle(panel.X + 14, panel.Bottom - 3, panel.Width - 28, 1), new Color(108, 172, 198, 170));
            _spriteBatch.End();
        }
    }
}
