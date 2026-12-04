using System.Linq;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.UI.Systems;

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
            _spriteBatch.Begin(transformMatrix: RenderResolution.Matrix);
            foreach (var storyEntity in world.Query<ArenaStoryComponent>())
            {
                var story = world.GetComponent<ArenaStoryComponent>(storyEntity);
                if (story.TitleCardRemaining <= 0f) continue;
                float alpha = MathHelper.Clamp(story.TitleCardRemaining / .4f, 0f, 1f);
                var title = new Rectangle(365, 186, 550, 132);
                Anchor(title.Center.ToVector2());
                _spriteBatch.Draw(_pixel, title, new Color((byte)10, (byte)16, (byte)27, (byte)(220f * alpha)));
                _spriteBatch.Draw(_pixel, new Rectangle(title.X, title.Bottom - 2, title.Width, 2), new Color((byte)255, (byte)214, (byte)114, (byte)(220f * alpha)));
                foreach (var player in world.Query<PlayerComponent, ArenaLoadoutComponent>())
                {
                    var kit = world.GetComponent<ArenaLoadoutComponent>(player);
                    DrawKitGlyph(new Vector2(title.X + 232, title.Bottom - 23), ArenaLoadouts.Weapon(kit.Primary).Color, 0, alpha);
                    DrawKitGlyph(new Vector2(title.X + 275, title.Bottom - 23), ArenaLoadouts.Weapon(kit.Secondary).Color, 1, alpha);
                    DrawKitGlyph(new Vector2(title.X + 318, title.Bottom - 23), AbilityColor(kit.Ability), 2, alpha);
                    break;
                }
            }
            if (active)
            {
                var panel = new Rectangle(232, 595, 816, 62);
                Anchor(panel.Center.ToVector2());
                _spriteBatch.Draw(_pixel, panel, new Color(11, 20, 31, 218));
                // The frame takes the colour of whoever is speaking (NOVA cyan, THE CHORUS magenta, ECHO amber).
                Color voice = ArenaStorySystem.CurrentSpeakerColor;
                _spriteBatch.Draw(_pixel, new Rectangle(panel.X, panel.Y, 5, panel.Height), voice);
                _spriteBatch.Draw(_pixel, new Rectangle(panel.X + 14, panel.Bottom - 3, panel.Width - 28, 1), new Color(voice.R, voice.G, voice.B, (byte)170));
                DrawPortrait(new Vector2(panel.X + 27, panel.Center.Y), voice, false);
                if (ArenaStorySystem.CurrentMission(world)?.Boss != null) DrawPortrait(new Vector2(panel.Right - 27, panel.Center.Y), new Color(220, 72, 92), true);
            }
            // One integrity bar per relay (LAST RELAY has three side by side; a locked relay's bar turns gold).
            var relays = world.Query<ArenaStoryRelayComponent>().ToList();
            for (int r = 0; r < relays.Count; r++)
            {
                var relay = relays[r];
                float integrity = MathHelper.Clamp(world.GetComponent<ArenaStoryRelayComponent>(relay).Integrity / 100f, 0f, 1f);
                int width = (500 - (relays.Count - 1) * 12) / relays.Count;
                var frame = new Rectangle(390 + r * (width + 12), 82, width, 14);
                bool locked = world.TryGetComponent<ECS_Base.Mechanics.VectorArena.Story.Components.UplinkZoneComponent>(relay, out var relayZone) && relayZone.IsCaptured;
                Anchor(frame.Center.ToVector2());
                _spriteBatch.Draw(_pixel, new Rectangle(frame.X - 2, frame.Y - 2, frame.Width + 4, frame.Height + 4), new Color(5, 12, 19, 240));
                _spriteBatch.Draw(_pixel, frame, new Color(21, 53, 61, 235));
                _spriteBatch.Draw(_pixel, new Rectangle(frame.X + 2, frame.Y + 2, (int)((frame.Width - 4) * integrity), frame.Height - 4), locked ? new Color(255, 225, 120) : integrity > .5f ? new Color(101, 226, 238) : new Color(255, 169, 105));
            }
            foreach (var storyEntity in world.Query<ArenaStoryComponent>())
            {
                var story = world.GetComponent<ArenaStoryComponent>(storyEntity);
                if (story.Active)
                {
                    // Boss shield pylons (node kind 3): one pip each.
                    int livingPylons = 0, totalPylons = 0;
                    foreach (var n in world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>())
                    {
                        if (world.GetComponent<ArenaStoryDestructibleNodeComponent>(n).NodeKind != 3) continue;
                        totalPylons++;
                        if (!world.GetComponent<StatsComponent>(n).IsDead && world.GetComponent<StatsComponent>(n).Health > 0f) livingPylons++;
                    }
                    if (livingPylons > 0)
                    {
                        Anchor(new Vector2(620, 45));
                        for (int p = 0; p < totalPylons; p++)
                        {
                            int pipX = 620 - (totalPylons - 1) * 40 + p * 80;
                            bool pylonActive = p < livingPylons;
                            Color pipColor = pylonActive ? new Color(117, 225, 244) : new Color(50, 65, 75);
                            _spriteBatch.Draw(_pixel, new Rectangle(pipX - 22, 40, 44, 10), new Color(10, 16, 24, 220));
                            _spriteBatch.Draw(_pixel, new Rectangle(pipX - 20, 42, 40, 6), pipColor);
                        }
                    }
                }
            }
            _spriteBatch.End();
        }

        /// <summary>UI scale: draw the next HUD group scaled about its screen edge (same rule as the shared HUD).</summary>
        private void Anchor(Vector2 reference)
        {
            if (!UIScaling.IsActive) return;
            _spriteBatch.End();
            _spriteBatch.Begin(transformMatrix: UIScaling.HudMatrix(reference) * RenderResolution.Matrix);
        }

        private void DrawKitGlyph(Vector2 center, Color color, int glyph, float alpha)
        {
            Color tint = new Color(color.R, color.G, color.B, (byte)(235f * alpha));
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - 15, (int)center.Y - 15, 30, 30), null, new Color((byte)3, (byte)8, (byte)14, (byte)(230f * alpha)), 0f, new Vector2(.5f), SpriteEffects.None, 0f);
            float rotation = glyph == 0 ? MathHelper.PiOver4 : glyph == 1 ? 0f : MathHelper.PiOver4 * 2f;
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - 8, (int)center.Y - 8, 16, 16), null, tint, rotation, new Vector2(.5f), SpriteEffects.None, 0f);
        }

        private void DrawPortrait(Vector2 center, Color color, bool watcher)
        {
            Color shadow = new Color((byte)4, (byte)8, (byte)14, (byte)255);
            int size = watcher ? 24 : 20;
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - size / 2 + 2, (int)center.Y - size / 2 + 2, size, size), null, shadow, MathHelper.PiOver4, new Vector2(.5f), SpriteEffects.None, 0f);
            _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - size / 2, (int)center.Y - size / 2, size, size), null, color, MathHelper.PiOver4, new Vector2(.5f), SpriteEffects.None, 0f);
            if (watcher)
                _spriteBatch.Draw(_pixel, new Rectangle((int)center.X - 4, (int)center.Y - 4, 8, 8), null, Color.Black, 0f, new Vector2(.5f), SpriteEffects.None, 0f);
        }

        private static Color AbilityColor(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => new Color(220, 76, 84),
            ArenaLoadoutAbility.Shield => new Color(104, 219, 226),
            ArenaLoadoutAbility.BlackHole => new Color(132, 92, 222),
            ArenaLoadoutAbility.Freeze or ArenaLoadoutAbility.TimeSlow => new Color(105, 197, 245),
            _ => new Color(255, 204, 105)
        };
    }
}
