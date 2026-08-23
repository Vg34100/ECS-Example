using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Systems;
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
            Color fill = home ? new Color(19, 14, 28, 255) : new Color(14, 12, 21, 242);
            _spriteBatch.Begin();
            _spriteBatch.Draw(_pixel, new Rectangle(0, 0, _graphicsDevice.Viewport.Width, _graphicsDevice.Viewport.Height), fill);
            _spriteBatch.End();
        }
    }

    /// <summary>Projects arena state into generic text/progress UI components.</summary>
    public class ArenaHudSystem
    {
        public void Update(World world)
        {
            bool frontEndOpen = ArenaMetaSystem.IsHomeOpen(world);
            bool upgradeOpen = ArenaProgressionSystem.IsUpgradeOpen(world);
            ArenaRunComponent run = default;
            foreach (var entity in world.Query<ArenaRunComponent>()) { run = world.GetComponent<ArenaRunComponent>(entity); break; }
            foreach (var entity in world.Query<UITextComponent, ArenaHudTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                if (frontEndOpen || upgradeOpen) { text.Text = string.Empty; world.AddComponent(entity, text); continue; }
                ArenaWeaponComponent weapon = default;
                foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent>()) { weapon = world.GetComponent<ArenaWeaponComponent>(player); break; }
                string readiness = $"RT PRIMARY   LT RAY {(weapon.SecondaryCooldown <= 0f ? "READY" : weapon.SecondaryCooldown.ToString("0.0"))}   LB BOMB {(weapon.AbilityCooldown <= 0f ? "READY" : weapon.AbilityCooldown.ToString("0.0"))}";
                ArenaExperienceComponent experience = default;
                foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>()) { experience = world.GetComponent<ArenaExperienceComponent>(player); break; }
                ArenaStyleChainComponent chain = default;
                foreach (var chainEntity in world.Query<ArenaStyleChainComponent>()) { chain = world.GetComponent<ArenaStyleChainComponent>(chainEntity); break; }
                string boss = string.Empty;
                foreach (var bossEntity in world.Query<ArenaBossComponent, StatsComponent>())
                {
                    var bossComponent = world.GetComponent<ArenaBossComponent>(bossEntity);
                    var bossStats = world.GetComponent<StatsComponent>(bossEntity);
                    boss = $"\nBOSS {bossComponent.Kind.ToString().ToUpper()}  HP {Math.Max(0, bossStats.Health):0}/{bossStats.MaxHealth:0}";
                    break;
                }
                string style = chain.Count > 0 ? $"  STYLE x{chain.Count} {chain.Remaining:0.0}s" : string.Empty;
                text.Text = run.IsGameOver ? $"RUN OVER  SCORE {run.Score}\nWAVE {run.Wave}  {run.Kills} KILLS  {run.ElapsedTime:0.0}s\nPEAK STYLE x{chain.Peak}  R / START TO RESTART" : $"ARENA: {run.Score}{style}\nWAVE {run.Wave}  KILLS {run.Kills}   TIME {run.ElapsedTime:0.0}\nXP {experience.Current}/{experience.Required}  LEVEL {experience.Level}\n{readiness}{boss}";
                world.AddComponent(entity, text);
            }
            ArenaExperienceComponent xp = default;
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>()) { xp = world.GetComponent<ArenaExperienceComponent>(player); break; }
            foreach (var entity in world.Query<UIProgressBarComponent, ArenaXpBarComponent>())
            { var bar = world.GetComponent<UIProgressBarComponent>(entity); bar.CurrentValue = xp.Current; bar.MaxValue = xp.Required; bar.Visible = !frontEndOpen; world.AddComponent(entity, bar); }
            bool hasBoss = false; float bossHealth = 0f, bossMax = 1f; string bossName = string.Empty;
            foreach (var boss in world.Query<ArenaBossComponent, StatsComponent>()) { var stats = world.GetComponent<StatsComponent>(boss); var kind = world.GetComponent<ArenaBossComponent>(boss).Kind; hasBoss = !stats.IsDead; bossHealth = stats.Health; bossMax = stats.MaxHealth; bossName = kind == ArenaBossKind.Eye ? "THE WATCHER" : kind == ArenaBossKind.Worm ? "THE DIVIDER" : "THE FALSE MIND"; break; }
            foreach (var entity in world.Query<UIProgressBarComponent, ArenaBossBarComponent>())
            { var bar = world.GetComponent<UIProgressBarComponent>(entity); bar.CurrentValue = hasBoss ? bossHealth : 0; bar.MaxValue = hasBoss ? bossMax : 1; bar.Visible = hasBoss && !frontEndOpen; world.AddComponent(entity, bar); }
            foreach (var entity in world.Query<UITextComponent, ArenaBossNameTextComponent>())
            { var text = world.GetComponent<UITextComponent>(entity); text.Text = hasBoss ? bossName : string.Empty; world.AddComponent(entity, text); }
        }
    }
}
