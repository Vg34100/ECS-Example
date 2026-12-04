using ECS_Base.Mechanics.Rendering;
using System;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>Draws only the modal backdrop; gameplay systems never own overlay rendering.</summary>
    public class ArenaMenuScreenSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;
        private float _demoTime;
        public ArenaMenuScreenSystem(GraphicsDevice graphicsDevice)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }
        public void Draw(World world)
        {
            bool home = ArenaMetaSystem.IsHomeOpen(world);
            bool upgrade = ArenaProgressionSystem.IsUpgradeOpen(world);
            bool gameOver = ArenaRunSystem.IsGameOver(world);
            if (!home && !upgrade && !gameOver) return;
            _demoTime += 1f / 60f;
            Color fill = home ? new Color(19, 14, 28, 194) : new Color(14, 12, 21, 242);
            _spriteBatch.Begin(transformMatrix: RenderResolution.Matrix);
            var view = RenderResolution.VirtualViewport(_graphicsDevice);
            _spriteBatch.Draw(_pixel, new Rectangle(0, 0, view.X, view.Y), fill);
            if (home) DrawHomeDemo();
            _spriteBatch.End();
        }

        // Decorative only: a deterministic, non-ECS preview behind the Home menu, so the
        // title screen communicates the actual game without starting a live arcade run.
        private void DrawHomeDemo()
        {
            float t = _demoTime;
            Vector2 player = new Vector2(640f + MathF.Cos(t * .62f) * 150f, 380f + MathF.Sin(t * .83f) * 84f);
            for (int beam = 0; beam < 7; beam++)
            {
                float phase = t * 1.6f + beam * .9f;
                Vector2 start = player + new Vector2(MathF.Cos(phase), MathF.Sin(phase)) * 14f;
                Vector2 end = start + new Vector2(MathF.Cos(phase), MathF.Sin(phase)) * (90f + (beam % 3) * 35f);
                DrawLine(start, end, new Color(151, 224, 255, 92), 2);
            }
            for (int i = 0; i < 12; i++)
            {
                float angle = i * MathF.Tau / 12f + t * (.18f + (i % 2) * .08f);
                float radius = 175f + (i % 4) * 48f + MathF.Sin(t * 1.4f + i) * 18f;
                Vector2 enemy = player + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                int size = 13 + i % 3 * 6;
                Color tint = i % 3 == 0 ? new Color(238, 103, 119, 155) : i % 3 == 1 ? new Color(113, 220, 246, 150) : new Color(236, 184, 91, 148);
                _spriteBatch.Draw(_pixel, new Rectangle((int)enemy.X - size / 2, (int)enemy.Y - size / 2, size, size), tint);
            }
            _spriteBatch.Draw(_pixel, new Rectangle((int)player.X - 14, (int)player.Y - 14, 28, 28), new Color(244, 247, 251, 225));
            _spriteBatch.Draw(_pixel, new Rectangle((int)player.X - 12, (int)player.Y - 12, 24, 24), new Color(14, 12, 23, 235));
            _spriteBatch.Draw(_pixel, new Rectangle((int)player.X - 8, (int)player.Y - 8, 16, 16), new Color(244, 247, 251, 235));
        }

        private void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            float length = delta.Length();
            if (length <= .01f) return;
            _spriteBatch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), Vector2.Zero, new Vector2(length, thickness), SpriteEffects.None, 0f);
        }
    }

    /// <summary>Projects arena state into generic text/progress UI components.</summary>
    public class ArenaHudSystem
    {
        private int _previousStyleCount;
        private float _stylePulse;
        private int _previousScore;
        private int _previousKills;
        private float _previousStyleBonus;
        private float _scorePulse;
        private float _hudTime;

        public void Update(World world)
        {
            bool frontEndOpen = ArenaMetaSystem.IsHomeOpen(world);
            bool upgradeOpen = ArenaProgressionSystem.IsUpgradeOpen(world);
            bool storyRun = ArenaStorySystem.IsInStoryRun(world);
            ArenaRunComponent run = default;
            foreach (var entity in world.Query<ArenaRunComponent>()) { run = world.GetComponent<ArenaRunComponent>(entity); break; }
            _hudTime += 1f / 60f;
            bool reducedFlashing = ArenaImpactFeedback.ReducedFlashing(world);
            foreach (var entity in world.Query<UITextComponent, ArenaHudTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                if (frontEndOpen || upgradeOpen || run.IsGameOver || storyRun) { text.Text = string.Empty; world.AddComponent(entity, text); continue; }
                ArenaExperienceComponent experience = default;
                foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>()) { experience = world.GetComponent<ArenaExperienceComponent>(player); break; }
                ArenaStyleChainComponent chain = default;
                foreach (var chainEntity in world.Query<ArenaStyleChainComponent>()) { chain = world.GetComponent<ArenaStyleChainComponent>(chainEntity); break; }
                text.Text = $"WAVE {run.Wave:00}   //   {run.ElapsedTime / 60f:00}:{run.ElapsedTime % 60f:00}";
                if (ArenaHardMode.IsActive(world)) text.Text = "HARD MODE   //   " + text.Text;
                world.AddComponent(entity, text);
            }
            ArenaStyleChainComponent currentChain = default;
            foreach (var chainEntity in world.Query<ArenaStyleChainComponent>()) { currentChain = world.GetComponent<ArenaStyleChainComponent>(chainEntity); break; }
            if (currentChain.Count > _previousStyleCount) _stylePulse = 1f;
            else _stylePulse = Math.Max(0f, _stylePulse - .075f);
            _previousStyleCount = currentChain.Count;
            // Survival time advances the score every frame. Treat only a kill or a
            // style-bonus increase as a score event, otherwise the score would twitch
            // constantly just for staying alive.
            bool meaningfulScoreEvent = run.Kills > _previousKills || currentChain.BonusScore > _previousStyleBonus + .01f;
            int scoreGain = Math.Max(0, run.Score - _previousScore);
            if (meaningfulScoreEvent)
            {
                float impulse = MathHelper.Clamp(scoreGain / 110f, .16f, 1f);
                _scorePulse = Math.Max(_scorePulse, impulse);
            }
            else _scorePulse = Math.Max(0f, _scorePulse - .07f);
            _previousScore = run.Score;
            _previousKills = run.Kills;
            _previousStyleBonus = currentChain.BonusScore;
            foreach (var entity in world.Query<UITextComponent, ArenaScoreTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                text.Text = frontEndOpen || upgradeOpen || run.IsGameOver || storyRun ? string.Empty : $"SCORE  {run.Score:N0}";
                text.Scale = 1.35f + _scorePulse * .34f;
                text.Color = _scorePulse > .02f && !reducedFlashing ? new Color(255, 242, 184) : new Color(255, 220, 133);
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaStyleTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                bool active = currentChain.Count > 0 && !frontEndOpen && !upgradeOpen && !run.IsGameOver && !storyRun;
                text.Text = active ? $"x{currentChain.Count}" : string.Empty;
                text.Scale = 1.1f + _stylePulse * .5f;
                // About to expire: the counter strobes (~4 Hz). Reduced Flashing: it just dims.
                float alpha = currentChain.Remaining < 1.05f
                    ? reducedFlashing ? 130f : 14f + 241f * MathF.Pow(.5f + .5f * MathF.Sin(_hudTime * 24f), 2.1f)
                    : 255f;
                text.Color = new Color((byte)255, (byte)178, (byte)112, (byte)alpha);
                world.AddComponent(entity, text);
            }
            ArenaExperienceComponent xp = default;
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>()) { xp = world.GetComponent<ArenaExperienceComponent>(player); break; }
            foreach (var entity in world.Query<UIProgressBarComponent, ArenaXpBarComponent>())
            { var bar = world.GetComponent<UIProgressBarComponent>(entity); bar.CurrentValue = xp.Current; bar.MaxValue = xp.Required; bar.Visible = !frontEndOpen && !upgradeOpen && !run.IsGameOver && !storyRun; world.AddComponent(entity, bar); }
            foreach (var entity in world.Query<UITextComponent, ArenaXpLabelComponent>())
            { var text = world.GetComponent<UITextComponent>(entity); text.Text = frontEndOpen || upgradeOpen || run.IsGameOver || storyRun ? string.Empty : $"LEVEL {xp.Level}   //   XP {xp.Current}/{xp.Required}"; world.AddComponent(entity, text); }
            ArenaLoadoutComponent loadout = default;
            bool hasLoadout = false;
            foreach (var player in world.Query<PlayerComponent, ArenaLoadoutComponent>()) { loadout = world.GetComponent<ArenaLoadoutComponent>(player); hasLoadout = true; break; }
            foreach (var entity in world.Query<UILoadoutDisplayComponent, ArenaLoadoutHudSlotComponent>())
            {
                var display = world.GetComponent<UILoadoutDisplayComponent>(entity);
                int slot = world.GetComponent<ArenaLoadoutHudSlotComponent>(entity).Slot;
                display.Visible = hasLoadout && !frontEndOpen && !upgradeOpen && !run.IsGameOver;
                if (slot == 0) { display.Label = ArenaLoadouts.Weapon(loadout.Primary).Name; display.Accent = ArenaLoadouts.Weapon(loadout.Primary).Color; display.Shape = WeaponShape(loadout.Primary); }
                else if (slot == 1) { display.Label = ArenaLoadouts.Weapon(loadout.Secondary).Name; display.Accent = ArenaLoadouts.Weapon(loadout.Secondary).Color; display.Shape = WeaponShape(loadout.Secondary); }
                else { display.Label = ArenaLoadouts.Ability(loadout.Ability).Name; display.Accent = AbilityColor(loadout.Ability); display.Shape = AbilityShape(loadout.Ability); }
                world.AddComponent(entity, display);
            }
            bool hasBoss = false; float bossHealth = 0f, bossMax = 1f; string bossName = string.Empty;
            bool bossInvulnerable = false;
            int liveBosses = 0; float totalHealth = 0f, totalMax = 0f;
            foreach (var boss in world.Query<ArenaBossComponent, StatsComponent>())
            {
                var bossStats = world.GetComponent<StatsComponent>(boss);
                totalMax += bossStats.MaxHealth;
                if (!bossStats.IsDead) { liveBosses++; totalHealth += Math.Max(0f, bossStats.Health); }
            }
            foreach (var boss in world.Query<ArenaBossComponent, StatsComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(boss);
                var kind = world.GetComponent<ArenaBossComponent>(boss).Kind;
                if (stats.IsDead && liveBosses > 0) continue;
                hasBoss = !stats.IsDead; bossHealth = stats.Health; bossMax = stats.MaxHealth;
                // Several bosses at once (Hard Mode Watchers) share one bar.
                if (liveBosses > 1) { bossHealth = totalHealth; bossMax = Math.Max(1f, totalMax); }
                bossInvulnerable = stats.IsInvulnerable;
                bossName = ArenaBossArchetypes.Boss(kind).Name;
                if (world.TryGetComponent<BossPresentationComponent>(boss, out var presentation) && !string.IsNullOrWhiteSpace(presentation.Name)) bossName = presentation.Name;
                if (liveBosses > 1) bossName += $" x{liveBosses}";
                break;
            }
            bool isGameOver = run.IsGameOver && !storyRun;
            foreach (var entity in world.Query<UIProgressBarComponent, ArenaBossBarComponent>())
            {
                var bar = world.GetComponent<UIProgressBarComponent>(entity);
                bar.CurrentValue = hasBoss ? bossHealth : 0;
                bar.MaxValue = hasBoss ? bossMax : 1;
                bar.ForegroundColor = bossInvulnerable ? new Color(100, 220, 245) : new Color(236, 87, 109);
                bar.BorderColor = bossInvulnerable ? new Color(180, 240, 255) : Color.Black;
                bar.Visible = hasBoss && !frontEndOpen && !upgradeOpen && !isGameOver;
                world.AddComponent(entity, bar);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaBossNameTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                if (hasBoss && bossInvulnerable)
                {
                    text.Color = new Color(160, 230, 255);
                    text.Text = $"{bossName} [INVULNERABLE]";
                }
                else
                {
                    text.Color = new Color(255, 232, 210);
                    text.Text = hasBoss && !frontEndOpen && !upgradeOpen && !isGameOver ? bossName : string.Empty;
                }
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<UIHeartsComponent>())
            { var hearts = world.GetComponent<UIHeartsComponent>(entity); hearts.Visible = !frontEndOpen && !upgradeOpen && !isGameOver; world.AddComponent(entity, hearts); }
        }

        private static UIPreviewShape WeaponShape(ArenaLoadoutWeapon weapon) => weapon switch
        {
            ArenaLoadoutWeapon.SingleShot or ArenaLoadoutWeapon.SpreadShot => UIPreviewShape.Circle,
            ArenaLoadoutWeapon.Piercer => UIPreviewShape.Triangle,
            ArenaLoadoutWeapon.MineLayer => UIPreviewShape.Octagon,
            ArenaLoadoutWeapon.Boomerang => UIPreviewShape.Pentagon,
            ArenaLoadoutWeapon.BurstShot => UIPreviewShape.TripleDot,
            ArenaLoadoutWeapon.Splitter => UIPreviewShape.Bullseye,
            _ => UIPreviewShape.Diamond
        };
        private static UIPreviewShape AbilityShape(ArenaLoadoutAbility ability) => ability switch
        { ArenaLoadoutAbility.Bomb => UIPreviewShape.Octagon, ArenaLoadoutAbility.Repulse or ArenaLoadoutAbility.BlackHole => UIPreviewShape.Circle, ArenaLoadoutAbility.TimeSlow or ArenaLoadoutAbility.Freeze => UIPreviewShape.Hexagon, _ => UIPreviewShape.Diamond };
        private static Color AbilityColor(ArenaLoadoutAbility ability) => ability switch
        { ArenaLoadoutAbility.Bomb => new Color(255, 142, 97), ArenaLoadoutAbility.TimeSlow => new Color(106, 193, 246), ArenaLoadoutAbility.BlackHole => new Color(178, 121, 235), ArenaLoadoutAbility.Repulse => new Color(255, 150, 118), _ => new Color(157, 226, 213) };
    }
}
