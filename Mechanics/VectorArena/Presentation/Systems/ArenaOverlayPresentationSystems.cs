using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Combat.Data;
using ECS_Base.Mechanics.Rendering;
using System;
using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.UI.Systems;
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
    public class ArenaMenuScreenSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free its own GPU objects (masks and the white pixel are shared).</summary>
        public void Dispose() { _spriteBatch?.Dispose(); }

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly GraphicsDevice _graphicsDevice;
        private float _demoTime;
        public ArenaMenuScreenSystem(GraphicsDevice graphicsDevice)
        {
            _graphicsDevice = graphicsDevice;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
        }
        public void Draw(World world)
        {
            bool home = ArenaMetaSystem.IsHomeOpen(world);
            bool upgrade = ArenaProgressionSystem.IsUpgradeOpen(world);
            bool gameOver = ArenaJuice.GameOverScreen(world); // the backdrop waits out the death beat too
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
        /// <summary>HUD tag under the wave number: HARD MODE (second boss loop) and/or the VOLTAGE tier ("HARD · V3" when both show).</summary>
        internal static string ModeTag(bool hard, int tier)
        {
            if (tier <= 0) return hard ? "HARD MODE" : string.Empty;
            return hard ? $"HARD  \u00B7  {ArenaVoltage.ShortTierName(tier)}" : ArenaVoltage.TierName(tier);
        }

        /// <summary>The HUD mode tag with the run's mode in front ("BLITZ  ·  VOLTAGE 2", "DAILY PRACTICE"); ARCADE adds nothing.</summary>
        internal static string RunModeTag(World world)
        {
            string tag = ModeTag(ArenaHardMode.InHardLoop(world), ArenaVoltageRun.ActiveTier(world));
            var mode = ArenaModeRun.Current(world);
            if (mode.Mode == ArenaMode.Arcade) return tag;
            string name = ArenaModeRun.IsPractice(world) ? $"{mode.Name} PRACTICE" : mode.Name;
            return string.IsNullOrEmpty(tag) ? name : $"{name}  \u00B7  {tag}";
        }

        /// <summary>"WAVE 7", or the boss count in BOSS RUSH ("BOSS 2 / 5").</summary>
        internal static string WaveLabel(World world, in ArenaRunComponent run)
        {
            if (ArenaModeRun.Current(world).Bosses == ArenaModeBosses.Rush && ArenaModeRun.TryGet(world, out _, out var state))
                return $"BOSS {System.Math.Min(state.BossesBeaten + 1, ArenaModes.RushBosses)} / {ArenaModes.RushBosses}";
            return $"WAVE {run.Wave}";
        }

        private int _previousStyleCount;
        private float _stylePulse;
        private int _previousScore;
        private int _previousKills;
        private float _previousStyleBonus;
        private float _scorePulse;
        private float _hudTime;

        public void Update(World world)
        {
            const float frame = 1f / 60f;
            bool frontEndOpen = ArenaMetaSystem.IsHomeOpen(world);
            bool upgradeOpen = ArenaProgressionSystem.IsUpgradeOpen(world);
            bool storyRun = ArenaStorySystem.IsInStoryRun(world);
            ArenaRunComponent run = default;
            foreach (var entity in world.Query<ArenaRunComponent>()) { run = world.GetComponent<ArenaRunComponent>(entity); break; }
            _hudTime += frame;
            bool reducedFlashing = ArenaImpactFeedback.ReducedFlashing(world);
            bool arcadeHud = !(frontEndOpen || upgradeOpen || run.IsGameOver || storyRun);
            foreach (var entity in world.Query<UITextComponent, ArenaHudTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                text.Text = arcadeHud ? WaveLabel(world, run) : string.Empty;
                world.AddComponent(entity, text);
            }
            // BLITZ: the clock counts down (red for the last seconds); otherwise it is the run time.
            float? timeLeft = ArenaModeRun.TimeLeft(world);
            foreach (var entity in world.Query<UITextComponent, ArenaHudTimeTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                text.Text = arcadeHud ? FormatClock(timeLeft.HasValue ? MathF.Ceiling(timeLeft.Value) : run.ElapsedTime) : string.Empty;
                bool warning = timeLeft.HasValue && timeLeft.Value <= ArenaModes.BlitzWarningSeconds;
                text.Color = warning ? new Color(255, 110, 104) : timeLeft.HasValue ? new Color(226, 234, 246) : new Color(150, 166, 192);
                text.Scale = warning && !reducedFlashing ? .9f + .12f * MathF.Max(0f, MathF.Sin(_hudTime * 6.283f)) : timeLeft.HasValue ? 1f : .9f;
                // BLITZ time bonus: the clock flashes the bonus colour and pops (Reduced Flashing: a steady tint, no pop).
                float flash = arcadeHud ? TimeBonusFlash(world) : 0f;
                if (flash > 0f)
                {
                    text.Color = Color.Lerp(text.Color, VectorHudLayout.TimeBonusColor, reducedFlashing ? .7f : flash);
                    if (!reducedFlashing) text.Scale = 1f + .22f * flash;
                }
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaHudTimeBonusTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                var (bonusText, alpha, rise) = arcadeHud ? TimeBonusLabel(world) : (string.Empty, 0f, 0f);
                text.Text = bonusText;
                text.Color = VectorHudLayout.TimeBonusColor * alpha;
                text.Position = VectorHudLayout.TimeBonusText - new Vector2(0f, rise);
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaHudModeTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                text.Text = arcadeHud ? ArenaFinale.LoopTag(world, RunModeTag(world)) : string.Empty; // vr2-finale: "LOOP 2" once a final boss is beaten
                var runMode = ArenaModeRun.Current(world);
                text.Color = runMode.Mode == ArenaMode.Arcade ? new Color(255, 110, 104) : runMode.Accent; // HARD MODE red; a mode's own colour
                world.AddComponent(entity, text);
            }
            // End of the first boss loop: "HARD MODE · THE BOSSES RETURN", fading out over its last half second.
            foreach (var entity in world.Query<UITitleCardComponent, ArenaHardLoopBannerComponent>().ToList())
            {
                var card = world.GetComponent<UITitleCardComponent>(entity);
                card.Visible = arcadeHud && run.HardLoopBannerRemaining > 0f;
                card.Kicker = "HARD MODE";
                card.Title = "THE BOSSES RETURN";
                card.Subtitle = "Every boss now fights with its Hard Mode pattern.";
                card.Accent = new Color(255, 96, 92);
                card.Alpha = MathHelper.Clamp(run.HardLoopBannerRemaining / .5f, 0f, 1f);
                world.AddComponent(entity, card);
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
                text.Text = arcadeHud ? $"SCORE  {run.Score:N0}" : string.Empty;
                text.Scale = 1.35f + _scorePulse * .34f;
                text.Color = _scorePulse > .02f && !reducedFlashing ? new Color(255, 242, 184) : new Color(255, 220, 133);
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaStyleTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                bool active = currentChain.Count > 0 && arcadeHud;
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
            { var bar = world.GetComponent<UIProgressBarComponent>(entity); bar.CurrentValue = xp.Current; bar.MaxValue = xp.Required; bar.Visible = arcadeHud; world.AddComponent(entity, bar); }
            // Level on the left above the bar, XP on the right: two elements, not one joined line. Levels count from 1.
            foreach (var entity in world.Query<UITextComponent, ArenaXpLabelComponent>())
            { var text = world.GetComponent<UITextComponent>(entity); text.Text = arcadeHud ? $"LEVEL {xp.Level + 1}" : string.Empty; world.AddComponent(entity, text); }
            foreach (var entity in world.Query<UITextComponent, ArenaXpValueTextComponent>())
            { var text = world.GetComponent<UITextComponent>(entity); text.Text = arcadeHud ? $"XP {xp.Current} / {xp.Required}" : string.Empty; world.AddComponent(entity, text); }

            ArenaLoadoutComponent loadout = default;
            ArenaWeaponComponent weapon = default;
            ArenaDashComponent dash = default;
            bool hasLoadout = false, hasDash = false;
            ChargeBank abilityCharges = default, dashCharges = default;
            Entity playerEntity = null;
            foreach (var player in world.Query<PlayerComponent, ArenaLoadoutComponent>())
            {
                playerEntity = player;
                loadout = world.GetComponent<ArenaLoadoutComponent>(player); hasLoadout = true;
                world.TryGetComponent(player, out weapon);
                hasDash = world.TryGetComponent(player, out dash);
                if (world.TryGetComponent<AbilityChargesComponent>(player, out var abilityBank)) abilityCharges = abilityBank.Bank;
                if (world.TryGetComponent<DashModifiersComponent>(player, out var dashMods)) dashCharges = dashMods.Charges;
                break;
            }
            foreach (var entity in world.Query<UILoadoutDisplayComponent, ArenaLoadoutHudSlotComponent>())
            {
                var display = world.GetComponent<UILoadoutDisplayComponent>(entity);
                int slot = world.GetComponent<ArenaLoadoutHudSlotComponent>(entity).Slot;
                display.Visible = hasLoadout && !frontEndOpen && !upgradeOpen && !run.IsGameOver && (slot != 3 || hasDash);
                display.CalmPulse = reducedFlashing;
                ApplySlot(ref display, slot, loadout, weapon, dash, frame, InputDeviceTracker.Current, abilityCharges, dashCharges);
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
                break;
            }
            bool isGameOver = run.IsGameOver && !storyRun;
            bool bossShown = hasBoss && !frontEndOpen && !upgradeOpen && !isGameOver;
            var header = BossHeader(bossName, bossInvulnerable, liveBosses);
            foreach (var entity in world.Query<UIProgressBarComponent, ArenaBossBarComponent>())
            {
                var bar = world.GetComponent<UIProgressBarComponent>(entity);
                bar.CurrentValue = hasBoss ? bossHealth : 0;
                bar.MaxValue = hasBoss ? bossMax : 1;
                bar.ForegroundColor = bossInvulnerable ? new Color(100, 220, 245) : new Color(236, 87, 109);
                bar.BorderColor = bossInvulnerable ? new Color(180, 240, 255) : Color.Black;
                bar.Visible = bossShown;
                world.AddComponent(entity, bar);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaBossNameTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                text.Color = bossInvulnerable ? new Color(160, 230, 255) : new Color(255, 232, 210);
                text.Text = bossShown ? header.Name : string.Empty;
                world.AddComponent(entity, text);
            }
            // The mode tag (HARD MODE / VOLTAGE) sits where the boss name goes: while a boss is up it joins the boss tag line.
            string modeTag = bossShown && !storyRun ? ArenaFinale.BossTag(world, RunModeTag(world)) : string.Empty; // vr2-finale: FINAL FIGHT
            foreach (var entity in world.Query<UITextComponent, ArenaBossTagTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                text.Color = bossInvulnerable ? new Color(140, 214, 240) : new Color(176, 160, 172);
                text.Text = bossShown ? BossTagLine(modeTag, header.Tag) : string.Empty;
                world.AddComponent(entity, text);
            }
            if (bossShown)
                foreach (var entity in world.Query<UITextComponent, ArenaHudModeTextComponent>())
                {
                    var text = world.GetComponent<UITextComponent>(entity);
                    text.Text = string.Empty;
                    world.AddComponent(entity, text);
                }
            foreach (var entity in world.Query<UIHeartsComponent>())
            { var hearts = world.GetComponent<UIHeartsComponent>(entity); hearts.Visible = !frontEndOpen && !upgradeOpen && !isGameOver; world.AddComponent(entity, hearts); }

            // HULL CRITICAL beside the health readout (or over its empty pips) at one heart or less (pulses; steady with Reduced Flashing).
            bool critical = false; float maxHealth = 0f;
            if (playerEntity != null && world.TryGetComponent<StatsComponent>(playerEntity, out var playerStats))
            {
                maxHealth = playerStats.MaxHealth;
                critical = IsCriticalHealth(playerStats.Health, playerStats.MaxHealth) && !playerStats.IsDead;
            }
            foreach (var entity in world.Query<UIAlertTagComponent, ArenaLowHealthAlertComponent>())
            {
                var tag = world.GetComponent<UIAlertTagComponent>(entity);
                tag.Visible = critical && !frontEndOpen && !upgradeOpen && !isGameOver;
                tag.Calm = reducedFlashing;
                tag.Intensity = .55f + .45f * MathF.Sin(_hudTime * 7f);
                tag.Position = VectorHudLayout.HealthAlert(maxHealth);
                world.AddComponent(entity, tag);
            }
        }

        /// <summary>One frame of a loadout card: names, the key for the device in use, and the recharge readout.</summary>
        internal static void ApplySlot(ref UILoadoutDisplayComponent display, int slot, ArenaLoadoutComponent loadout, ArenaWeaponComponent weapon, ArenaDashComponent dash, float deltaTime, InputDeviceKind device,
            ChargeBank abilityCharges = default, ChargeBank dashCharges = default)
        {
            display.Charges = 0; display.ChargesMax = 0; display.ChargeBonus = false;
            switch (slot)
            {
                case 0:
                    display.Label = ArenaLoadouts.Weapon(loadout.Primary).Name; display.Accent = ArenaLoadouts.Weapon(loadout.Primary).Color; display.Shape = WeaponShape(loadout.Primary);
                    display.Hint = "PRIMARY"; display.KeyLabel = VectorPrompts.Label(VectorControls.Fire, device);
                    display.ShowFillAbove = float.MaxValue; // held fire: a per-shot veil would only flicker
                    UICooldownReadout.Feed(ref display, weapon.FireCooldown, deltaTime, pulseAbove: 1f);
                    break;
                case 1:
                    display.Label = ArenaLoadouts.Weapon(loadout.Secondary).Name; display.Accent = ArenaLoadouts.Weapon(loadout.Secondary).Color; display.Shape = WeaponShape(loadout.Secondary);
                    display.Hint = "SECONDARY"; display.KeyLabel = VectorPrompts.Label(VectorControls.Secondary, device);
                    display.ShowFillAbove = .6f;
                    UICooldownReadout.Feed(ref display, weapon.SecondaryCooldown, deltaTime, pulseAbove: 1f);
                    break;
                case 3:
                    display.Label = "DASH"; display.Accent = new Color(157, 226, 213); display.Shape = UIPreviewShape.Chevron;
                    display.Hint = "DASH"; display.KeyLabel = VectorPrompts.Label(VectorControls.Dash, device);
                    display.ShowFillAbove = .2f;
                    // DASH CHARGE: the card waits only when no dash is stored; pips show how many are ready.
                    UICooldownReadout.Feed(ref display, ChargeBank.WaitFor(dash.Cooldown, dashCharges), deltaTime, pulseAbove: 99f); // fill only: dash comes back too often to pulse
                    if (dashCharges.Extra > 0) { display.ChargesMax = dashCharges.Max; display.Charges = dashCharges.Ready(dash.Cooldown <= 0f) - (dashCharges.Bonus ? 1 : 0); }
                    break;
                default:
                    display.Label = ArenaLoadouts.Ability(loadout.Ability).Name; display.Accent = AbilityColor(loadout.Ability); display.Shape = AbilityShape(loadout.Ability);
                    display.Hint = "ABILITY"; display.KeyLabel = VectorPrompts.Label(VectorControls.Ability, device);
                    // SECOND CHARGE / ABILITY OVERFLOW: the card waits only when no charge is left; pips show the charges.
                    UICooldownReadout.Feed(ref display, ChargeBank.WaitFor(weapon.AbilityCooldown, abilityCharges), deltaTime, pulseAbove: .5f);
                    if (abilityCharges.IsActive)
                    {
                        display.ChargesMax = abilityCharges.Max;
                        display.Charges = abilityCharges.Ready(weapon.AbilityCooldown <= 0f) - (abilityCharges.Bonus ? 1 : 0);
                        display.ChargeBonus = abilityCharges.Bonus;
                    }
                    break;
            }
        }

        /// <summary>One heart (2 HP) or less, on a ship with more than that.</summary>
        internal static bool IsCriticalHealth(float health, float maxHealth) => maxHealth > 2f && health > 0f && health <= 2f;

        /// <summary>
        /// BLITZ: the "+10s" beside the clock after a cleared wave (text, alpha, pixels risen): fully there for most of
        /// <see cref="ArenaModes.BlitzBonusShowSeconds"/>, drifting up and fading at the end. "CLOCK FULL" when the cap ate
        /// the whole bonus. Empty when there is no recent bonus.
        /// </summary>
        internal static (string Text, float Alpha, float Rise) TimeBonusLabel(World world)
        {
            if (!ArenaModeRun.TryGet(world, out _, out var state) || state.TimeBonuses <= 0 || state.TimeBonusAge < 0f ||
                state.TimeBonusAge >= ArenaModes.BlitzBonusShowSeconds || !ArenaModeRun.TimeLeft(world).HasValue)
                return (string.Empty, 0f, 0f);
            float t = state.TimeBonusAge / ArenaModes.BlitzBonusShowSeconds;
            float alpha = t < .7f ? 1f : 1f - (t - .7f) / .3f;
            int seconds = (int)MathF.Round(state.LastTimeBonus);
            return (seconds >= 1 ? $"+{seconds}s" : "CLOCK FULL", alpha, 6f * t);
        }

        /// <summary>BLITZ: how strongly the clock flashes after a time bonus (1 at the bonus, 0 after <see cref="ArenaModes.BlitzBonusFlashSeconds"/>).</summary>
        internal static float TimeBonusFlash(World world)
        {
            if (!ArenaModeRun.TryGet(world, out _, out var state) || state.TimeBonuses <= 0 || state.TimeBonusAge < 0f || state.LastTimeBonus < .5f) return 0f;
            return MathHelper.Clamp(1f - state.TimeBonusAge / ArenaModes.BlitzBonusFlashSeconds, 0f, 1f);
        }

        internal static string FormatClock(float seconds)
        {
            int total = Math.Max(0, (int)seconds);
            return $"{total / 60:00}:{total % 60:00}";
        }

        /// <summary>
        /// Boss header from a recipe/presentation name: the part before " // " is the name, the rest (the phase) goes to the
        /// small tag under the bar, with SHIELDED while invulnerable; several live bosses show a count.
        /// </summary>
        /// <summary>Line under the boss bar: the run's mode tag (HARD MODE, VOLTAGE) then the boss's own tag.</summary>
        internal static string BossTagLine(string modeTag, string bossTag) =>
            string.IsNullOrEmpty(modeTag) ? bossTag ?? string.Empty
            : string.IsNullOrEmpty(bossTag) ? modeTag : $"{modeTag}  \u00B7  {bossTag}";

        internal static (string Name, string Tag) BossHeader(string name, bool invulnerable, int liveBosses)
        {
            name ??= string.Empty;
            string tag = string.Empty;
            int cut = name.IndexOf("//", StringComparison.Ordinal);
            if (cut >= 0) { tag = name.Substring(cut + 2).Trim(); name = name.Substring(0, cut).Trim(); }
            if (liveBosses > 1) name += $"  x{liveBosses}";
            if (invulnerable && !tag.Contains("SHIELD")) tag = string.IsNullOrEmpty(tag) ? "SHIELDED" : tag + "  \u00B7  SHIELDED";
            return (name, tag);
        }

        internal static UIPreviewShape WeaponShape(ArenaLoadoutWeapon weapon) => weapon switch
        {
            ArenaLoadoutWeapon.SingleShot or ArenaLoadoutWeapon.SpreadShot => UIPreviewShape.Circle,
            ArenaLoadoutWeapon.Piercer => UIPreviewShape.Triangle,
            ArenaLoadoutWeapon.MineLayer => UIPreviewShape.Octagon,
            ArenaLoadoutWeapon.Boomerang => UIPreviewShape.Pentagon,
            ArenaLoadoutWeapon.BurstShot => UIPreviewShape.TripleDot,
            ArenaLoadoutWeapon.Splitter => UIPreviewShape.Bullseye,
            _ => UIPreviewShape.Diamond
        };
        internal static UIPreviewShape AbilityShape(ArenaLoadoutAbility ability) => ability switch
        { ArenaLoadoutAbility.Bomb => UIPreviewShape.Octagon, ArenaLoadoutAbility.Repulse or ArenaLoadoutAbility.BlackHole => UIPreviewShape.Circle, ArenaLoadoutAbility.TimeSlow or ArenaLoadoutAbility.Freeze => UIPreviewShape.Hexagon, _ => UIPreviewShape.Diamond };
        internal static Color AbilityColor(ArenaLoadoutAbility ability) => ability switch
        { ArenaLoadoutAbility.Bomb => new Color(255, 142, 97), ArenaLoadoutAbility.TimeSlow => new Color(106, 193, 246), ArenaLoadoutAbility.BlackHole => new Color(178, 121, 235), ArenaLoadoutAbility.Repulse => new Color(255, 150, 118), _ => new Color(157, 226, 213) };
    }
}
