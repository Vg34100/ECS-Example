using System;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Where VECTOR's HUD pieces sit in the 1280x720 frame (UI scale 1). UI scale grows each piece about the screen
    /// edge it sits near (<see cref="ECS_Base.Mechanics.UI.Systems.UIScaling.HudRect"/>), so pieces that share an
    /// anchor edge and do not overlap at scale 1 never overlap at any scale. HudTests pins that for 0.8 to 1.3.
    /// </summary>
    public static class VectorHudLayout
    {
        // Weapons bottom-left (anchored to the bottom-left corner: every centre stays left of x = 426).
        public static readonly Rectangle PrimaryCard = new Rectangle(18, 604, 200, 58);
        /// <summary>BLITZ "+10s": left-aligned right of the clock (it starts at x 652; "04:59" ends ~701, ~712 while it pops).</summary>
        public static readonly Vector2 TimeBonusText = new Vector2(722, 19);
        public static readonly Color TimeBonusColor = new Color(132, 246, 168);
        public static readonly Rectangle SecondaryCard = new Rectangle(226, 604, 200, 58);
        // Movement and ability bottom-right (centres right of x = 853, anchored to the bottom-right corner).
        public static readonly Rectangle DashCard = new Rectangle(1010, 604, 64, 58);
        public static readonly Rectangle AbilityCard = new Rectangle(1082, 604, 180, 58);

        /// <summary>Story radio: centred above the cards (its bottom edge is above their top edge, both anchored at the bottom).</summary>
        public static readonly Rectangle RadioBox = new Rectangle(300, 514, 680, 76);

        /// <summary>
        /// Story objective panel: top-left under the health readout (<see cref="ObjectivePanelY"/>); below the boss header
        /// while a boss bar is up. <see cref="ObjectivePanel"/>.Y is its place under a single row of full-size pips.
        /// </summary>
        public static readonly Rectangle ObjectivePanel = new Rectangle(18, 58, 270, 0);
        public const int ObjectivePanelBossY = 112;

        /// <summary>Boss header: name, bar, phase tag (top centre).</summary>
        public static readonly Rectangle BossBar = new Rectangle(320, 70, 640, 16);
        public static readonly Vector2 BossName = new Vector2(640, 46), BossTag = new Vector2(640, 92);

        /// <summary>In-mission title card (top half, centred).</summary>
        public static readonly Rectangle TitleCard = new Rectangle(440, 168, 400, 156);
        /// <summary>Arcade: the "HARD MODE · THE BOSSES RETURN" banner (a title card without icons) when the first boss loop ends.</summary>
        public static readonly Rectangle HardLoopBanner = new Rectangle(420, 168, 440, 108);
        /// <summary>Arcade: the "CHALLENGE COMPLETE" toast (a title card without icons), under the boss header.</summary>
        public static readonly Rectangle ChallengeToast = new Rectangle(440, 112, 400, 104);
        /// <summary>Achievement toast: under the challenge toast's spot, so both can show at once.</summary>
        public static readonly Rectangle AchievementToast = new Rectangle(440, 224, 400, 104);
        /// <summary>vr2: sector / run event / NEW CONTACT banner, low center (above the loadout cards) so it never stacks with the toasts at the top.</summary>
        public static readonly Rectangle Announcement = new Rectangle(420, 494, 440, 100);

        // ---------------- Health (top-left) ----------------
        // Everything top-left (health, HULL CRITICAL, sandbox chips, objective panel) stays left of TopLeftColumnRight.
        // The top-centre pieces (WAVE + clock, mode tag, boss header) scale about the top centre and the top-left ones
        // about the corner, so a piece whose right edge is under 1280/3 at the biggest UI scale (1.3) can never reach them.
        public const float TopLeftColumnRight = 328f;

        public static readonly Vector2 Hearts = new Vector2(22, 18);
        public const int HeartSize = 26, HeartSpacing = 8;
        /// <summary>
        /// Health readout width cap. Full-size pips up to 8 (16 HP: the usual Arcade 10 HP and Story 6 to 12 HP look as
        /// before); one row shrinking to 18 px up to 11 pips (22 HP, the top of a realistic run); then two rows of 14 to
        /// 20 px pips up to 30 pips (60 HP); past that a bar with the number (sandbox hp:99).
        /// </summary>
        public const int HealthMaxWidth = 280, HealthMinPip = 18, HealthCompactPip = 20, HealthCompactMinPip = 14, HealthMaxRows = 2;
        /// <summary>HULL CRITICAL tag: generous width (the text measures ~120 px), and its height.</summary>
        public const int HealthAlertWidth = 136, HealthAlertHeight = 20;

        /// <summary>The player's health readout (the config adds it; the layout helpers read the same settings).</summary>
        public static UIHeartsComponent HealthReadout(int playerId) => new UIHeartsComponent(Hearts, playerId, 2, HeartSize, HeartSpacing)
        {
            MaxRowWidth = HealthMaxWidth,
            MinPipSize = HealthMinPip,
            CompactPipSize = HealthCompactPip,
            CompactMinPipSize = HealthCompactMinPip,
            MaxRows = HealthMaxRows
        };

        public static UIHealthPipLayout HealthLayout(float maxHealth) => UIHealthPipLayout.Compute(HealthReadout(0), maxHealth);

        /// <summary>
        /// HULL CRITICAL: right of a single row of pips when it fits the top-left column; otherwise over the empty pips
        /// just after the first one (it only shows at one pip or less, so those are all empty), or over the empty end
        /// of the bar. Either way it never needs room of its own.
        /// </summary>
        public static Vector2 HealthAlert(float maxHealth)
        {
            var layout = HealthLayout(maxHealth);
            var bounds = layout.Bounds;
            if (layout.Form == UIHealthReadoutForm.Bar)
                return new Vector2(layout.Bar.X + 28, layout.Bar.Y + (layout.Bar.Height - HealthAlertHeight) / 2f);
            float y = Hearts.Y + (layout.PipSize - HealthAlertHeight) / 2f;
            if (layout.Form == UIHealthReadoutForm.Row && bounds.Right + 6 + HealthAlertWidth <= TopLeftColumnRight)
                return new Vector2(bounds.Right + 6, y);
            return new Vector2(layout.Pip(0).Right + 6, y);
        }

        /// <summary>First free y under the health readout (+ the gap a piece keeps from it).</summary>
        public static int BelowHealth(float maxHealth, int gap) => HealthLayout(maxHealth).Bounds.Bottom + gap;

        /// <summary>Sandbox status chips (INVINCIBLE, NO COOLDOWNS, AI FROZEN...): under the health readout, top-left.</summary>
        public static readonly Vector2 SandboxTags = new Vector2(22, 52);
        public static Vector2 SandboxTagsAt(float maxHealth) => new Vector2(SandboxTags.X, Math.Max(SandboxTags.Y, BelowHealth(maxHealth, 6)));

        /// <summary>Objective panel top: under the health readout, or under the boss header while a boss bar is up.</summary>
        public static int ObjectivePanelY(float maxHealth, bool bossUp) =>
            Math.Max(bossUp ? ObjectivePanelBossY : ObjectivePanel.Y, BelowHealth(maxHealth, 12));

        /// <summary>F3 dev readout (top-left text): under the sandbox chips, which sit under the health readout at its tallest.</summary>
        public static readonly Vector2 DebugReadout = new Vector2(18, 232);

        public static Rectangle[] LoadoutCards => new[] { PrimaryCard, SecondaryCard, DashCard, AbilityCard };
    }
}
