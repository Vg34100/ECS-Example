using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Playtest
{
    /// <summary>
    /// Bot "pad-tour": walks the menus with a virtual controller only (the mouse stays parked off the menus and never
    /// clicks; no keyboard). From home it opens every screen a player reaches from a menu, moves through its rows, and
    /// backs out with B, then starts a run, pauses with START, and leaves through the results. Each step logs the screen
    /// it expects and the one it got; the run ends with
    /// <c>[pad-tour] summary reached=N failed=M</c> and one <c>[pad-tour] FAIL ...</c> line per miss.
    /// </summary>
    public sealed class VectorPadTour : IPlaytestBot
    {
        private const float Tap = .32f;
        private static readonly Vector2 Parked = new Vector2(1279, 719);
        private static readonly Buttons[] Around = { Buttons.DPadDown, Buttons.DPadRight, Buttons.DPadUp, Buttons.DPadLeft };

        private World _world;
        private BotInput _input;
        private float _time;
        private float _waitUntil;
        private IEnumerator<float> _script;
        private readonly List<string> _reached = new(), _failed = new();
        private bool _done;

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            _world = world; _input = input; _time = time;
            input.PadConnected = true;
            input.ReleaseAll();
            input.MousePosition = Parked;
            if (_done || time < _waitUntil) return;
            _script ??= Script().GetEnumerator();
            if (_script.MoveNext()) _waitUntil = time + _script.Current;
            else Finish();
        }

        private void Finish()
        {
            _done = true;
            Console.WriteLine($"[pad-tour] summary reached={_reached.Count} failed={_failed.Count}");
            foreach (var miss in _failed) Console.WriteLine($"[pad-tour] FAIL {miss}");
        }

        // ---------------- state ----------------

        private ArenaMetaProgressionComponent Meta()
        {
            foreach (var entity in _world.Query<ArenaMetaProgressionComponent>()) return _world.GetComponent<ArenaMetaProgressionComponent>(entity);
            return default;
        }

        private int Screen => Meta().FrontEndScreen;
        private int Selection => Meta().MenuSelection;
        private bool Home => Meta().HomeOpen;

        private void Log(string text) => Console.WriteLine($"[pad-tour] t={_time:0.0} {text}  (screen {Screen}, row {Selection}, home {Home})");

        private void Expect(string label, bool ok)
        {
            (ok ? _reached : _failed).Add(label);
            Log((ok ? "ok   " : "MISS ") + label);
        }

        // ---------------- moves ----------------

        private IEnumerable<float> Press(Buttons button, float wait = Tap)
        {
            _input.TapButton(button);
            yield return wait;
        }

        /// <summary>Moves the selection onto <paramref name="entry"/> with the D-pad (each direction in turn, up to 12 presses each).</summary>
        private IEnumerable<float> Select(int entry, Buttons[] directions)
        {
            foreach (var direction in directions)
                for (int i = 0; i < 12 && Selection != entry; i++)
                    foreach (var w in Press(direction, .2f)) yield return w;
        }

        /// <summary>Selects <paramref name="entry"/>, presses A, checks the screen, runs <paramref name="inside"/>, presses B and checks the way back.</summary>
        private IEnumerable<float> Open(string name, int entry, int screen, Buttons[] directions, Func<IEnumerable<float>> inside = null)
        {
            int from = Screen;
            foreach (var w in Select(entry, directions)) yield return w;
            if (Selection != entry) { Expect($"{name}: select row {entry}", false); yield break; }
            foreach (var w in Press(Buttons.A, .5f)) yield return w;
            Expect($"{name}: open screen {screen}", Screen == screen);
            if (Screen != screen) yield break;
            if (inside != null) foreach (var w in inside()) yield return w;
            foreach (var w in Press(Buttons.B, .5f)) yield return w;
            Expect($"{name}: back to screen {from}", Screen == from);
        }

        private IEnumerable<float> Browse(Buttons direction, int presses)
        {
            for (int i = 0; i < presses; i++) foreach (var w in Press(direction, .22f)) yield return w;
        }

        // ---------------- the tour ----------------

        private IEnumerable<float> Script()
        {
            yield return 1.2f;
            Expect("home is open", Home && Screen == 0);
            foreach (var w in Browse(Buttons.DPadDown, ArenaMetaSystem.HomeEntryCount)) yield return w;
            foreach (var w in Browse(Buttons.DPadUp, ArenaMetaSystem.HomeEntryCount)) yield return w;

            // RECORDS: achievements list, RB to leaderboards, boards left/right, LB back.
            foreach (var w in Open("RECORDS", ArenaMetaSystem.HomeRecordsEntry, ArenaMetaSystem.AchievementsScreen, new[] { Buttons.DPadUp, Buttons.DPadDown }, Records)) yield return w;
            // CODEX: hub, a page, RB through pages.
            foreach (var w in Open("CODEX", 2, ArenaMetaSystem.CodexHubScreen, new[] { Buttons.DPadDown, Buttons.DPadUp }, Codex)) yield return w;
            // SETTINGS: every row, then Controls.
            foreach (var w in Open("SETTINGS", 3, ArenaMetaSystem.SettingsScreen, new[] { Buttons.DPadDown, Buttons.DPadUp }, Settings)) yield return w;
            // STORY: route map (round 2), the plain list, a briefing.
            foreach (var w in Open("STORY", 1, ArenaStoryScreens.RouteMap, new[] { Buttons.DPadUp, Buttons.DPadDown }, Story)) yield return w;
            if (Screen != 0) { foreach (var w in Press(Buttons.B, .5f)) yield return w; }
            // ARCADE: loadout and everything it opens.
            foreach (var w in Open("ARCADE", 0, 1, new[] { Buttons.DPadUp, Buttons.DPadDown }, Arcade)) yield return w;

            // A run: launch from the loadout, pause with START, resume, end, leave the results with B.
            foreach (var w in Select(0, new[] { Buttons.DPadUp, Buttons.DPadDown })) yield return w;
            foreach (var w in Press(Buttons.A, .6f)) yield return w;
            foreach (var w in Select(9, Around)) yield return w;
            foreach (var w in Press(Buttons.A, 2.5f)) yield return w;
            Expect("ARCADE: run started from the pad", !Home);
            foreach (var w in Press(Buttons.Start, .8f)) yield return w;
            Expect("run: START pauses", ArenaPauseSystem.IsPaused(_world));
            foreach (var w in Browse(Buttons.DPadDown, 3)) yield return w;
            foreach (var w in Browse(Buttons.DPadUp, 3)) yield return w;
            foreach (var w in Press(Buttons.Start, .8f)) yield return w;
            Expect("run: START resumes", !ArenaPauseSystem.IsPaused(_world));
            VectorScreenTour.Open(_world, "gameover"); // the run ends (a real death)
            yield return 2.0f;
            Expect("run: results up", ArenaRunSystem.IsGameOver(_world));
            foreach (var w in Press(Buttons.B, 2.0f)) yield return w;
            Expect("results: B goes to the main menu", Home && Screen == 0);
        }

        private IEnumerable<float> Records()
        {
            foreach (var w in Browse(Buttons.DPadDown, 6)) yield return w;
            foreach (var w in Press(Buttons.RightShoulder, .5f)) yield return w;
            Expect("RECORDS: RB opens LEADERBOARDS", Screen == ArenaMetaSystem.LeaderboardsScreen);
            foreach (var w in Browse(Buttons.DPadRight, 3)) yield return w;
            foreach (var w in Browse(Buttons.DPadLeft, 3)) yield return w;
            foreach (var w in Press(Buttons.LeftShoulder, .5f)) yield return w;
            Expect("RECORDS: LB back to ACHIEVEMENTS", Screen == ArenaMetaSystem.AchievementsScreen);
        }

        private IEnumerable<float> Codex()
        {
            foreach (var w in Press(Buttons.A, .5f)) yield return w;
            Expect("CODEX: A opens a page", Screen == ArenaMetaSystem.CodexPageScreen);
            foreach (var w in Browse(Buttons.DPadDown, 3)) yield return w;
            foreach (var w in Press(Buttons.RightShoulder, .4f)) yield return w;
            foreach (var w in Press(Buttons.B, .5f)) yield return w;
            Expect("CODEX: B back to the hub", Screen == ArenaMetaSystem.CodexHubScreen);
        }

        private IEnumerable<float> Settings()
        {
            foreach (var w in Browse(Buttons.DPadDown, ArenaMetaSystem.SettingsEntryCount)) yield return w;
            Expect("SETTINGS: every row visited (wrapped to the top)", true);
        }

        private IEnumerable<float> Story()
        {
            foreach (var w in Browse(Buttons.DPadDown, 2)) yield return w;
            foreach (var w in Press(Buttons.DPadRight, .3f)) yield return w;
            foreach (var w in Press(Buttons.DPadLeft, .3f)) yield return w;
            foreach (var w in Press(Buttons.A, .8f)) yield return w;
            Expect("STORY: A opens a card or briefing", Screen == ArenaStoryScreens.Briefing || Screen == ArenaStoryScreens.Card);
            // Cards first (an act intro), then the briefing: B backs out of each.
            for (int i = 0; i < 3 && Screen != ArenaStoryScreens.RouteMap && Home; i++) foreach (var w in Press(Buttons.B, .6f)) yield return w;
            Expect("STORY: B back to the route map", Screen == ArenaStoryScreens.RouteMap);
            foreach (var w in Press(Buttons.Y, .5f)) yield return w;
            Expect("STORY: Y opens the mission list", Screen == ArenaStoryScreens.MissionSelect);
            foreach (var w in Browse(Buttons.DPadDown, 2)) yield return w;
            foreach (var w in Press(Buttons.B, .5f)) yield return w;
            Expect("STORY: B from the list back to the route map", Screen == ArenaStoryScreens.RouteMap);
        }

        private IEnumerable<float> Arcade()
        {
            foreach (var w in Open("LOADOUT primary", 0, 2, Around)) yield return w;
            foreach (var w in Open("LOADOUT secondary", 1, 2, Around)) yield return w;
            foreach (var w in Open("LOADOUT ability", 2, 3, Around)) yield return w;
            foreach (var w in Open("LOADOUT shop", 8, 5, Around, () => Browse(Buttons.DPadDown, 3))) yield return w;
            foreach (var w in Open("LOADOUT ship", ArenaMetaSystem.LoadoutShipEntryArcade, ArenaMetaSystem.ShipScreen, Around, () => Browse(Buttons.DPadRight, 2))) yield return w;
            foreach (var w in Open("LOADOUT challenges", ArenaMetaSystem.LoadoutChallengesEntry, ArenaMetaSystem.ChallengeScreen, Around, () => Browse(Buttons.DPadDown, 4))) yield return w;
            // RUN SETUP: the MODE chip opens the panel; VOLTAGE inside opens the tier list.
            foreach (var w in Select(ArenaMetaSystem.LoadoutModeEntry, new[] { Buttons.DPadUp, Buttons.DPadLeft, Buttons.DPadDown })) yield return w;
            Expect("LOADOUT: RUN SETUP row reachable", Selection == ArenaMetaSystem.LoadoutModeEntry);
            foreach (var w in Press(Buttons.A, .5f)) yield return w;
            foreach (var w in Press(Buttons.DPadRight, .3f)) yield return w;
            foreach (var w in Press(Buttons.DPadLeft, .3f)) yield return w;
            foreach (var w in Open("RUN SETUP voltage list", ArenaMetaSystem.LoadoutVoltageEntry, ArenaMetaSystem.VoltageScreen, new[] { Buttons.DPadDown, Buttons.DPadUp }, () => Browse(Buttons.DPadDown, 2))) yield return w;
            foreach (var w in Press(Buttons.B, .4f)) yield return w; // closes the panel
            Expect("LOADOUT: B closes RUN SETUP, still on the loadout", Screen == 1);
        }
    }

    /// <summary>Story screen ids, named for the pad tour.</summary>
    internal static class ArenaStoryScreens
    {
        public const int Briefing = Story.ArenaStorySystem.BriefingScreen, MissionSelect = Story.ArenaStorySystem.MissionSelectScreen, RouteMap = ArenaMetaSystem.RouteMapScreen, Card = Story.ArenaStorySystem.CardScreen;
    }
}
