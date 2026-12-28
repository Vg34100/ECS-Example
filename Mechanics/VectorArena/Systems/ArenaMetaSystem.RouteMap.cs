using System;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.UiSounds;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// ROUTE MAP (screen 27, round 2 routes): the Story's front door. One page per act: nodes are missions, solid lines
    /// the paths flown, faint dotted lines secret paths whose trigger was seen. Arrows / D-pad move between nodes,
    /// Q/E (LB/RB) or walking off the edge change act, ENTER (A) opens the briefing, M (Y) opens the plain mission
    /// list (screen 20, BACK returns here), ESC (B) goes home. Drawn by <c>ArenaRouteMapSystem</c>; the model is
    /// <see cref="StoryRouteView"/>.
    /// </summary>
    public partial class ArenaMetaSystem
    {
        public const int RouteMapScreen = 27;
        private static int _routeMapAct = 1;
        private static string _routeMapNode;
        private static bool _listFromMap;
        private static KeyboardState _routeKeys;
        private static GamePadState _routePad;

        internal static int RouteMapAct => _routeMapAct;
        internal static string RouteMapNode => _routeMapNode;

        /// <summary>Acts with a page on the map (every act in the route graph, or in the campaign).</summary>
        internal static int[] RouteMapActs()
        {
            var acts = StoryProgress.Campaign.Graph.Groups.ToArray();
            return acts.Length > 0 ? acts : new[] { 1 };
        }

        /// <summary>HOME > ROUTE MAP, cursor on the mission to play next (or on <paramref name="focusIndex"/>).</summary>
        public static void ShowRouteMap(World world, ref ArenaMetaProgressionComponent meta, int focusIndex = -1)
        {
            var stack = StackFromMeta(meta);
            UIScreenStack.Reset(ref stack, 0);
            UIScreenStack.Push(ref stack, RouteMapScreen);
            CopyStackToMeta(ref meta, stack);
            meta.MenuSelection = 0;
            _listFromMap = false;
            FocusRouteMap(world, focusIndex);
        }

        internal static void FocusRouteMap(World world, int focusIndex = -1)
        {
            var campaign = StoryProgress.Campaign;
            int index = focusIndex;
            if (!campaign.IsValidIndex(index))
                index = world != null && ArenaStorySystem.TryGetStory(world, out _, out var story) && campaign.IsValidIndex(story.Mission) && story.Mission != 0
                    ? story.Mission : StoryProgress.ResumeIndex(StoryProgress.Save, campaign);
            if (!campaign.IsValidIndex(index)) { _routeMapAct = 1; _routeMapNode = null; return; }
            _routeMapAct = campaign.Graph.Node(campaign[index].Id)?.Group ?? campaign[index].Act;
            _routeMapNode = campaign[index].Id;
        }

        /// <summary>Input on the map. Called before the generic menu handling, which it replaces on this screen.</summary>
        private static void UpdateRouteMap(World world, ref ArenaMetaProgressionComponent meta, UISelectionCommandComponent command, Point pointer, bool pointerMoved, bool mouseClick)
        {
            var keyboard = InputDevices.Keyboard();
            var pad = InputDevices.GamePad();
            bool list = (keyboard.IsKeyDown(Keys.M) && _routeKeys.IsKeyUp(Keys.M)) || (pad.Buttons.Y == ButtonState.Pressed && _routePad.Buttons.Y == ButtonState.Released);
            _routeKeys = keyboard;
            _routePad = pad;
            var save = StoryProgress.Save;
            var campaign = StoryProgress.Campaign;
            var nodes = StoryRouteView.Nodes(save, campaign, _routeMapAct);
            if (_routeMapNode == null || !nodes.Any(n => n.Id == _routeMapNode && n.Visible)) _routeMapNode = nodes.FirstOrDefault(n => n.Visible).Id;
            string before = _routeMapNode;

            if (command.Cancel)
            {
                VectorAudioService.PlayUiSound(UiSound.Back);
                ArenaStorySystem.ReturnToHome(world);
                ResetMenuScreens(ref meta);
                meta.MenuSelection = 1; // back on STORY
                return;
            }
            if (list || (mouseClick && StoryRouteView.ListButton.Contains(pointer)))
            {
                VectorAudioService.PlayUiSound(UiSound.Tab);
                OpenMissionListFromMap(world, ref meta);
                return;
            }
            // Mouse: arrows change act, hovering a node selects it (on pointer move), clicking flies it.
            if (mouseClick && StoryRouteView.ActArrow(-1).Contains(pointer)) { StepRouteAct(-1, false); return; }
            if (mouseClick && StoryRouteView.ActArrow(1).Contains(pointer)) { StepRouteAct(1, false); return; }
            string hovered = StoryRouteView.NodeAt(nodes, pointer);
            if (hovered != null && (pointerMoved || mouseClick)) _routeMapNode = hovered;

            if (command.PagePrevious) StepRouteAct(-1, false);
            else if (command.PageNext) StepRouteAct(1, false);
            else if (command.Left || command.Right || command.Up || command.Down)
            {
                int dx = command.Left ? -1 : command.Right ? 1 : 0, dy = command.Up ? -1 : command.Down ? 1 : 0;
                string next = StoryRouteView.Move(nodes, _routeMapNode, dx, dy);
                if (next != null) _routeMapNode = next;
                else if (dx != 0) StepRouteAct(dx, true);
            }
            if (_routeMapNode != before) VectorAudioService.PlayUiSound(UiSound.Move);

            if (command.Confirm || (mouseClick && hovered != null))
            {
                int index = campaign.IndexOf(_routeMapNode);
                var node = nodes.FirstOrDefault(n => n.Id == _routeMapNode);
                if (!node.Launchable || !ArenaStorySystem.SelectMission(world, index)) { VectorAudioService.PlayUiSound(UiSound.Locked); return; }
                VectorAudioService.PlayUiSound(UiSound.Confirm);
                var flow = StoryProgress.BeforeBriefing(campaign, index);
                if (flow.Cards.Count > 0)
                {
                    ArenaStorySystem.QueueCards(world, flow);
                    ShowStoryScreen(ref meta, ArenaStorySystem.CardScreen);
                }
                else ShowBriefing(world, ref meta);
            }
        }

        /// <summary>Changes act page. <paramref name="edge"/>: walked off the side, so land on the near end of the next act.</summary>
        private static void StepRouteAct(int direction, bool edge)
        {
            var acts = RouteMapActs();
            int at = Array.IndexOf(acts, _routeMapAct);
            int next = Math.Clamp(at + direction, 0, acts.Length - 1);
            if (next == at) return;
            _routeMapAct = acts[next];
            var nodes = StoryRouteView.Nodes(StoryProgress.Save, StoryProgress.Campaign, _routeMapAct).Where(n => n.Visible).ToArray();
            if (nodes.Length == 0) { _routeMapNode = null; return; }
            // Land on the open mission of that act if there is one, else on its near end.
            var open = nodes.Where(n => n.State == RouteNodeState.Open).OrderBy(n => n.Column).ToArray();
            _routeMapNode = !edge && open.Length > 0 ? open[0].Id
                : direction > 0 ? nodes.OrderBy(n => n.Column).ThenBy(n => n.Row).First().Id : nodes.OrderByDescending(n => n.Column).ThenBy(n => n.Row).First().Id;
            VectorAudioService.PlayUiSound(UiSound.Tab);
        }

        /// <summary>M / pad Y on the map: the plain list, on the same act. BACK there returns to the map.</summary>
        private static void OpenMissionListFromMap(World world, ref ArenaMetaProgressionComponent meta)
        {
            var stack = StackFromMeta(meta);
            UIScreenStack.Reset(ref stack, 0);
            UIScreenStack.Push(ref stack, RouteMapScreen);
            UIScreenStack.Push(ref stack, ArenaStorySystem.MissionSelectScreen);
            CopyStackToMeta(ref meta, stack);
            _listFromMap = true;
            _missionPageAct = _routeMapAct;
            int index = StoryProgress.Campaign.IndexOf(_routeMapNode ?? string.Empty);
            int row = Array.IndexOf(MissionSelectIndices(_missionPageAct), index);
            meta.MenuSelection = Math.Max(0, row);
        }

        /// <summary>BACK on the mission list: to the map if it was opened from there.</summary>
        private static bool BackFromMissionList(World world, ref ArenaMetaProgressionComponent meta)
        {
            if (!_listFromMap) return false;
            int[] rows = MissionSelectIndices(_missionPageAct);
            int focus = meta.MenuSelection >= 0 && meta.MenuSelection < rows.Length ? rows[meta.MenuSelection] : -1;
            ShowRouteMap(world, ref meta, focus);
            return true;
        }

        /// <summary>Rows of the mission list for an act: the main line, then secret missions that are open (map order).</summary>
        internal static int[] MissionSelectIndices(int act)
        {
            var campaign = StoryProgress.Campaign;
            var save = StoryProgress.Save;
            var graph = campaign.Graph;
            return Enumerable.Range(0, campaign.Count)
                .Where(i => campaign[i].Act == act && (!campaign.IsSecretPath(i) || StoryProgress.IsUnlocked(save, campaign, i)))
                .OrderBy(i => graph.Node(campaign[i].Id)?.Column ?? i).ThenBy(i => graph.Node(campaign[i].Id)?.Row ?? 0)
                .ToArray();
        }

        /// <summary>Footer hints for the map, for the last device used.</summary>
        internal static (string key, string action)[] RouteMapHints() => UIKeyHints.Gamepad
            ? new[] { ("D-PAD", "MOVE"), ("A", "BRIEFING"), ("LB RB", "ACT"), ("Y", "LIST"), ("B", "HOME") }
            : new[] { ("ARROWS", "MOVE"), ("ENTER", "BRIEFING"), ("Q E", "ACT"), ("M", "LIST"), ("ESC", "HOME") };
    }
}
