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
        private static int NavigateLoadout(int selected, UISelectionCommandComponent command, bool isStory = false)
        {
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
            if (command.Left)
            {
                if (selected == 1) return 0; if (selected == 2) return 1;
                if (selected >= 4 && selected <= 7) return selected - 1;
                if (selected == 3) return 8;
                if (selected == 10) return 9;
            }
            if (command.Right)
            {
                if (selected == 0) return 1; if (selected == 1) return 2;
                if (selected >= 3 && selected <= 6) return selected + 1;
                if (selected == 8) return 3;
                if (selected == 9) return 10;
            }
            if (command.Down)
            {
                if (selected <= 2) return selected + 3;
                if (selected >= 3 && selected <= 8) return 9;
            }
            if (command.Up)
            {
                if (selected >= 3 && selected <= 5) return selected - 3;
                if (selected >= 6 && selected <= 7) return 2;
                if (selected == 8) return 0;
                if (selected == 9) return 5;
                if (selected == 10) return 7;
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

        /// <summary>Arcade loadout: Hard Mode toggle, bottom right (drawn by UIOverlayPanelSystem.DrawLoadoutLayout).</summary>
        private static readonly Rectangle HardModeToggleRect = new Rectangle(960, 632, 260, 56);

        private static int FindPointerSelection(int screen, int selected, Point point, bool isStory = false)
        {
            if (screen == 0)
            {
                for (int i = 0; i < 5; i++) if (new Rectangle(420, 232 + i * 58, 440, 48).Contains(point)) return i;
                return new Rectangle(1095, 640, 150, 55).Contains(point) ? 5 : -1;
            }
            if (screen == 1)
            {
                for (int i = 0; i < 3; i++) if (new Rectangle(207 + i * 298, 270, 270, 112).Contains(point)) return i;
                if (isStory)
                {
                    if (new Rectangle(250, 418, 370, 84).Contains(point)) return 3;
                    if (new Rectangle(660, 418, 370, 84).Contains(point)) return 4;
                    return new Rectangle(430, 646, 420, 42).Contains(point) ? 5 : -1;
                }
                else
                {
                    if (new Rectangle(70, 418, 110, 78).Contains(point)) return 8;
                    for (int i = 0; i < 5; i++) if (new Rectangle(285 + i * 182, 418, 170, 78).Contains(point)) return i + 3;
                    if (HardModeToggleRect.Contains(point)) return 10;
                    return new Rectangle(430, 646, 420, 42).Contains(point) ? 9 : -1;
                }
            }
            if (screen == 11 || screen == 13)
            {
                if (new Rectangle(342, 545, 596, 58).Contains(point)) return 0;
                if (new Rectangle(264, 545, 364, 58).Contains(point)) return 0;
                return new Rectangle(652, 545, 364, 58).Contains(point) ? 1 : -1;
            }
            if (screen == ArenaStorySystem.MissionSelectScreen)
            {
                var bounds = new Rectangle(0, 0, 1280, 720);
                if (MissionPageLeftArrow.Contains(point)) return 100;
                if (MissionPageRightArrow.Contains(point)) return 101;
                return UIMenuGeometry.FindSettingsRow(bounds, MissionSelectSections(), MissionSelectCount(), point);
            }
            if (screen == ArenaStorySystem.CardScreen)
                return new Rectangle(342, 545, 596, 58).Contains(point) ? 0 : -1;
            if (screen == 14)
            {
                return new Rectangle(470, 535, 340, 42).Contains(point) ? 0 : -1;
            }
            if (screen == 15)
            {
                if (new Rectangle(1280 - 200, 720 - 60, 140, 36).Contains(point)) return 999;
                for (int i = 0; i < 3; i++)
                    if (new Rectangle(80, 130 + i * 140, 1120, 120).Contains(point)) return i;
                return -1;
            }
            if (screen == 16)
            {
                if (new Rectangle(1280 - 200, 720 - 60, 140, 36).Contains(point)) return 999;
                for (int t = 0; t < 3; t++)
                    if (new Rectangle(70 + t * 202, 84, 190, 34).Contains(point)) return 100 + t;
                int count = PrinterCount();
                for (int i = 0; i < count; i++)
                {
                    int col = i % 3, row = i / 3;
                    if (new Rectangle(70 + col * 177, 132 + row * 107, 165, 95).Contains(point)) return i;
                }
                if (new Rectangle(764, 487, 412, 44).Contains(point)) return selected;
                return -1;
            }
            if (screen == 5)
            {
                if (new Rectangle(1280 - 220, 720 - 65, 170, 38).Contains(point)) return 999;
                const int visibleRows = 5;
                int count = ArenaMetaModules.Count;
                for (int i = 0; i < visibleRows; i++)
                {
                    int idx = _shopScrollOffset + i;
                    if (idx >= count) break;
                    if (new Rectangle(70, 145 + i * 96, 675, 86).Contains(point)) return idx;
                }
                return -1;
            }
            if (screen == SettingsScreen || screen == ControlsScreen)
                return FindSettingsPointer(screen, point);
            if (IsGridScreen(screen))
                return FindGridPointer(point, MenuItemCount(screen), GridColumns(screen));
            return -1;
        }

        /// <summary>Act page arrows either side of the act title (UIOverlayPanelSystem.DrawMissionSelectLayout draws the title at y 58).</summary>
        internal static readonly Rectangle MissionPageLeftArrow = new Rectangle(300, 44, 120, 34), MissionPageRightArrow = new Rectangle(860, 44, 120, 34);

        private static bool IsGridScreen(int screen) => screen == 2 || screen == 3 || screen == 4 || screen == 7 || screen == 8 || screen == 9 || screen == 10;
        private static int GridColumns(int screen) => screen == 8 ? 4 : screen == 2 || screen == 3 || screen == 4 || screen == 7 || screen == 9 || screen == 10 ? 3 : 1;
        private static int MenuItemCount(int screen) => screen == 0 ? 6 : screen == 1 ? 10 : screen == 13 ? 2 : screen == 14 ? 1 : screen == 15 ? 3 : screen == 16 ? PrinterCount() : screen == 2 || screen == 9 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length : screen == 3 || screen == 10 ? Enum.GetValues(typeof(ArenaLoadoutAbility)).Length : screen == SettingsScreen ? SettingsEntryCount : screen == 7 ? 3 : screen == 8 ? Enum.GetValues(typeof(ArenaEnemyRole)).Length : ArenaMetaModules.Count;


        private static int FindGridPointer(Point point, int count, int columns)
        {
            const int width = 1280, height = 720, gap = 10;
            int rows = (count + columns - 1) / columns;
            int cardWidth = (width - 28 - gap * (columns - 1)) / columns;
            int cardHeight = Math.Max(72, (height - 70 - gap * (rows - 1)) / Math.Max(1, rows));
            for (int i = 0; i < count; i++)
            {
                int column = i % columns, row = i / columns;
                if (new Rectangle(14 + column * (cardWidth + gap), 42 + row * (cardHeight + gap), cardWidth, cardHeight).Contains(point)) return i;
            }
            return -1;
        }
    }
}
