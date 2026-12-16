using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// The Arcade loadout (screen 1, two columns with a RUN SETUP panel), the module inventory (4, a grid) and the module shop
    /// (5, a catalogue): hit-tests, navigation and the run setup panel state. Geometry in <see cref="UIArcadeMenuGeometry"/>;
    /// the results card's buttons are in ArenaRestartSystem. The Story loadout keeps the centred layout.
    /// </summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>The RUN SETUP panel (MODE + VOLTAGE) is open over the Arcade loadout.</summary>
        private static bool _runSetupOpen;

        private static readonly int[] LoadoutParts = Enumerable.Range(0, UILoadoutPart.Count).ToArray();

        /// <summary>Module chips the Arcade loadout shows (every owned module), kept by the loadout's view sync for hit-tests.</summary>
        private static int _loadoutModuleCount = UILoadoutPart.ModuleCount;

        /// <summary>The modules the Arcade loadout shows as chips, in table order: every owned one.</summary>
        internal static int[] LoadoutModuleIndices(in ArenaMetaProgressionComponent meta)
        {
            var copy = meta;
            return Enumerable.Range(0, ArenaMetaModules.Count).Where(i => ArenaMetaModules.IsOwned(copy, i)).Take(UILoadoutPart.MaxModules).ToArray();
        }

        /// <summary>The module (table index) behind loadout part <paramref name="part"/>, or -1.</summary>
        internal static int LoadoutModuleAt(in ArenaMetaProgressionComponent meta, int part)
        {
            int chip = UILoadoutPart.ChipOf(part);
            var shown = LoadoutModuleIndices(meta);
            return chip >= 0 && chip < shown.Length ? shown[chip] : -1;
        }

        /// <summary>The loadout chips: name, EQUIPPED / OWNED, icon, the line under them in the detail box.</summary>
        internal static UIModuleChip[] LoadoutModuleChips(in ArenaMetaProgressionComponent meta)
        {
            var copy = meta;
            var ranks = ArenaArcadeProgress.Data.ModuleRanks;
            return LoadoutModuleIndices(meta).Select(i =>
            {
                var module = ArenaMetaModules.All[i];
                int rank = ArenaMetaModules.Rank(copy, ranks, i), max = ArenaMetaModules.MaxRankOf(i);
                bool equipped = ArenaMetaModules.IsEquipped(copy, i);
                string rankText = max > 1 ? $"RANK {rank}: {ArenaMetaModules.RankLine(i, rank)}. " : string.Empty;
                return new UIModuleChip
                {
                    Name = module.Name, Badge = MetaBadge(copy, i), Shape = module.Shape, Color = module.Color, Rank = rank, MaxRank = max,
                    Detail = $"{(equipped ? "EQUIPPED" : "NOT EQUIPPED")}. {rankText}{module.Description}",
                };
            }).ToArray();
        }

        /// <summary>An Arcade loadout part's rectangle (with the run setup panel as it is now).</summary>
        internal static Rectangle LoadoutPartRect(int part) => UIArcadeMenuGeometry.Loadout(Screen, part, _runSetupOpen, _loadoutModuleCount);

        /// <summary>The Arcade launch button (playtest bots click it).</summary>
        public static Rectangle ArcadeLaunchRect => UIArcadeMenuGeometry.Loadout(Screen, UILoadoutPart.Launch, false);

        /// <summary>Arrow keys / d-pad between the loadout's rectangles; in the open panel the steppers keep left/right for their values.</summary>
        internal static int NavigateArcadeLoadout(bool panelOpen, int selected, UISelectionCommandComponent command) =>
            NavigateArcadeLoadout(panelOpen, selected, command, _loadoutModuleCount);

        internal static int NavigateArcadeLoadout(bool panelOpen, int selected, UISelectionCommandComponent command, int moduleCount) =>
            UISpatialNavigation.Move(selected, LoadoutParts, part => UIArcadeMenuGeometry.Loadout(Screen, part, panelOpen, moduleCount), command,
                part => panelOpen && (part == UILoadoutPart.Stepper || part == UILoadoutPart.SideStepper));

        /// <summary>
        /// Keeps the selection on a part that is shown: VOLTAGE hides behind the run setup chip (the MODE part), and the open
        /// panel holds only MODE, VOLTAGE and DONE.
        /// </summary>
        private static int FollowLoadoutSelection(int selected)
        {
            bool inPanel = selected == LoadoutModeEntry || selected == LoadoutVoltageEntry || selected == UILoadoutPart.PanelDone;
            if (_runSetupOpen && !inPanel) return LoadoutModeEntry;
            if (!_runSetupOpen && (selected == LoadoutVoltageEntry || selected == UILoadoutPart.PanelDone)) return LoadoutModeEntry;
            return selected;
        }

        /// <summary>CONFIRM on the run setup chip opens the panel, DONE closes it. True when the press was used here (the mode must not also step).</summary>
        private static bool HandleRunSetupConfirm(ref ArenaMetaProgressionComponent meta, bool confirm)
        {
            if (!confirm) return false;
            if (!_runSetupOpen && meta.MenuSelection == LoadoutModeEntry) { _runSetupOpen = true; return true; }
            if (_runSetupOpen && meta.MenuSelection == UILoadoutPart.PanelDone) { _runSetupOpen = false; meta.MenuSelection = LoadoutModeEntry; return true; }
            return false;
        }

        /// <summary>BACK on the Arcade loadout with the panel open closes the panel instead of the screen.</summary>
        private static bool CloseRunSetup(ref ArenaMetaProgressionComponent meta, bool isStory)
        {
            if (isStory || !_runSetupOpen) return false;
            _runSetupOpen = false;
            meta.MenuSelection = LoadoutModeEntry;
            return true;
        }

        /// <summary>Arrows between the modules of the inventory grid (<paramref name="inventory"/>) or the shop catalogue.</summary>
        internal static int NavigateModules(bool inventory, int selected, UISelectionCommandComponent command)
        {
            int count = ArenaMetaModules.Count;
            if (selected < 0 || selected >= count) selected = 0;
            return UISpatialNavigation.Move(selected, Enumerable.Range(0, count), i => UIArcadeMenuGeometry.ModuleItem(inventory, Screen, i, count), command);
        }

        /// <summary>The module table both screens show: ranks, prices, states. Screen 4 adds CONFIRM = equip (ShopEquipMode).</summary>
        private static void FillModuleTable(ref UISelectionMenuComponent menu, ArenaMetaProgressionComponent meta)
        {
            menu.Title = $"{meta.Currency} META CORE AVAILABLE";
            menu.Entries = MetaNames();
            menu.EntryBadges = MetaBadges(meta);
            menu.GridColumns = 0;
            menu.UseShopLayout = true;
            menu.EntryPreviewShapes = MetaShapes();
            menu.EntryPreviewColors = MetaColors();
            var ranks = ArenaArcadeProgress.Data.ModuleRanks;
            menu.EntryCurrentRanks = Enumerable.Range(0, ArenaMetaModules.Count).Select(i => ArenaMetaModules.IsOwned(meta, i) ? ArenaMetaModules.Rank(meta, ranks, i) : 0).ToArray();
            menu.EntryMaxRanks = Enumerable.Range(0, ArenaMetaModules.Count).Select(ArenaMetaModules.MaxRankOf).ToArray();
            menu.EntryCosts = Enumerable.Range(0, ArenaMetaModules.Count).Select(i => Math.Max(0, ArenaMetaModules.NextPrice(meta, ranks, i))).ToArray();
            menu.Details = Enumerable.Range(0, ArenaMetaModules.Count).Select(i => ShopRankLine(meta, ranks, i)).ToArray();
            menu.SideTitle = "CURRENT LOADOUT";
            menu.SideDetails = "Modules stay owned between runs. Buy ranks to make them stronger; equip them in the loadout.";
        }

        /// <summary>Playtest tours: open (or close) the Arcade loadout's RUN SETUP panel.</summary>
        public static void ShowRunSetup(bool open) => _runSetupOpen = open;
    }
}
