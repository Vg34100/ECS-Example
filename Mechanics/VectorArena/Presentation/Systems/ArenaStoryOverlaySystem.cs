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
            if (!ArenaStorySystem.IsActive(world)) return;
            _spriteBatch.Begin();
            foreach (var storyEntity in world.Query<ArenaStoryComponent>())
            {
                var story = world.GetComponent<ArenaStoryComponent>(storyEntity);
                if (story.TitleCardRemaining <= 0f) continue;
                float alpha = MathHelper.Clamp(story.TitleCardRemaining / .4f, 0f, 1f);
                var title = new Rectangle(365, 215, 550, 72);
                _spriteBatch.Draw(_pixel, title, new Color((byte)10, (byte)16, (byte)27, (byte)(220f * alpha)));
                _spriteBatch.Draw(_pixel, new Rectangle(title.X, title.Bottom - 2, title.Width, 2), new Color((byte)255, (byte)214, (byte)114, (byte)(220f * alpha)));
            }
            if (active)
            {
                var panel = new Rectangle(232, 132, 816, 60);
                _spriteBatch.Draw(_pixel, panel, new Color(11, 20, 31, 218));
                _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, 5, panel.Height), new Color(126, 225, 246));
                _spriteBatch.Draw(_pixel, new Rectangle(panel.X + 14, panel.Bottom - 3, panel.Width - 28, 1), new Color(108, 172, 198, 170));
            }
            foreach (var relay in world.Query<ArenaStoryRelayComponent>())
            {
                float integrity = MathHelper.Clamp(world.GetComponent<ArenaStoryRelayComponent>(relay).Integrity / 100f, 0f, 1f);
                var frame = new Rectangle(390, 82, 500, 14);
                _spriteBatch.Draw(_pixel, new Rectangle(frame.X - 2, frame.Y - 2, frame.Width + 4, frame.Height + 4), new Color(5, 12, 19, 240));
                _spriteBatch.Draw(_pixel, frame, new Color(21, 53, 61, 235));
                _spriteBatch.Draw(_pixel, new Rectangle(frame.X + 2, frame.Y + 2, (int)((frame.Width - 4) * integrity), frame.Height - 4), integrity > .5f ? new Color(101, 226, 238) : new Color(255, 169, 105));
            }
            _spriteBatch.End();
        }
    }
}
