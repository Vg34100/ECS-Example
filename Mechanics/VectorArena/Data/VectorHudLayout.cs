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
        public static readonly Rectangle SecondaryCard = new Rectangle(226, 604, 200, 58);
        // Movement and ability bottom-right (centres right of x = 853, anchored to the bottom-right corner).
        public static readonly Rectangle DashCard = new Rectangle(1010, 604, 64, 58);
        public static readonly Rectangle AbilityCard = new Rectangle(1082, 604, 180, 58);

        /// <summary>Story radio: centred above the cards (its bottom edge is above their top edge, both anchored at the bottom).</summary>
        public static readonly Rectangle RadioBox = new Rectangle(300, 514, 680, 76);

        /// <summary>Story objective panel: top-left under the hearts; below the boss header while a boss bar is up.</summary>
        public static readonly Rectangle ObjectivePanel = new Rectangle(18, 58, 270, 0);
        public const int ObjectivePanelBossY = 112;

        /// <summary>Boss header: name, bar, phase tag (top centre).</summary>
        public static readonly Rectangle BossBar = new Rectangle(320, 70, 640, 16);
        public static readonly Vector2 BossName = new Vector2(640, 46), BossTag = new Vector2(640, 92);

        /// <summary>In-mission title card (top half, centred).</summary>
        public static readonly Rectangle TitleCard = new Rectangle(440, 168, 400, 156);
        /// <summary>Arcade: the "HARD MODE · THE BOSSES RETURN" banner (a title card without icons) when the first boss loop ends.</summary>
        public static readonly Rectangle HardLoopBanner = new Rectangle(420, 168, 440, 108);

        public static readonly Vector2 Hearts = new Vector2(22, 18);
        /// <summary>Sandbox status chips (INVINCIBLE, NO COOLDOWNS, AI FROZEN...): under the hearts, top-left.</summary>
        public static readonly Vector2 SandboxTags = new Vector2(22, 52);
        public const int HeartSize = 26, HeartSpacing = 8;

        public static Rectangle[] LoadoutCards => new[] { PrimaryCard, SecondaryCard, DashCard, AbilityCard };
    }
}
