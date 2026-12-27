using System;
using System.Linq;
using ECS_Base.Mechanics.Codex.Data;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Codex;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.UiSounds;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// The Codex front end: screen 7 is the hub (one tile per page), screen 8 a page (tabs, card grid, detail panel).
    /// 9 and 10 were the old Weapons / Abilities pages; a saved menu history may still hold them, so they show the page too.
    /// Content and stats come from <see cref="VectorCodexContent"/>, discovery from <see cref="VectorCodex"/>.
    /// </summary>
    public partial class ArenaMetaSystem
    {
        public const int CodexHubScreen = 7, CodexPageScreen = 8;

        private static int _codexPage;
        private static int _codexFirstRow;
        private static float _codexClock;
        private static float _codexSaveTimer;
        private static string _codexRestingId;
        private static float _codexRestingTime;
        private static string _codexDetailKey;
        private static UICodexDetail _codexDetail;

        /// <summary>The Codex page shown on screen 8 (playtest tours open a page directly).</summary>
        internal static int CodexPage { get => _codexPage; set { _codexPage = Math.Clamp(value, 0, VectorCodexContent.Pages.Count - 1); _codexFirstRow = 0; } }

        internal static bool IsCodexScreen(int screen) => screen >= CodexHubScreen && screen <= 10;
        private static bool IsCodexPage(int screen) => screen >= CodexPageScreen && screen <= 10;

        private static int CodexItemCount(int screen) =>
            screen == CodexHubScreen ? VectorCodexContent.Pages.Count : VectorCodexContent.Pages[_codexPage].Items.Count;

        private static readonly Rectangle CodexBounds = new Rectangle(0, 0, 1280, 720);

        /// <summary>Hub: tile index. Page: card index, or 100 + tab. Both: 999 for BACK. -1 for nothing.</summary>
        private static int FindCodexPointer(int screen, Point point)
        {
            if (UICodexGeometry.Back(CodexBounds).Contains(point)) return 999;
            if (screen == CodexHubScreen) return UICodexGeometry.FindHubTile(CodexBounds, VectorCodexContent.Pages.Count, point);
            int tab = UICodexGeometry.FindTab(CodexBounds, VectorCodexContent.Pages.Count, point);
            if (tab >= 0) return 100 + tab;
            return UICodexGeometry.FindCard(CodexBounds, CodexItemCount(screen), _codexFirstRow, point);
        }

        private static int NavigateCodex(int screen, int selected, int count, UISelectionCommandComponent command) =>
            screen == CodexHubScreen
                ? UIGridNavigation.Move(selected, count, UICodexGeometry.HubColumns, command)
                : UIGridNavigation.Move(selected, count, UICodexGeometry.Columns, command);

        private static void ChangeCodexPage(ref ArenaMetaProgressionComponent meta, int page)
        {
            int count = VectorCodexContent.Pages.Count;
            CodexPage = ((page % count) + count) % count;
            meta.MenuSelection = 0;
            VectorAudioService.PlayUiSound(UiSound.Tab);
        }

        /// <summary>Confirm, tabs, wheel and BACK on the Codex screens (navigation and plain ESC are handled by Update).</summary>
        private static void UpdateCodexScreen(ref ArenaMetaProgressionComponent meta, UISelectionCommandComponent command, bool confirm, int pointerSelection, bool mouseClick, int wheelDelta)
        {
            if (confirm && (meta.MenuSelection == 999 || pointerSelection == 999)) { PopMenuScreen(ref meta); return; }
            if (meta.FrontEndScreen == CodexHubScreen)
            {
                if (confirm && meta.MenuSelection >= 0 && meta.MenuSelection < VectorCodexContent.Pages.Count)
                {
                    int page = meta.MenuSelection;
                    PushMenuScreen(ref meta, CodexPageScreen);
                    CodexPage = page;
                }
                return;
            }
            if (mouseClick && pointerSelection >= 100 && pointerSelection < 100 + VectorCodexContent.Pages.Count) { ChangeCodexPage(ref meta, pointerSelection - 100); return; }
            if (command.PagePrevious) { ChangeCodexPage(ref meta, _codexPage - 1); return; }
            if (command.PageNext) { ChangeCodexPage(ref meta, _codexPage + 1); return; }
            int count = CodexItemCount(meta.FrontEndScreen);
            // Wheel: one row of cards at a time (the grid follows the selection).
            if (wheelDelta != 0 && meta.MenuSelection != 999)
                meta.MenuSelection = Math.Clamp(meta.MenuSelection + (wheelDelta < 0 ? UICodexGeometry.Columns : -UICodexGeometry.Columns), 0, Math.Max(0, count - 1));
        }

        /// <summary>Keeps the codex log in step with the other saves and writes it out (throttled) while the menus are up.</summary>
        private static void UpdateCodexPersistence(in ArenaMetaProgressionComponent meta)
        {
            if (!meta.HomeOpen) { _codexSaveTimer = 0f; return; }
            VectorCodex.Prepare(meta, StoryProgress.Save);
            _codexSaveTimer += 1f / 60f;
            if (_codexSaveTimer >= 1f) { _codexSaveTimer = 0f; VectorCodex.SaveIfDirty(); }
        }

        private static void SyncCodexView(World world)
        {
            ArenaMetaProgressionComponent meta = default;
            bool found = false;
            foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); found = true; break; }
            foreach (var entity in world.Query<UICodexViewComponent>())
            {
                var view = world.GetComponent<UICodexViewComponent>(entity);
                view.Visible = found && meta.HomeOpen && IsCodexScreen(meta.FrontEndScreen);
                if (!view.Visible) { world.AddComponent(entity, view); continue; }
                _codexClock += 1f / 60f;
                var log = VectorCodex.Log;
                var pages = VectorCodexContent.Pages;
                view.AnimationTime = _codexClock;
                view.CalmMotion = meta.ReducedFlashing;
                view.BackSelected = meta.MenuSelection == 999;
                var all = CodexCompletion.Of(log, VectorCodexContent.Book.Entries);
                if (meta.FrontEndScreen == CodexHubScreen)
                {
                    view.Hub = true;
                    view.Kicker = "VECTOR";
                    view.Title = "CODEX";
                    view.Subtitle = "Everything you have met, flown and learned. What you have not found yet stays hidden.";
                    view.Percent = all.Percent; view.Found = all.Found; view.Total = all.Total;
                    view.Cards = pages.Select(page =>
                    {
                        var done = CodexCompletion.Of(log, page.Items.Select(item => item.Entry));
                        return new UICodexCard
                        {
                            Name = page.Category.Title, Shape = page.Shape, Color = page.Color, Discovered = true, Percent = done.Percent,
                            Caption = $"{done.Found} OF {done.Total}", Badge = page.Items.Any(item => log.IsNew(item.Entry.Id)) ? "NEW" : string.Empty,
                        };
                    }).ToArray();
                    view.Selected = meta.MenuSelection;
                    view.Detail = null;
                    view.Hints = new[] { UIKeyHints.Key(UIKeyHints.Arrows, "D-PAD", "BROWSE"), UIKeyHints.Confirm("OPEN") };
                }
                else
                {
                    var page = pages[_codexPage];
                    var done = CodexCompletion.Of(log, page.Items.Select(item => item.Entry));
                    view.Hub = false;
                    view.Kicker = "CODEX";
                    view.Title = page.Category.Title;
                    view.Percent = done.Percent; view.Found = done.Found; view.Total = done.Total;
                    view.Tabs = pages.Select(p => p.Category.Title).ToArray();
                    view.TabPercents = pages.Select(p => CodexCompletion.Of(log, p.Items.Select(item => item.Entry)).Percent).ToArray();
                    view.ActiveTab = _codexPage;
                    view.Cards = page.Items.Select(item => new UICodexCard
                    {
                        Name = item.Entry.Name, Shape = item.Shape, Color = item.Color, Discovered = log.IsDiscovered(item.Entry.Id),
                        Badge = log.IsNew(item.Entry.Id) ? "NEW" : string.Empty,
                    }).ToArray();
                    int selected = meta.MenuSelection == 999 ? Math.Clamp(view.Selected, 0, Math.Max(0, page.Items.Count - 1)) : Math.Clamp(meta.MenuSelection, 0, Math.Max(0, page.Items.Count - 1));
                    _codexFirstRow = UICodexGeometry.FirstRowFor(selected, page.Items.Count, _codexFirstRow);
                    view.Selected = meta.MenuSelection == 999 ? -1 : selected;
                    view.FirstRow = _codexFirstRow;
                    var item = page.Items.Count > 0 ? page.Items[selected] : null;
                    view.Detail = CodexDetail(item, log, meta);
                    view.Hints = new[] { UIKeyHints.Key(UIKeyHints.Arrows, "D-PAD", "BROWSE"), UIKeyHints.Key("Q E", "LB RB", "PAGE") };
                    MarkCodexViewed(item, log);
                }
                world.AddComponent(entity, view);
            }
        }

        /// <summary>The detail panel, rebuilt only when the entry or its discovery state changes.</summary>
        private static UICodexDetail CodexDetail(VectorCodexItem item, CodexLog log, ArenaMetaProgressionComponent meta)
        {
            if (item == null) return null;
            string id = item.Entry.Id;
            string key = $"{id}|{log.IsDiscovered(id)}|{log.IsNew(id)}|{log.Get(id, CodexStats.Kills)}|{log.Get(id, CodexStats.Uses)}|{log.Get(id, CodexStats.Picks)}";
            if (key == _codexDetailKey && _codexDetail != null) return _codexDetail;
            _codexDetailKey = key;
            _codexDetail = VectorCodexContent.Detail(item, new VectorCodexContext { Log = log, Meta = meta, Story = StoryProgress.Save });
            return _codexDetail;
        }

        /// <summary>An entry the cursor rests on for half a second counts as read: its NEW badge goes.</summary>
        private static void MarkCodexViewed(VectorCodexItem item, CodexLog log)
        {
            string id = item?.Entry.Id;
            if (id != _codexRestingId) { _codexRestingId = id; _codexRestingTime = 0f; return; }
            _codexRestingTime += 1f / 60f;
            if (id != null && _codexRestingTime >= .5f && log.IsNew(id)) log.MarkViewed(id);
        }
    }
}
