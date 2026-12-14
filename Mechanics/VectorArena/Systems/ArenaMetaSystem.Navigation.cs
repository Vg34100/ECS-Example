using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Menu screen stack, keyboard/gamepad grid navigation and mouse hit-testing.</summary>
    public partial class ArenaMetaSystem
    {
        internal static int NavigateLoadout(int selected, UISelectionCommandComponent command, bool isStory = false)
        {
            // The SHIP hero card sits above the three slots (both loadouts).
            int ship = LoadoutShipEntry(isStory);
            if (selected == ship) return command.Down ? 1 : selected;
            if (command.Up && selected <= 2) return ship;
            if (isStory)
            {
                if (command.Left)
                {
                    if (selected == 1) return 0;
                    if (selected == 2) return 1;
                    if (selected == 4) return 3;
                }
                if (command.Right)
                {
                    if (selected == 0) return 1;
                    if (selected == 1) return 2;
                    if (selected == 3) return 4;
                }
                if (command.Down)
                {
                    if (selected == 0 || selected == 1) return 3;
                    if (selected == 2) return 4;
                    if (selected == 3 || selected == 4) return 5;
                }
                if (command.Up)
                {
                    if (selected == 3) return 0;
                    if (selected == 4) return 2;
                    if (selected == 5) return 3;
                }
                return selected;
            }
            // Arcade: the slots, then the shop + module row, then the VOLTAGE selector (centred), then BEGIN ENDLESS RUN.
            // On the selector, left/right change the tier (UpdateLoadoutVoltage), so only up/down leave it.
            if (selected == LoadoutVoltageEntry)
            {
                if (command.Up) return 5;
                if (command.Down) return 9;
                return selected;
            }
            // MODE: the stepper left of the VOLTAGE selector, under the first modules; left/right change the mode.
            if (selected == LoadoutModeEntry)
            {
                if (command.Up) return 3;
                if (command.Down) return 9;
                return selected;
            }
            // CHALLENGES: the corner button right of the selector, under the last modules.
            if (selected == LoadoutChallengesEntry)
            {
                if (command.Up) return 7;
                if (command.Down) return 9;
                if (command.Left) return LoadoutVoltageEntry;
                return selected;
            }
            if (command.Left)
            {
                if (selected == 1) return 0; if (selected == 2) return 1;
                if (selected >= 4 && selected <= 7) return selected - 1;
                if (selected == 3) return 8;
            }
            if (command.Right)
            {
                if (selected == 0) return 1; if (selected == 1) return 2;
                if (selected >= 3 && selected <= 6) return selected + 1;
                if (selected == 8) return 3;
            }
            if (command.Down)
            {
                if (selected <= 2) return selected + 3;
                if (selected == 6 || selected == 7) return LoadoutChallengesEntry;
                if (selected == 3 || selected == 4 || selected == 8) return LoadoutModeEntry;
                if (selected >= 3 && selected <= 8) return LoadoutVoltageEntry;
            }
            if (command.Up)
            {
                if (selected >= 3 && selected <= 5) return selected - 3;
                if (selected >= 6 && selected <= 7) return 2;
                if (selected == 8) return 0;
                if (selected == 9) return LoadoutVoltageEntry;
            }
            return selected;
        }

        private static void EnsureMenuHistory(ref ArenaMetaProgressionComponent meta)
        {
            var stack = StackFromMeta(meta);
            UIScreenStack.Ensure(ref stack);
            CopyStackToMeta(ref meta, stack);
        }

        public static void PushMenuScreen(ref ArenaMetaProgressionComponent meta, int nextScreen)
        {
            var stack = StackFromMeta(meta);
            UIScreenStack.Push(ref stack, nextScreen);
            CopyStackToMeta(ref meta, stack);
            meta.MenuSelection = 0;
        }

        public static void PopMenuScreen(ref ArenaMetaProgressionComponent meta)
        {
            var stack = StackFromMeta(meta);
            UIScreenStack.Pop(ref stack);
            CopyStackToMeta(ref meta, stack);
            meta.MenuSelection = 0;
        }

        // Serialization currently keeps menu history alongside VECTOR loadout state. These
        // adapters deliberately make that data a storage detail while shared UI owns the behavior.
        public static UIScreenStackComponent StackFromMeta(ArenaMetaProgressionComponent meta)
        {
            var stack = new UIScreenStackComponent(meta.FrontEndScreen);
            stack.History = meta.MenuHistory;
            stack.Count = meta.MenuHistoryCount;
            return stack;
        }

        public static void CopyStackToMeta(ref ArenaMetaProgressionComponent meta, UIScreenStackComponent stack)
        {
            meta.FrontEndScreen = stack.Current;
            meta.MenuHistory = stack.History;
            meta.MenuHistoryCount = stack.Count;
        }

        private static readonly Rectangle Screen = new Rectangle(0, 0, 1280, 720);

        /// <summary>Pointer hit-tests: the same UIMenuGeometry rectangles UIOverlayPanelSystem draws.</summary>
        private static int FindPointerSelection(int screen, int selected, Point point, bool isStory = false, int itemCount = 1)
        {
            if (IsCodexScreen(screen)) return FindCodexPointer(screen, point);
            if (screen == 0)
            {
                for (int i = 0; i < 5; i++) if (UIMenuGeometry.HomeEntry(Screen, i).Contains(point)) return i;
                return UIMenuGeometry.HomeSandbox(Screen).Contains(point) ? 5 : -1;
            }
            if (screen == 1 && UsesLoadoutVariant(isStory))
                return UIMenuVariantGeometry.FindLoadout(VectorUiVariants.Loadout, Screen, LoadoutVariantState(VectorUiVariants.Loadout), point);
            if (UsesInventoryVariant(screen)) return FindInventoryVariantPointer(point);
            if (screen == 1)
            {
                if (UIMenuGeometry.LoadoutHero(Screen).Contains(point)) return LoadoutShipEntry(isStory);
                for (int i = 0; i < 3; i++) if (UIMenuGeometry.LoadoutSlot(Screen, i).Contains(point)) return i;
                if (isStory)
                {
                    if (UIMenuGeometry.LoadoutStoryButton(Screen, 0).Contains(point)) return 3;
                    if (UIMenuGeometry.LoadoutStoryButton(Screen, 1).Contains(point)) return 4;
                    return UIMenuGeometry.LoadoutLaunch(Screen).Contains(point) ? 5 : -1;
                }
                if (UIMenuGeometry.LoadoutShop(Screen).Contains(point)) return 8;
                for (int i = 0; i < 5; i++) if (UIMenuGeometry.LoadoutMeta(Screen, i).Contains(point)) return i + 3;
                if (UIMenuGeometry.LoadoutStepper(Screen).Contains(point)) return LoadoutVoltageEntry;
                if (UIMenuGeometry.LoadoutSideStepper(Screen).Contains(point)) return LoadoutModeEntry;
                if (UIMenuGeometry.LoadoutCorner(Screen).Contains(point)) return LoadoutChallengesEntry;
                return UIMenuGeometry.LoadoutLaunch(Screen).Contains(point) ? 9 : -1;
            }
            if (screen == 11 || screen == 13)
            {
                // One wide button, or one per route / choice (same rectangles the layout draws).
                int buttons = Math.Max(1, itemCount);
                for (int i = 0; i < buttons; i++) if (UIMenuGeometry.StoryButton(buttons, i).Contains(point)) return i;
                return -1;
            }
            if (screen == ArenaStorySystem.MissionSelectScreen)
            {
                if (MissionPageLeftArrow.Contains(point)) return 100;
                if (MissionPageRightArrow.Contains(point)) return 101;
                return UIMenuGeometry.FindMissionRow(Screen, MissionSelectCount(), point);
            }
            if (screen == ArenaStorySystem.CardScreen)
                return UIMenuGeometry.StoryButton(1, 0).Contains(point) ? 0 : -1;
            if (screen == 14)
                return UIMenuGeometry.ResultsContinue(Screen).Contains(point) ? 0 : -1;
            if (screen == 15)
            {
                if (UIMenuGeometry.StoryBackButton(Screen).Contains(point)) return 999;
                for (int i = 0; i < 3; i++)
                    if (UIMenuGeometry.FirmwareCard(Screen, i).Contains(point)) return i;
                return -1;
            }
            if (screen == 16)
            {
                if (UIMenuGeometry.StoryBackButton(Screen).Contains(point)) return 999;
                for (int t = 0; t < 3; t++)
                    if (UIMenuGeometry.PrinterTab(Screen, t).Contains(point)) return 100 + t;
                int card = UIMenuGeometry.FindPrinterCard(Screen, PrinterCount(), _printerFirstRow, point);
                if (card >= 0) return card;
                if (UIMenuGeometry.PrinterAction(Screen).Contains(point)) return selected;
                return -1;
            }
            if (screen == 5)
            {
                if (UIMenuGeometry.BackButton(Screen).Contains(point)) return 999;
                const int visibleRows = 5;
                int count = ArenaMetaModules.Count;
                for (int i = 0; i < visibleRows; i++)
                {
                    int idx = _shopScrollOffset + i;
                    if (idx >= count) break;
                    if (UIMenuGeometry.ShopRow(Screen, i).Contains(point)) return idx;
                }
                return -1;
            }
            if (screen == VoltageScreen)
            {
                if (UIMenuGeometry.BackButton(Screen).Contains(point)) return 999;
                return UIMenuGeometry.FindLadderRow(Screen, VoltageEntryCount, point);
            }
            if (screen == SettingsScreen || screen == ControlsScreen)
                return FindSettingsPointer(screen, point);
            if (screen == ChallengeScreen)
                return UIMenuGeometry.FindUpgradeTableRow(Screen, selected, ChallengeCount, point);
            if (IsGridScreen(screen))
                return FindGridPointer(point, MenuItemCount(screen), GridColumns(screen));
            return -1;
        }

        /// <summary>Act page arrows either side of the act title (drawn only when there is a page that way).</summary>
        internal static Rectangle MissionPageLeftArrow => UIMenuGeometry.MissionPageArrow(Screen, -1);
        internal static Rectangle MissionPageRightArrow => UIMenuGeometry.MissionPageArrow(Screen, 1);

        private static bool IsGridScreen(int screen) => screen == 2 || screen == 3 || screen == 4 || screen == ShipScreen;
        private static int GridColumns(int screen) => screen == 2 || screen == 3 || screen == 4 || screen == ShipScreen ? 3 : 1;
        private static int MenuItemCount(int screen) => screen == 0 ? 6 : screen == 1 ? 10 : screen == 13 ? 2 : screen == 14 ? 1 : screen == 15 ? 3 : screen == 16 ? PrinterCount() : screen == ShipScreen ? ArenaShips.Count : IsCodexScreen(screen) ? CodexItemCount(screen) : screen == 2 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length : screen == 3 ? Enum.GetValues(typeof(ArenaLoadoutAbility)).Length : screen == SettingsScreen ? SettingsEntryCount : ArenaMetaModules.Count;


        private static int FindGridPointer(Point point, int count, int columns) => UIMenuGeometry.FindGridCard(Screen, count, columns, point);
    }
}
