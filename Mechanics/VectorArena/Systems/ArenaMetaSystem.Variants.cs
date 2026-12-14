using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Layout variants A-C (prototypes, 2026-12-14) of the Arcade loadout (screen 1), the module shop (5) and module
    /// inventory (4): hit-tests, navigation and the little state they need (A's run setup panel, B's open step). The
    /// results card's buttons are in ArenaRestartSystem. <see cref="VectorUiVariants"/> picks the variant; 0 keeps the
    /// standard code path untouched.
    /// </summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>Loadout A: the RUN SETUP panel (MODE + VOLTAGE) is open.</summary>
        private static bool _runSetupOpen;
        /// <summary>Loadout B: the open step (0 RUN, 1 SHIP, 2 KIT).</summary>
        private static int _loadoutStep = 2;

        private static readonly int[] LoadoutParts = Enumerable.Range(0, UILoadoutPart.Count).ToArray();

        internal static bool UsesLoadoutVariant(bool isStory) => !isStory && VectorUiVariants.Loadout > 0;
        internal static bool UsesInventoryVariant(int screen) => (screen == 4 || screen == 5) && VectorUiVariants.Inventory > 0;

        internal static int LoadoutVariantState(int variant) => variant == 1 ? (_runSetupOpen ? 1 : 0) : variant == 2 ? _loadoutStep : 0;

        /// <summary>An Arcade loadout part's rectangle in the current variant (the standard layout when none).</summary>
        internal static Rectangle LoadoutPartRect(int part)
        {
            int variant = VectorUiVariants.Loadout;
            if (variant > 0) return UIMenuVariantGeometry.Loadout(variant, Screen, part, LoadoutVariantState(variant));
            if (part < UILoadoutPart.Module0) return UIMenuGeometry.LoadoutSlot(Screen, part);
            if (part < UILoadoutPart.Shop) return UIMenuGeometry.LoadoutMeta(Screen, part - UILoadoutPart.Module0);
            return part switch
            {
                UILoadoutPart.Shop => UIMenuGeometry.LoadoutShop(Screen),
                UILoadoutPart.Launch => UIMenuGeometry.LoadoutLaunch(Screen),
                UILoadoutPart.Stepper => UIMenuGeometry.LoadoutStepper(Screen),
                UILoadoutPart.Hero => UIMenuGeometry.LoadoutHero(Screen),
                UILoadoutPart.Corner => UIMenuGeometry.LoadoutCorner(Screen),
                UILoadoutPart.SideStepper => UIMenuGeometry.LoadoutSideStepper(Screen),
                _ => Rectangle.Empty,
            };
        }

        /// <summary>The Arcade launch button where the current variant draws it (playtest bots click it).</summary>
        public static Rectangle ArcadeLaunchRect => LoadoutPartRect(UILoadoutPart.Launch);

        /// <summary>Arrow keys / d-pad between the variant's rectangles; the steppers keep left/right for their values.</summary>
        internal static int NavigateLoadoutVariant(int variant, int state, int selected, UISelectionCommandComponent command)
        {
            bool steppersLive = variant != 1 || state == 1; // A: closed, the MODE part is the run setup chip
            return UISpatialNavigation.Move(selected, LoadoutParts, part => UIMenuVariantGeometry.Loadout(variant, Screen, part, state), command,
                part => part == UILoadoutPart.Stepper || (part == UILoadoutPart.SideStepper && steppersLive));
        }

        /// <summary>
        /// Keeps the selection on a part the variant shows (loadout A hides VOLTAGE behind the run setup chip, and its panel
        /// holds only MODE, VOLTAGE and DONE); loadout B opens the step holding the selection.
        /// </summary>
        private static int FollowLoadoutSelection(int selected)
        {
            if (VectorUiVariants.Loadout == 1)
            {
                bool inPanel = selected == LoadoutModeEntry || selected == LoadoutVoltageEntry || selected == UILoadoutPart.PanelDone;
                if (_runSetupOpen && !inPanel) return LoadoutModeEntry;
                if (!_runSetupOpen && (selected == LoadoutVoltageEntry || selected == UILoadoutPart.PanelDone)) return LoadoutModeEntry;
                return selected;
            }
            if (VectorUiVariants.Loadout != 2) return selected;
            int step = UIMenuVariantGeometry.LoadoutStepOf(selected);
            if (step >= 0) _loadoutStep = step;
            return selected;
        }

        /// <summary>
        /// Loadout A's panel: CONFIRM on the chip opens it, DONE closes it. True when the press was used here (the mode
        /// must not also step).
        /// </summary>
        private static bool HandleRunSetupConfirm(ref ArenaMetaProgressionComponent meta, bool confirm)
        {
            if (VectorUiVariants.Loadout != 1 || !confirm) return false;
            if (!_runSetupOpen && meta.MenuSelection == LoadoutModeEntry) { _runSetupOpen = true; return true; }
            if (_runSetupOpen && meta.MenuSelection == UILoadoutPart.PanelDone) { _runSetupOpen = false; meta.MenuSelection = LoadoutModeEntry; return true; }
            return false;
        }

        /// <summary>BACK on loadout A with the panel open closes the panel instead of the screen.</summary>
        private static bool CloseRunSetup(ref ArenaMetaProgressionComponent meta, bool isStory)
        {
            if (!UsesLoadoutVariant(isStory) || VectorUiVariants.Loadout != 1 || !_runSetupOpen) return false;
            _runSetupOpen = false;
            meta.MenuSelection = LoadoutModeEntry;
            return true;
        }

        private static int FindInventoryVariantPointer(Point point) =>
            UIMenuVariantGeometry.FindShop(VectorUiVariants.Inventory, Screen, ArenaMetaModules.Count, point);

        private static int NavigateInventoryVariant(int selected, UISelectionCommandComponent command)
        {
            int variant = VectorUiVariants.Inventory, count = ArenaMetaModules.Count;
            if (selected < 0 || selected >= count) selected = 0;
            return UISpatialNavigation.Move(selected, Enumerable.Range(0, count), i => UIMenuVariantGeometry.ShopItem(variant, Screen, i, count), command);
        }

        /// <summary>Screen 4 in a variant: the shop's module data (ranks, prices, states) with CONFIRM = equip.</summary>
        private static void FillModuleTable(ref UISelectionMenuComponent menu, ArenaMetaProgressionComponent meta)
        {
            menu.ScrollOffset = _shopScrollOffset;
            menu.Title = $"{meta.Currency} META CORE AVAILABLE";
            menu.Entries = MetaNames();
            menu.EntryBadges = MetaBadges(meta);
            menu.GridColumns = 0;
            menu.UseShopLayout = true;
            menu.EntryPreviewShapes = MetaShapes();
            menu.EntryPreviewColors = MetaColors();
            var ranks = ArenaArcadeProgress.Data.ModuleRanks;
            menu.EntryCurrentRanks = Enumerable.Range(0, ArenaMetaModules.Count).Select(i => ArenaMetaModules.IsOwned(meta, i) ? ArenaMetaModules.Rank(meta, ranks, i) : 0).ToArray();
            menu.EntryMaxRanks = Enumerable.Repeat(ArenaMetaModules.MaxRank, ArenaMetaModules.Count).ToArray();
            menu.EntryCosts = Enumerable.Range(0, ArenaMetaModules.Count).Select(i => Math.Max(0, ArenaMetaModules.NextPrice(meta, ranks, i))).ToArray();
            menu.Details = Enumerable.Range(0, ArenaMetaModules.Count).Select(i => ShopRankLine(meta, ranks, i)).ToArray();
            menu.SideTitle = "CURRENT LOADOUT";
            menu.SideDetails = "Modules stay owned between runs. Buy ranks to make them stronger; equip them in the loadout.";
        }

        /// <summary>Playtest tours: open (or close) loadout A's RUN SETUP panel.</summary>
        public static void ShowRunSetup(bool open) => _runSetupOpen = open && VectorUiVariants.Loadout == 1;

        /// <summary>DevMode F9: the next layout variant of the screen on show (loadout, shop / inventory, or the results card).</summary>
        private void CycleLayoutVariant(World world, in ArenaMetaProgressionComponent meta, bool isStory, KeyboardState keyboard)
        {
            if (!DevMode.Enabled || !keyboard.IsKeyDown(Keys.F9) || !_previousKeyboard.IsKeyUp(Keys.F9)) return;
            if (meta.HomeOpen && meta.FrontEndScreen == 1 && !isStory) { VectorUiVariants.Loadout = VectorUiVariants.Next(VectorUiVariants.Loadout); _runSetupOpen = false; }
            else if (meta.HomeOpen && (meta.FrontEndScreen == 4 || meta.FrontEndScreen == 5)) VectorUiVariants.Inventory = VectorUiVariants.Next(VectorUiVariants.Inventory);
            else if (ArenaRunSystem.IsGameOver(world) && !isStory) VectorUiVariants.Results = VectorUiVariants.Next(VectorUiVariants.Results);
            else return;
            VectorAudioService.PlayUi();
            Console.WriteLine($"[ui] variants loadout {UIMenuVariantGeometry.Letter(VectorUiVariants.Loadout)}, results {UIMenuVariantGeometry.Letter(VectorUiVariants.Results)}, inventory {UIMenuVariantGeometry.Letter(VectorUiVariants.Inventory)}");
        }
    }
}
