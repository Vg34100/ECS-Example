using System.Linq;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// Dig's front screens (title, start-shift hub, shift report), one design since 2026-12-15: the title is a minimal
    /// terminal menu over a slowly scrolling real level (look A) or beside the shaft's depth view (look B); the hub is the terminal workshop (the
    /// one shop panel, <see cref="DigShop"/>) with the shaft view on its left; the report is a steel plate over the
    /// still-visible level with the shift's depth beside it. Numbers for those layouts live here.
    /// </summary>
    public static class DigFrontScreens
    {
        /// <summary>Title look A (default): a real generated shift level fills the frame behind the menu, scrolling
        /// slowly down its route (whole-step zoom: crisp pixels), dimmed with the terminal palette.</summary>
        public const float CutawayZoom = 2f;

        /// <summary>Title cutaway scroll speed (map pixels per second); it eases down the level and back up.</summary>
        public const float CutawaySpeed = 12f;

        /// <summary>Where on screen (x) the route being followed sits: right of the menu.</summary>
        public const float CutawayFocusX = 900f;

        /// <summary>Title look A shading: the menu side (left of <see cref="CutawayShadeSolid"/>) is near-solid terminal
        /// black, fading to <see cref="CutawayShadeMin"/> by <see cref="CutawayShadeClear"/>; the whole frame gets a
        /// light terminal tint on top.</summary>
        public const int CutawayShadeSolid = 560, CutawayShadeClear = 820;
        public const float CutawayShadeMax = 0.93f, CutawayShadeMin = 0.42f, CutawayTint = 0.12f;

        /// <summary>Title look B: no art, the depth view of the shaft (the hub's) right of the menu.</summary>
        public static readonly Rectangle TitleShaft = new Rectangle(860, 130, 96, 470);

        /// <summary>The hub's shaft view (left of the workshop): biome bands, a tick per level, the start level, the
        /// shortcuts owned and the deepest point reached.</summary>
        public static readonly Rectangle HubShaft = new Rectangle(96, 122, 96, 470);

        /// <summary>The shift report's depth view (right of the report plate).</summary>
        public static readonly Rectangle ReportShaft = new Rectangle(1000, 96, 96, 470);

        /// <summary>The shift report plate.</summary>
        public static readonly Rectangle ReportPanel = new Rectangle(340, 40, 600, 536);

        /// <summary>How dark the shift report shades the level behind it (0-255): the level stays visible.</summary>
        public const int ReportShade = 150;

        /// <summary>Metres one shift level spans (standard 4x3-room level), used to place "deepest reached" (saved in
        /// metres) on the level ticks of the shaft view.</summary>
        public const float MetresPerLevel = DigLevelGenerator.DefaultRows * DigRoomTemplates.RoomCellsY / DigBiomes.PixelsPerMetre;

        /// <summary>The level index (0-based, may be fractional) a depth in metres reaches, capped to the shift.</summary>
        public static float LevelAt(float metres) => MathHelper.Clamp(metres / MetresPerLevel, 0f, DigShiftRules.LevelCount);
    }

    /// <summary>
    /// Whether the start-shift hub has anything for the player to do. When it doesn't (a fresh save: no iron, nothing
    /// licensed to buy, no tunneller, no shortcuts, no warden cards), PLAY and the shift report go straight into the
    /// next shift instead of showing an empty hub. Defined from the save's data (upgrades, licenses, shortcuts,
    /// milestone cards), never from a run count.
    /// </summary>
    public static class DigHubAgenda
    {
        public static bool HasSomethingToDo(DigMetaState meta)
        {
            if (meta == null) return false;
            if (meta.SentenceServed) return true;
            if (meta.PendingCards != null && meta.PendingCards.Count > 0) return true; // warden cards to read
            if (DigShortcuts.Open(meta) || meta.Shortcuts > 0) return true;            // tunneller / start-at choice
            return DigUpgrades.All.Any(u => CanBuy(meta, u));
        }

        /// <summary>A licensed, not maxed upgrade the bank can pay for now.</summary>
        public static bool CanBuy(DigMetaState meta, DigUpgrade upgrade)
        {
            if (!DigLicenses.Has(meta, upgrade.License)) return false;
            int cost = DigRunRules.NextCost(meta, upgrade);
            if (cost < 0) return false;
            return DigEconomy.Balance(meta, DigRunRules.NextCurrency(meta, upgrade)) >= cost; // gem-priced lines too
        }

        /// <summary>First ever shift (nothing banked or worked yet): PLAY shows the short intake card first.</summary>
        public static bool IsFirstShift(DigMetaState meta) => meta != null && meta.Runs == 0 && meta.LastRun == null;
    }
}
