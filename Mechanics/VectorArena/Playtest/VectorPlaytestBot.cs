using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Systems;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using System.Linq;
using ECS_Base.Mechanics.Tutorial.Systems;
using ECS_Base.Mechanics.CollapsingFloor.Components;
using ECS_Base.Mechanics.CollapsingFloor.Systems;
using ECS_Base.Mechanics.Escort.Components;

namespace ECS_Base.Mechanics.VectorArena.Playtest
{
    /// <summary>
    /// Plays Vector Arcade for footage and smoke tests (not balance: it reacts instantly and never panics).
    /// Bots: "default" fires nonstop; "passive" fires in short bursts so enemies live long enough to show their tells;
    /// "reckless" walks into enemies and never dodges, to film getting hit (hit feedback, i-frames);
    /// "settings" never plays: it opens Settings, then Controls, and rebinds Dash to Space (in the sandboxed save) for footage.
    /// "tutorial" queues the Arcade first-run tutorial and plays through it (every other bot skips it with [TAB]).
    /// "tutorial" queues the Arcade first-run tutorial and plays through it (every other bot skips it with [TAB]).
    /// Dev shortcut: "boss-&lt;kind&gt;" (eye, worm, brain, king, insect, echo, chorus) jumps straight to that boss's wave
    /// (vr2: ECHO and THE CHORUS are in the Arcade rotation too, waves 30 and 35);
    /// "hardboss-&lt;kind&gt;" warps to that boss's second-loop wave (wave 41+), where Arcade bosses are HARD MODE.
    /// Story: "story-&lt;n&gt;" unlocks (sandboxed save) and launches Story mission n (1-based) and plays it toward its
    /// objectives (shoots nodes, syncs pylons, waits out lasers, heads for the exit); "story-select" opens Story from the
    /// home screen like a player, browses the mission select (with two missions pre-cleared in the sandbox) and launches.
    /// Screens: "screen-&lt;key&gt;" opens one screen and holds it (keys in <see cref="VectorScreenTour"/>: codex, codex-enemies,
    /// codex-weapons, codex-abilities, printer, printer-abilities, printer-attachments, firmware, debrief, failed, and from a
    /// run: pause, levelup, gameover, sandbox, sandbox-upgrades); "screens" tours every front-end screen; "screens-all" does both tours in one run; "screens-play" tours
    /// the in-run ones (HUD cooldowns, level-up cards by mouse incl. a held-fire release that must not pick, pause, sandbox,
    /// leaving the sandbox through pause, game over); "screens-sandbox" enters the sandbox from the home screen and drives every
    /// sandbox page with real keys and clicks (spawn count/cursor/Hard Mode, placing at the cursor, the PLAYER and ARENA
    /// toggles, a boss and its next phase, the wave, clearing the arena). Screen keys sandbox-hub / -spawn / -player / -arena
    /// open one sandbox page.
    /// Codex: "codex-tour" opens the Codex from the home menu and drives it with keys and mouse; "codex-play" plays 15 s
    /// of Arcade, then opens the Codex over the run to show what it logged. Screen keys codex-&lt;page&gt; open one page.
    /// Gameplay input goes through the player's bindings (<see cref="VectorControls"/>), and menu clicks through the UI scale.
    /// </summary>
    public sealed partial class VectorPlaytestBot : IPlaytestBot
    {
        private readonly bool _passive;
        private readonly bool _reckless;
        // Meta module footage (2026-12-16): "offers" rerolls and banishes on each level-up before taking a card;
        // "dashdemo" dashes every 2 s, taps fire 0.1 s in (DASH CANCEL) and dashes again 0.35 s in (DASH CHARGE);
        // "dashdemo-reckless" also walks into enemies (EMERGENCY DASH).
        private readonly bool _offers, _dashDemo;
        private int _offerStep;
        private float _dashDemoNext = 1.5f;
        private int _dashDemoFrame = -1;
        private readonly bool _settingsTour;
        /// <summary>Bots "records" / "records-sample" (round 2): ACHIEVEMENTS, then LEADERBOARDS boards, rows and tabs. -sample fills the boards with example runs first (in memory only).</summary>
        private readonly bool _recordsTour, _recordsSample;
        private readonly bool _tutorial;
        private bool _tutorialQueued;
        private string _tutorialStep;
        private float _tutorialStepStart;
        private float _nextSkip;
        private bool _pressToggle;
        private int _tourStep;
        private float _nextMenuAction;
        private int _homeClicks;
        private int _frame;
        private float _strafeSign = 1f;
        private float _nextStrafeFlip;
        private float _nextReport;
        private float _lastHealth = -1f;
        private string _lastState = "";
        private readonly ArenaBossKind? _bossWarp;
        private readonly bool _hardMode;
        private bool _warped;

        private readonly string _screenKey;
        private readonly bool _screensTour, _playTour, _allTour, _sandboxTour;
        private bool _allTourReset;
        /// <summary>"screens-all": front-end tour (fast) for this long, then the in-run tour.</summary>
        private static readonly float AllTourFrontEnd = .8f + VectorScreenTour.FrontEnd.Length * 1.4f + .4f; // every front-end screen, then the play tour
        private bool _screenOpened;
        private float _playStart = -1f;
        private int _tourIndex = -1;
        private float _tourEntryStart;

        private readonly VectorPlaytestScenario _scenario;
        private int _storyMission = -1;
        /// <summary>story-&lt;n&gt;-assault / -rescue: the route to launch with (-1 = the saved one).</summary>
        private readonly int _storyRoute = -1;
        private readonly bool _storySelect;
        private bool _storyStarted;
        private int _storyStep;

        private readonly bool _finaleCashOut;
        private int _finaleStep;

        public VectorPlaytestBot(string name, string scenario = "")
        {
            _scenario = VectorPlaytestScenario.Parse(scenario);
            _passive = string.Equals(name, "passive", StringComparison.OrdinalIgnoreCase);
            string lower = (name ?? "").ToLowerInvariant();
            // "ramboss-<kind>" (vr3-bossfeel footage): warp to that boss and fly into it, to film the contact shove.
            _reckless = lower == "reckless" || lower == "dashdemo-reckless" || lower.StartsWith("ramboss-");
            _offers = lower == "offers";
            _finaleCashOut = lower == "cashout"; // vr2-finale: CASH OUT on the finish line (every other bot LOOPs)
            _dashDemo = lower.StartsWith("dashdemo");
            _hardMode = lower.StartsWith("hardboss-");
            int dash = lower.IndexOf("boss-", StringComparison.Ordinal);
            if (dash >= 0 && Enum.TryParse(lower.Substring(dash + 5), true, out ArenaBossKind kind)) _bossWarp = kind;
            _settingsTour = string.Equals(name, "settings", StringComparison.OrdinalIgnoreCase);
            _recordsTour = lower == "records" || lower == "records-sample";
            _recordsSample = lower == "records-sample";
            _tutorial = string.Equals(name, "tutorial", StringComparison.OrdinalIgnoreCase);
            _storySelect = lower == "story-select";
            _storyFlow = lower == "storyflow";
            _printerTabs = lower == "printertabs";
            _routeMapTour = lower == "routemap" || lower == "trueending";
            _trueEndingTour = lower == "trueending";
            _screensTour = lower == "screens";
            _codexTour = lower == "codex-tour";
            _codexPlay = lower == "codex-play";
            _playTour = lower == "screens-play";
            _allTour = lower == "screens-all";
            _sandboxTour = lower == "screens-sandbox";
            if (lower.StartsWith("screen-")) _screenKey = lower.Substring(7);
            if (!_storySelect && lower.StartsWith("story-") && lower != "story-select")
            {
                // story-<n>, optionally story-<n>-assault / story-<n>-rescue (THE FORK's routes).
                string rest = lower.Substring(6);
                int cut = rest.IndexOf('-');
                if (int.TryParse(cut >= 0 ? rest.Substring(0, cut) : rest, out int mission)) _storyMission = Math.Max(0, mission - 1);
                else ParseStoryId(rest); // round 2: story-<mission id>, e.g. story-scrap-field
                if (cut >= 0 && _storyMission >= 0 && int.TryParse(rest.Substring(0, cut), out _)) _storyRoute = rest.Substring(cut + 1) == "rescue" ? 1 : rest.Substring(cut + 1) == "assault" ? 0 : -1;
            }
        }

        private bool IsStoryBot => _storySelect || _storyMission >= 0 || _routeMapTour;

        private readonly bool _printerTabs;

        /// <summary>
        /// printertabs (vr3-flow footage): the Story Unit Printer, then its tabs by controller (RB, RB, LB), keyboard (E, Q)
        /// and mouse (click the ABILITIES tab). Logs the tab after each press.
        /// </summary>
        private void PrinterTabsTour(World world, float time, BotInput input)
        {
            Entity metaEntity = null;
            var meta = default(ArenaMetaProgressionComponent);
            foreach (var e in world.Query<ArenaMetaProgressionComponent>()) { metaEntity = e; meta = world.GetComponent<ArenaMetaProgressionComponent>(e); break; }
            if (metaEntity == null) return;
            void Press(string what, Action act) { act(); _storyStep++; Log(world, time, $"printertabs: {what}"); }
            if (_storyStep > 1 && _storyStep % 2 == 0 && time > _nextMenuAction - .9f) { Log(world, time, $"printertabs: tab {ArenaMetaSystem.PrinterTab}"); _storyStep++; return; }
            if (_storyStep == 0 && time > .8f)
            {
                ArenaStorySystem.OpenStory(world);
                ArenaMetaSystem.ShowStoryScreen(ref meta, 11);
                ArenaMetaSystem.PushMenuScreen(ref meta, 1);
                ArenaMetaSystem.PushMenuScreen(ref meta, 16);
                ArenaMetaSystem.PrinterTab = 0;
                meta.HomeOpen = true;
                world.AddComponent(metaEntity, meta);
                input.MousePosition = new Vector2(5, 715);
                input.PadConnected = true;
                _nextMenuAction = time + 2f;
                Press("printer open (WEAPONS)", () => { });
                return;
            }
            if (time < _nextMenuAction) return;
            _nextMenuAction = time + 1.8f;
            switch (_storyStep)
            {
                case 1: Press("pad RB", () => input.TapButton(Buttons.RightShoulder)); break;
                case 3: Press("pad RB", () => input.TapButton(Buttons.RightShoulder)); break;
                case 5: Press("pad LB", () => input.TapButton(Buttons.LeftShoulder)); break;
                case 7: Press("key E", () => { input.PadConnected = false; input.Tap(Keys.E); }); break;
                case 9: Press("key Q", () => input.Tap(Keys.Q)); break;
                case 11: Press("click ABILITIES tab", () => ClickMenu(input, UIMenuGeometry.PrinterTab(Screen, 1).Center.X, UIMenuGeometry.PrinterTab(Screen, 1).Center.Y)); break;
            }
        }

        private readonly bool _storyFlow;
        private int _flowScreen = -1;
        private bool _flowHome;

        /// <summary>
        /// storyflow (vr3-flow footage): mission 1's loadout, LAUNCH with Enter, fire held (mouse + Space) right through the
        /// clear (forced 4 s in) and the post-mission radio, let go, then Enter once on whatever screen is up. Shows whether
        /// the debrief waits for a fresh press. Logs every front-end screen change.
        /// </summary>
        private void StoryFlowTour(World world, float time, BotInput input)
        {
            var meta = default(ArenaMetaProgressionComponent);
            Entity metaEntity = null;
            foreach (var e in world.Query<ArenaMetaProgressionComponent>()) { metaEntity = e; meta = world.GetComponent<ArenaMetaProgressionComponent>(e); break; }
            if (metaEntity == null) return;
            if (meta.HomeOpen != _flowHome || (meta.HomeOpen && meta.FrontEndScreen != _flowScreen))
            {
                Log(world, time, meta.HomeOpen ? $"storyflow: screen {meta.FrontEndScreen}" : "storyflow: in play");
                _flowHome = meta.HomeOpen; _flowScreen = meta.FrontEndScreen;
            }
            if (_storyStep == 0 && time > .8f)
            {
                StoryProgress.Save.FurthestMission = Math.Max(StoryProgress.Save.FurthestMission, 0);
                ArenaStorySystem.OpenStory(world);
                ArenaStorySystem.SelectMission(world, 0);
                ArenaMetaSystem.ShowStoryScreen(ref meta, 11);
                ArenaMetaSystem.PushMenuScreen(ref meta, 1);
                meta.HomeOpen = true; meta.MenuSelection = 5;
                world.AddComponent(metaEntity, meta);
                input.MousePosition = new Vector2(5, 715);
                _storyStep++; Log(world, time, "storyflow: mission 1 loadout, cursor on LAUNCH");
            }
            else if (_storyStep == 1 && time > 2.5f) { input.Tap(Keys.Enter); _storyStep++; Log(world, time, "storyflow: LAUNCH with Enter"); }
            else if (_storyStep == 2 && time > 3f)
            {
                input.MousePosition = UIScaling.MenuToScreen(new Vector2(1000, 300));
                input.LeftButton = true; input.Hold(Keys.Space, true);
                _storyStep++; Log(world, time, "storyflow: fire held (mouse + Space)");
            }
            else if (_storyStep == 3 && time > 7f) { ArenaStorySystem.CompleteForFootage(world); _storyStep++; Log(world, time, "storyflow: mission cleared"); }
            else if (_storyStep == 4 && time > 15f)
            {
                input.LeftButton = false; input.Hold(Keys.Space, false);
                _storyStep++; Log(world, time, "storyflow: fire released");
            }
            else if (_storyStep == 5 && time > 18f) { input.Tap(Keys.Enter); _storyStep++; Log(world, time, "storyflow: Enter"); }
        }

        /// <summary>story-&lt;n&gt;: unlock mission n in the (sandboxed) save and launch it straight from the home screen.</summary>
        private void StartStoryMission(World world, float time)
        {
            var campaign = StoryProgress.Campaign;
            int index = Math.Clamp(_storyMission, 0, Math.Max(0, campaign.Count - 1));
            var save = StoryProgress.Save;
            save.FurthestMission = Math.Max(save.FurthestMission, index);
            OpenForBot(index); // round 2: secret missions open in the sandboxed save
            // The REWRITE handover only plays as a first clear (a replay has REWRITE from the start): film it that way.
            if (campaign[index].RewriteHandover) StoryProgress.Record(save, campaign, index).Completed = false;
            ArenaStorySystem.OpenStory(world);
            ArenaStorySystem.SelectMission(world, index);
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                ArenaMetaSystem.ShowStoryScreen(ref meta, 1);
                meta.HomeOpen = false;
                world.AddComponent(entity, meta);
                ArenaMetaSystem.ApplyToPlayer(world, meta);
            }
            ArenaStorySystem.BeginCurrentMission(world, campaign[index].HasRoutes ? _storyRoute : -1);
            _storyStarted = true;
            Log(world, time, $"story: launched mission {campaign.Code(index)} {campaign[index].Name}");
        }

        /// <summary>story-select: pre-clear two missions (sandbox), then drive the menus like a player.</summary>
        private void StorySelectTour(World world, float time, BotInput input)
        {
            if (_storyStep == 0 && time > .8f)
            {
                var save = StoryProgress.Save;
                var campaign = StoryProgress.Campaign;
                StoryProgress.Complete(save, campaign, 0, 94f, StoryProgress.BonusClear | StoryProgress.BonusFleetIntact | StoryProgress.BonusPar);
                StoryProgress.Complete(save, campaign, 1, 71f, StoryProgress.BonusClear | StoryProgress.BonusFleetIntact);
                ClickAt(input, UIMenuGeometry.HomeEntry(Screen, 1)); // STORY MODE
                _storyStep++; Log(world, time, "story-select: open story");
            }
            else if (_storyStep >= 1 && _storyStep <= 4 && time > 3f + (_storyStep - 1) * 1.2f) { input.MousePosition = new Vector2(5, 715); input.Tap(Keys.Down); _storyStep++; }
            else if (_storyStep == 5 && time > 9f) { input.Tap(Keys.Right); _storyStep++; Log(world, time, "story-select: next node"); }
            else if (_storyStep == 6 && time > 11.5f) { input.Tap(Keys.Left); _storyStep++; }
            else if (_storyStep >= 7 && _storyStep <= 9 && time > 13f + (_storyStep - 7) * .8f) { input.Tap(Keys.Up); _storyStep++; }
            else if (_storyStep == 10 && time > 16.5f)
            {
                // Click the first node of the route map (select + confirm): mission 1 opens with the act intro card.
                var nodes = StoryRouteView.Nodes(StoryProgress.Save, StoryProgress.Campaign, 1);
                var row = StoryRouteView.NodeRect(nodes[0], StoryRouteView.MaxColumn(nodes)).Center;
                ClickMenu(input, row.X, row.Y);
                _storyStep++; Log(world, time, "story-select: mission 1 (act intro card)");
            }
            else if (_storyStep == 11 && time > 19.5f) { input.Tap(Keys.Enter); _storyStep++; Log(world, time, "story-select: briefing"); }
            else if (_storyStep == 12 && time > 22.5f) { input.Tap(Keys.Enter); input.MousePosition = new Vector2(5, 715); _storyStep++; Log(world, time, "story-select: loadout"); }
            else if (_storyStep == 13 && time > 24.5f) { ClickAt(input, UIMenuGeometry.LoadoutLaunch(Screen)); _storyStep++; Log(world, time, "story-select: launch"); }
        }

        /// <summary>Dev-only: put the run on the chosen boss's wave (hardboss-: its loop-2 wave, where it is HARD MODE).</summary>
        private void WarpToBoss(World world, string state, float time)
        {
            if (_bossWarp == null || _warped) return;
            if (state != "playing") return;
            ArenaBossSystem.Summon(world, ArenaWorld.NavigationBounds(world), _bossWarp.Value, _hardMode);
            foreach (var run in world.Query<ArenaRunComponent>().ToList())
            {
                var r = world.GetComponent<ArenaRunComponent>(run);
                r.Intermission = 5f;
                world.AddComponent(run, r);
            }
            _warped = true;
            Log(world, time, $"warped to boss wave: {_bossWarp.Value}{(_hardMode ? " (hard)" : "")}");
        }

        /// <summary>Menu layouts are 1280x720 but may be drawn scaled (UI SCALE below 1.0).</summary>
        private static void ClickMenu(BotInput input, float x, float y) => input.Click(UIScaling.MenuToScreen(new Vector2(x, y)));
        private static readonly Rectangle Screen = new Rectangle(0, 0, 1280, 720);
        /// <summary>Clicks the centre of a menu rectangle from UIMenuGeometry (the one the layout draws).</summary>
        private static void ClickAt(BotInput input, Rectangle menuRect) => ClickMenu(input, menuRect.Center.X, menuRect.Center.Y);

        private void SettingsTour(float time, BotInput input)
        {
            // Round 2 Settings: walk DISPLAY, jump categories with E, preview SCREEN SHAKE and RUMBLE, click a category and a
            // pill, open CONTROLS and rebind DASH to Space (shows the swap), back, then UI SCALE down to 0.8x and up to 1.3x
            // and start an arcade run to film the HUD. Keyboard steps park the mouse so a hovering cursor never picks a row.
            var steps = new (float at, Action act)[]
            {
                (1f, () => { ClickAt(input, UIMenuGeometry.HomeEntry(Screen, 3)); Console.WriteLine("[bot] open settings"); }),
                (2.2f, () => { input.MousePosition = ParkedMouse; input.Tap(Keys.Down); }),
                (2.8f, () => input.Tap(Keys.Down)),
                (3.4f, () => input.Tap(Keys.Down)),
                (4.2f, () => { input.Tap(Keys.E); Console.WriteLine("[bot] category audio"); }),
                (4.9f, () => input.Tap(Keys.Down)),
                (5.4f, () => input.Tap(Keys.Left)),
                (5.9f, () => input.Tap(Keys.Right)),
                (6.6f, () => input.Tap(Keys.E)),
                (7.4f, () => { input.Tap(Keys.E); Console.WriteLine("[bot] category accessibility"); }),
                (8.0f, () => input.Tap(Keys.Down)),
                (8.6f, () => { input.Tap(Keys.Left); Console.WriteLine("[bot] shake low"); }),
                (9.8f, () => input.Tap(Keys.Left)),
                (11.0f, () => input.Tap(Keys.Right)),
                (11.6f, () => input.Tap(Keys.Right)),
                (12.6f, () => input.Tap(Keys.Down)),
                (13.2f, () => { input.Tap(Keys.Left); Console.WriteLine("[bot] rumble low"); }),
                (14.4f, () => input.Tap(Keys.Right)),
                (15.4f, () => { ClickAt(input, UIMenuGeometry.SettingsCategory(Screen, ArenaMetaSystem.CategoryAudio)); Console.WriteLine("[bot] click audio"); }),
                (16.2f, () => ClickAt(input, UIMenuGeometry.SettingsTabPill(ArenaMetaSystem.SettingsRowRect(ArenaMetaSystem.SetReactiveMusic), false))),
                (17.0f, () => ClickAt(input, UIMenuGeometry.SettingsTabPill(ArenaMetaSystem.SettingsRowRect(ArenaMetaSystem.SetReactiveMusic), true))),
                (17.8f, () => ClickAt(input, UIMenuGeometry.SettingsCategory(Screen, ArenaMetaSystem.CategoryControls))),
                (18.6f, () => { ClickAt(input, ArenaMetaSystem.SettingsRowRect(ArenaMetaSystem.SetControls)); Console.WriteLine("[bot] open controls"); }),
                (20.0f, () =>
                {
                    int dashRow = VectorControls.Map.Actions.ToList().IndexOf(VectorControls.Dash);
                    ClickAt(input, UIMenuGeometry.BindingSlot(Screen, dashRow, 0)); Console.WriteLine("[bot] rebind dash");
                }),
                (21.5f, () => { input.Tap(Keys.Space); Console.WriteLine("[bot] press space"); }),
                (23.0f, () => { input.Tap(Keys.Escape); input.MousePosition = ParkedMouse; }),
                (23.8f, () => input.Tap(Keys.E)),
                (24.2f, () => input.Tap(Keys.E)),
                (24.6f, () => input.Tap(Keys.Down)),
                (25.0f, () => input.Tap(Keys.Left)),
                (25.5f, () => input.Tap(Keys.Left)),
                (26.6f, () => { Console.WriteLine($"[bot] ui scale {UIScaling.Scale:0.0}"); for (int k = 0; k < 1; k++) input.Tap(Keys.Right); }),
                (27.0f, () => input.Tap(Keys.Right)),
                (27.4f, () => input.Tap(Keys.Right)),
                (27.8f, () => input.Tap(Keys.Right)),
                (28.2f, () => input.Tap(Keys.Right)),
                (29.0f, () => { input.Tap(Keys.Escape); Console.WriteLine($"[bot] ui scale {UIScaling.Scale:0.0}"); }),
                (29.8f, () => ClickAt(input, UIMenuGeometry.HomeEntry(Screen, 0))),
                (31.0f, () => { ClickAt(input, UIMenuGeometry.LoadoutLaunch(Screen)); Console.WriteLine("[bot] launch"); }),
            };
            if (_tourStep < steps.Length && time > steps[_tourStep].at) { steps[_tourStep].act(); _tourStep++; }
        }

        private void RecordsTour(float time, BotInput input)
        {
            var steps = new (float at, Action act)[]
            {
                (.5f, () => { if (_recordsSample) VectorScreenTour.SeedSampleBoards(); }),
                (1f, () => { ClickAt(input, UIMenuGeometry.HomeRecords(Screen)); Console.WriteLine("[bot] open records"); }),
                (2.0f, () => { input.MousePosition = ParkedMouse; input.Tap(Keys.Down); }),
                (2.4f, () => input.Tap(Keys.Down)),
                (2.8f, () => input.Tap(Keys.Down)),
                (3.2f, () => input.Tap(Keys.Down)),
                (4.2f, () => { input.Tap(Keys.E); Console.WriteLine("[bot] leaderboards"); }),
                (5.6f, () => input.Tap(Keys.Down)),
                (6.1f, () => input.Tap(Keys.Down)),
                (6.6f, () => input.Tap(Keys.Down)),
                (7.1f, () => input.Tap(Keys.Down)),
                (7.6f, () => input.Tap(Keys.Up)),
                (8.1f, () => input.Tap(Keys.Up)),
                (8.6f, () => input.Tap(Keys.Up)),
                (9.1f, () => input.Tap(Keys.Up)),
                (9.8f, () => { input.Tap(Keys.Right); Console.WriteLine("[bot] next board"); }),
                (11.0f, () => input.Tap(Keys.Right)),
                (12.2f, () => input.Tap(Keys.Left)),
                (13.4f, () => input.Tap(Keys.Left)),
                (14.6f, () => ClickAt(input, UIRecordsGeometry.BoardTab(Screen, 1))),
                (16.0f, () => ClickAt(input, UIRecordsGeometry.BoardTab(Screen, 0))),
                (17.4f, () => { input.MousePosition = ParkedMouse; input.Tap(Keys.Q); }),
            };
            if (_tourStep < steps.Length && time > steps[_tourStep].at) { steps[_tourStep].act(); _tourStep++; }
        }

        private static readonly Vector2 ParkedMouse = new Vector2(5, 715);

        private readonly bool _codexTour, _codexPlay;
        private const float CodexPlayStart = 15f;
        private int _codexPlayStep;

        /// <summary>
        /// "codex-play": plays Arcade like "default" for 15 s (best with a levelup:N scenario so upgrades get picked), then
        /// opens the Codex over the run to show what the run logged (encounters, kills, shots fired, upgrades picked).
        /// </summary>
        private void CodexAfterPlay(World world, float time, BotInput input)
        {
            void At(int step, float at, Action action) { if (_codexPlayStep == step && time >= at) { action(); _codexPlayStep++; } }
            void Report(string what)
            {
                var log = ECS_Base.Mechanics.VectorArena.Codex.VectorCodex.Log;
                foreach (var e in world.Query<ECS_Base.Mechanics.UI.Components.UICodexViewComponent>())
                {
                    var v = world.GetComponent<ECS_Base.Mechanics.UI.Components.UICodexViewComponent>(e);
                    string records = v.Detail?.Records == null ? "" : string.Join(", ", v.Detail.Records.Select(r => $"{r.Label} {r.Value}"));
                    Log(world, time, $"codex: {what}: {v.Title} {v.Percent}% ({v.Found}/{v.Total}) detail={v.Detail?.Name} records=[{records}]");
                }
            }
            if (_codexPlayStep == 0) { input.ReleaseAll(); input.MousePosition = ParkedMouse; }
            At(0, CodexPlayStart, () =>
            {
                var log = ECS_Base.Mechanics.VectorArena.Codex.VectorCodex.Log;
                var stats = log.SnapshotStats();
                double Sum(string prefix, string stat) => stats.Where(p => p.Key.StartsWith(prefix)).Sum(p => p.Value.TryGetValue(stat, out var v) ? v : 0d);
                Log(world, time, $"codex log after play: enemy kills {Sum("enemy.", "kills")}, encounters {Sum("enemy.", "encounters")}, " +
                    $"shots {Sum("weapon.", "uses")}, ability uses {Sum("ability.", "uses")}, upgrade picks {Sum("upgrade.", "picks")}");
                VectorScreenTour.Open(world, "codex-enemies");
            });
            At(1, CodexPlayStart + .8f, () => Report("enemies"));
            At(2, CodexPlayStart + 1.4f, () => input.Tap(Keys.Right));
            At(3, CodexPlayStart + 2.0f, () => input.Tap(Keys.Down));
            At(4, CodexPlayStart + 2.8f, () => Report("enemies browsed"));
            void Select(int index)
            {
                foreach (var e in world.Query<ArenaMetaProgressionComponent>().ToList())
                {
                    var m = world.GetComponent<ArenaMetaProgressionComponent>(e); m.MenuSelection = index; world.AddComponent(e, m);
                }
            }
            At(5, CodexPlayStart + 3.4f, () => input.Tap(Keys.E));
            At(6, CodexPlayStart + 3.9f, () => Select(6)); // THE CHORUS: the longest boss page
            At(7, CodexPlayStart + 4.8f, () => { Report("bosses"); input.Tap(Keys.E); });
            At(8, CodexPlayStart + 6.0f, () => { Report("weapons"); input.Tap(Keys.E); });
            At(9, CodexPlayStart + 7.2f, () => { Report("abilities"); input.Tap(Keys.E); });
            At(10, CodexPlayStart + 7.8f, () =>
            {
                // Put the cursor on the first upgrade this run logged (footage of a real detail panel).
                var log = ECS_Base.Mechanics.VectorArena.Codex.VectorCodex.Log;
                var items = ECS_Base.Mechanics.VectorArena.Codex.VectorCodexContent.Pages[4].Items;
                Select(Math.Max(0, items.ToList().FindIndex(item => log.IsDiscovered(item.Entry.Id))));
            });
            At(11, CodexPlayStart + 8.8f, () => Report("upgrades"));
            At(12, CodexPlayStart + 9.6f, () => input.Tap(Keys.E));
            At(13, CodexPlayStart + 10.8f, () => { Report("modules"); input.Tap(Keys.E); });
            At(14, CodexPlayStart + 11.4f, () => input.Tap(Keys.Right));
            At(15, CodexPlayStart + 12.4f, () => { Report("story"); input.Tap(Keys.Escape); });
            At(16, CodexPlayStart + 13.4f, () => { input.Tap(Keys.Escape); Report("left the codex"); });
        }

        /// <summary>
        /// "codex-tour": the Codex like a player: open it from the home menu, browse the hub, then every page with the keys
        /// (Q/E pages, arrows), the mouse (hover, a tab click, wheel scroll, the BACK button) and back out.
        /// </summary>
        private void CodexTour(World world, float time, BotInput input)
        {
            void At(int step, float at, Action action) { if (_tourStep == step && time >= at) { action(); _tourStep++; } }
            void Report(string what)
            {
                foreach (var e in world.Query<ECS_Base.Mechanics.UI.Components.UICodexViewComponent>())
                {
                    var v = world.GetComponent<ECS_Base.Mechanics.UI.Components.UICodexViewComponent>(e);
                    Log(world, time, $"codex: {what}: visible={v.Visible} hub={v.Hub} title={v.Title} {v.Percent}% ({v.Found}/{v.Total}) selected={v.Selected}" +
                        (v.Detail != null ? $" detail={v.Detail.Name} stats={v.Detail.Stats?.Length ?? 0}" : ""));
                }
            }
            if (_tourStep == 0) { input.ReleaseAll(); input.MousePosition = ParkedMouse; }
            At(0, .8f, () => ClickAt(input, UIMenuGeometry.HomeEntry(Screen, 2)));
            At(1, 2.0f, () => Report("hub"));
            At(2, 2.4f, () => input.Tap(Keys.Right));
            At(3, 2.9f, () => input.Tap(Keys.Right));
            At(4, 3.4f, () => input.Tap(Keys.Down));
            At(5, 4.0f, () => input.Tap(Keys.Up));
            At(6, 4.5f, () => { input.Tap(Keys.Left); });
            At(7, 4.9f, () => input.Tap(Keys.Left));
            At(8, 5.4f, () => { input.Tap(Keys.Enter); });
            At(9, 6.0f, () => Report("enemies"));
            // Keys on the enemies page: browse right and down far enough to scroll.
            float t = 6.3f;
            Keys[] browse = { Keys.Right, Keys.Right, Keys.Down, Keys.Down, Keys.Down, Keys.Down, Keys.Left };
            for (int i = 0; i < browse.Length; i++) { var key = browse[i]; At(10 + i, t + i * .45f, () => input.Tap(key)); }
            int step = 10 + browse.Length;          // 17
            At(step, 9.8f, () => Report("enemies after browsing"));
            // Every other page: E, a moment on the first card, one step right and one down.
            for (int page = 1; page < 7; page++)
            {
                float start = 10.2f + (page - 1) * 2.2f;
                int baseStep = step + 1 + (page - 1) * 4;
                int p = page;
                At(baseStep, start, () => input.Tap(Keys.E));
                At(baseStep + 1, start + .9f, () => input.Tap(Keys.Right));
                At(baseStep + 2, start + 1.4f, () => input.Tap(Keys.Down));
                At(baseStep + 3, start + 1.9f, () => Report($"page {p}"));
            }
            int mouse = step + 1 + 6 * 4;           // 42, at ~23.4 s
            At(mouse, 23.6f, () => ClickAt(input, UICodexGeometry.Tab(Screen, 1, 7)));
            At(mouse + 1, 24.4f, () => { input.MousePosition = UIScaling.MenuToScreen(UICodexGeometry.Card(Screen, 2, 0).Center.ToVector2()); });
            At(mouse + 2, 25.0f, () => { input.MousePosition = UIScaling.MenuToScreen(UICodexGeometry.Card(Screen, 5, 0).Center.ToVector2()); Report("mouse hover"); });
            At(mouse + 3, 25.6f, () => ClickAt(input, UICodexGeometry.Tab(Screen, 0, 7)));
            At(mouse + 4, 26.2f, () => { input.MousePosition = UIScaling.MenuToScreen(UICodexGeometry.Grid(Screen).Center.ToVector2()); input.ScrollWheel -= 120; });
            At(mouse + 5, 26.7f, () => { input.ScrollWheel -= 120; });
            At(mouse + 6, 27.3f, () => Report("after wheel"));
            At(mouse + 7, 27.8f, () => ClickAt(input, UICodexGeometry.Back(Screen)));
            At(mouse + 8, 28.6f, () => { input.MousePosition = ParkedMouse; Report("back on hub"); input.Tap(Keys.Escape); });
            At(mouse + 9, 29.4f, () => Log(world, time, $"codex: home open = {ArenaMetaSystem.IsHomeOpen(world)}"));
        }

        /// <summary>"screens": every front-end screen for ~2.7 s, keyboard browsing on the printer pages.</summary>
        private void FrontEndTour(World world, float time, BotInput input, float perScreen = 2.7f)
        {
            input.ReleaseAll();
            input.MousePosition = ParkedMouse;
            if (time < .8f) return;
            int index = (int)((time - .8f) / perScreen);
            if (index >= VectorScreenTour.FrontEnd.Length) return;
            string key = VectorScreenTour.FrontEnd[index];
            if (index != _tourIndex)
            {
                _tourIndex = index; _tourEntryStart = time; _tourStep = 0;
                VectorScreenTour.Open(world, key);
                Log(world, time, $"screen: {key}");
            }
            float on = time - _tourEntryStart;
            // Printer and codex grids: browse a little so selection, locked cards and the inspector change on camera.
            if ((key.StartsWith("printer") || key.StartsWith("codex-")) && _tourStep < 3 && on > perScreen * (.3f + _tourStep * .17f))
            {
                input.Tap(_tourStep == 2 ? Keys.Right : Keys.Down); _tourStep++;
            }
        }

        /// <summary>"screen-&lt;key&gt;": open one screen and hold it (in-run keys start an arcade run first). True while handled.</summary>
        private bool SingleScreen(World world, string state, float time, BotInput input)
        {
            if (_screenKey == VectorScreenTour.AccessibilitySettings)
            {
                // Settings with the ACCESSIBILITY rows selected in turn (FLASHES, SCREEN SHAKE, RUMBLE), 2.5 s each.
                input.ReleaseAll(); input.MousePosition = ParkedMouse;
                if (time > .8f)
                {
                    int row = ArenaMetaSystem.SetReducedFlashing + Math.Min(2, (int)((time - .8f) / 2.5f));
                    VectorScreenTour.OpenSettings(world, row);
                    if (!_screenOpened) { _screenOpened = true; Log(world, time, "screen: settings accessibility"); }
                }
                return true;
            }
            if (VectorScreenTour.IsFrontEnd(_screenKey))
            {
                input.ReleaseAll(); input.MousePosition = ParkedMouse;
                if (!_screenOpened && time > .8f) { VectorScreenTour.Open(world, _screenKey); _screenOpened = true; Log(world, time, $"screen: {_screenKey}"); }
                return true;
            }
            if (!VectorScreenTour.IsInPlay(_screenKey)) return false;
            if (state == "playing" && _playStart < 0f) _playStart = time;
            if (!_screenOpened && _playStart >= 0f && time > _playStart + 1.5f)
            {
                VectorScreenTour.Open(world, _screenKey); _screenOpened = true; Log(world, time, $"screen: {_screenKey}");
            }
            if (!_screenOpened) return false; // keep playing until it opens
            input.ReleaseAll(); input.MousePosition = ParkedMouse;
            return true;
        }

        /// <summary>"screens-play": HUD cooldowns, level-up by mouse (held-fire release must not pick), pause, sandbox, leave via pause, game over.</summary>
        private void PlayTour(World world, string state, float time, BotInput input)
        {
            void Step(int step, float at, Action action) { if (_tourStep == step && time >= at) { action(); _tourStep++; } }
            Step(0, .8f, () => ClickAt(input, UIMenuGeometry.HomeEntry(Screen, 0)));
            Step(1, 2.2f, () => { ClickAt(input, UIMenuGeometry.LoadoutLaunch(Screen)); Log(world, time, "tour: launch"); });
            if (_tourStep == 2 && state == "playing" && time < 8f && TryGetPlayer(world, out var p1, out var s1)) { Fight(world, time, input, p1, s1); return; }
            Step(2, 8f, () =>
            {
                input.ReleaseAll();
                input.MousePosition = UIScaling.MenuToScreen(UIMenuGeometry.LevelUpCard(Screen, 0, 3).Center.ToVector2());
                input.LeftButton = true; // fire held when the cards open
                VectorScreenTour.Open(world, "levelup");
                Log(world, time, "tour: level-up opens with fire held");
            });
            if (_tourStep == 3 && time < 9.4f)
            {
                // Sweep the held pointer across the cards (hover selects), then let go over card 3: must NOT pick.
                float t = Math.Clamp((time - 8.2f) / 1.0f, 0f, 1f);
                var from = UIMenuGeometry.LevelUpCard(Screen, 0, 3).Center.ToVector2();
                var to = UIMenuGeometry.LevelUpCard(Screen, 2, 3).Center.ToVector2();
                input.MousePosition = UIScaling.MenuToScreen(Vector2.Lerp(from, to, t));
                input.LeftButton = true;
                return;
            }
            Step(3, 9.4f, () => { input.LeftButton = false; });
            Step(4, 10.2f, () => Log(world, time, $"tour: after held release, cards open = {ArenaProgressionSystem.IsUpgradeOpen(world)} (expected True)"));
            Step(5, 10.6f, () => input.MousePosition = UIScaling.MenuToScreen(UIMenuGeometry.LevelUpCard(Screen, 1, 3).Center.ToVector2()));
            Step(6, 11.4f, () => { ClickAt(input, UIMenuGeometry.LevelUpCard(Screen, 1, 3)); Log(world, time, "tour: click card 2"); });
            Step(7, 12f, () => Log(world, time, $"tour: after click, cards open = {ArenaProgressionSystem.IsUpgradeOpen(world)} (expected False)"));
            if (_tourStep == 8 && state == "playing" && time < 13f && TryGetPlayer(world, out var p2, out var s2)) { Fight(world, time, input, p2, s2); return; }
            Step(8, 13f, () => { input.ReleaseAll(); input.MousePosition = ParkedMouse; input.Tap(Keys.Escape); Log(world, time, "tour: pause"); });
            Step(9, 15.5f, () => input.Tap(Keys.Escape));
            Step(10, 16.2f, () => { VectorScreenTour.Open(world, "sandbox"); Log(world, time, "tour: sandbox enemies"); });
            Step(11, 17.4f, () => input.Tap(Keys.Right));
            Step(12, 17.9f, () => input.Tap(Keys.Down));
            Step(13, 19f, () => { VectorScreenTour.Open(world, "sandbox-upgrades"); Log(world, time, "tour: sandbox upgrades"); });
            Step(14, 19.6f, () => input.Tap(Keys.Right));
            Step(15, 20.0f, () => input.Tap(Keys.Right));
            Step(16, 20.4f, () => input.Tap(Keys.Down));
            Step(17, 20.8f, () => input.Tap(Keys.Right));
            Step(18, 21.4f, () => input.Tap(Keys.Up));
            Step(19, 22.2f, () => { input.Tap(Keys.Escape); Log(world, time, "tour: pause over sandbox (sandbox menu must hide)"); });
            Step(20, 23.6f, () => { ClickAt(input, UIMenuGeometry.PauseButton(Screen, 2)); Log(world, time, "tour: pause > main menu"); });
            Step(21, 24.4f, () =>
            {
                bool shown = false;
                foreach (var e in world.Query<ECS_Base.Mechanics.UI.Components.UISelectionMenuComponent, ArenaDebugMenuComponent>())
                    shown |= world.GetComponent<ECS_Base.Mechanics.UI.Components.UISelectionMenuComponent>(e).Visible;
                Log(world, time, $"tour: home, sandbox menu visible = {shown} (expected False)");
                input.MousePosition = ParkedMouse;
            });
            Step(22, 25.4f, () => ClickAt(input, UIMenuGeometry.HomeEntry(Screen, 0)));
            Step(23, 26.6f, () => ClickAt(input, UIMenuGeometry.LoadoutLaunch(Screen)));
            Step(24, 28.4f, () => { VectorScreenTour.Open(world, "gameover"); Log(world, time, "tour: game over"); });
            Step(25, 30f, () => input.MousePosition = UIScaling.MenuToScreen(UIArcadeMenuGeometry.RunCompleteButton(Screen, 0).Center.ToVector2()));
            if (_tourStep == 24 && state == "playing" && TryGetPlayer(world, out var p3, out var s3)) Fight(world, time, input, p3, s3);
        }

        private static string SandboxSummary(World world)
        {
            if (!ArenaSandboxTools.TryGet(world, out _, out var s)) return "no sandbox";
            bool invincible = false;
            foreach (var p in world.Query<PlayerComponent, StatsComponent>()) invincible = world.GetComponent<StatsComponent>(p).InvulnerableOverride;
            int enemies = world.Query<ArenaEnemyComponent>().Count();
            return $"active={s.Active} page={s.Page} menu={s.MenuOpen} placing={s.Placing} count=x{ArenaSandboxTools.SpawnCount(s)} cursor={s.SpawnAtCursor} hard={s.HardMode} " +
                   $"invincible={s.Invincible}/{invincible} noCooldowns={s.NoCooldowns}/{ECS_Base.Mechanics.Combat.Components.CooldownOverride.IsActive(world)} " +
                   $"frozen={s.FreezeEnemies}/{ArenaEnemyAi.IsSuspended(world)} wave={ArenaSandboxTools.CurrentWave(world)} enemies={enemies} status=\"{s.Status}\"";
        }

        /// <summary>"screens-sandbox": every sandbox page through real input (keys, clicks on the drawn rows and cards).</summary>
        private void SandboxTour(World world, string state, float time, BotInput input)
        {
            var panel = UIMenuGeometry.SandboxPanel;
            void Step(int step, float at, Action action) { if (_tourStep == step && time >= at) { action(); _tourStep++; } }
            void Note(string what) => Log(world, time, $"sandbox: {what} | {SandboxSummary(world)}");
            void ToolRow(int page, int row, int side = 0)
            {
                var rect = UIMenuGeometry.SettingsRow(panel, ArenaDebugSystem.ToolSections(page), row);
                ClickAt(input, side == 0 ? rect : UIMenuGeometry.SettingsArrow(rect, side));
            }
            int roles = Enum.GetValues(typeof(ArenaEnemyRole)).Length;
            int gridCount = ArenaDebugSystem.EntryCount(ArenaDebugSystem.SpawnGridPage);
            // Kills level the ship up: take the card and carry on (the sandbox menu is hidden over the cards).
            if (state == "upgrade") { input.ReleaseAll(); if (time >= _nextMenuAction) { input.Tap(Keys.Enter); _nextMenuAction = time + .8f; } return; }
            // M reopens the page last used; BACK (DEL) goes up one page and selects the row it came from.
            Step(0, .8f, () => { ClickAt(input, UIMenuGeometry.HomeSandbox(Screen)); Note("home > SANDBOX"); });
            Step(1, 2.2f, () => { input.MousePosition = ParkedMouse; input.Tap(Keys.M); });       // hub
            Step(2, 2.8f, () => ClickAt(input, UIMenuGeometry.ListRow(panel, 1)));                // PLAYER
            Step(3, 3.6f, () => ToolRow(ArenaDebugSystem.PlayerPage, 0));                         // INVINCIBLE (row click)
            Step(4, 4.2f, () => { input.MousePosition = ParkedMouse; input.Tap(Keys.Down); });
            Step(5, 4.6f, () => input.Tap(Keys.Enter));                                           // NO COOLDOWNS (keys)
            Step(6, 5.2f, () => { Note("PLAYER: invincible + no cooldowns"); input.Tap(Keys.Delete); });
            Step(7, 5.8f, () => input.Tap(Keys.Up));
            Step(8, 6.4f, () => input.Tap(Keys.Enter));                                           // SPAWN
            Step(9, 7.0f, () => input.Tap(Keys.Right));                                           // count x5
            Step(10, 7.6f, () => ToolRow(ArenaDebugSystem.SpawnPage, 1, 1));                      // SPAWN AT > CURSOR (arrow)
            Step(11, 8.2f, () => ToolRow(ArenaDebugSystem.SpawnPage, 2));                         // HARD MODE ON
            Step(12, 8.8f, () => { Note("SPAWN: x5, cursor, hard mode"); ToolRow(ArenaDebugSystem.SpawnPage, 3); }); // CHOOSE
            Step(13, 9.6f, () => ClickAt(input, UIMenuGeometry.GridCard(panel, (int)ArenaEnemyRole.Shooter, gridCount, UIMenuGeometry.SandboxSpawnColumns)));
            Step(14, 10.2f, () => { input.MousePosition = WorldToScreen(world, new Vector2(720, 130)); Note("placing (menu closed)"); });
            Step(15, 10.8f, () => input.Click(WorldToScreen(world, new Vector2(720, 130))));
            Step(16, 11.4f, () => input.MousePosition = WorldToScreen(world, new Vector2(230, 410)));
            Step(17, 12.0f, () => input.Click(WorldToScreen(world, new Vector2(230, 410))));
            Step(18, 12.8f, () => input.Tap(Keys.Delete));                                        // stop placing
            Step(19, 13.4f, () => { Note("placed two batches, stopped"); input.MousePosition = ParkedMouse; input.Tap(Keys.M); }); // grid again
            Step(20, 14.2f, () => ClickAt(input, UIMenuGeometry.GridCard(panel, roles + (int)ArenaBossKind.King, gridCount, UIMenuGeometry.SandboxSpawnColumns)));
            Step(21, 15.0f, () => { input.MousePosition = ParkedMouse; Note("THE KING summoned"); input.Tap(Keys.Delete); });
            Step(22, 15.6f, () => input.Tap(Keys.Delete));                                        // hub
            Step(23, 16.2f, () => ClickAt(input, UIMenuGeometry.ListRow(panel, 4)));              // ARENA
            Step(24, 17.0f, () => ToolRow(ArenaDebugSystem.ArenaPage, 0));                        // FREEZE ON
            Step(25, 17.6f, () => { input.MousePosition = ParkedMouse; Note("ARENA: frozen"); input.Tap(Keys.M); });
            if (_tourStep == 26 && time < 21f && state == "playing" && TryGetPlayer(world, out var p1, out var s1)) { Fight(world, time, input, p1, s1); return; }
            Step(26, 21f, () => { input.ReleaseAll(); input.MousePosition = ParkedMouse; input.Tap(Keys.M); }); // ARENA again
            Step(27, 21.8f, () => ToolRow(ArenaDebugSystem.ArenaPage, 2));                        // NEXT BOSS PHASE
            Step(28, 22.6f, () => { Note("next boss phase"); ToolRow(ArenaDebugSystem.ArenaPage, 0); }); // FREEZE OFF
            Step(29, 23.2f, () => ToolRow(ArenaDebugSystem.ArenaPage, 3, 1));                     // WAVE +1
            Step(30, 23.6f, () => ToolRow(ArenaDebugSystem.ArenaPage, 3, 1));                     // WAVE +1
            Step(31, 24.2f, () => { input.MousePosition = ParkedMouse; Note("unfrozen, wave +2"); input.Tap(Keys.M); });
            if (_tourStep == 32 && time < 29f && state == "playing" && TryGetPlayer(world, out var p2, out var s2)) { Fight(world, time, input, p2, s2); return; }
            Step(32, 29f, () => { input.ReleaseAll(); input.MousePosition = ParkedMouse; input.Tap(Keys.M); });
            Step(33, 29.8f, () => ToolRow(ArenaDebugSystem.ArenaPage, 1));                        // CLEAR
            Step(34, 30.4f, () => { input.MousePosition = ParkedMouse; Note("cleared"); });
            Step(35, 31.4f, () => input.Tap(Keys.M));
            Step(36, 32.0f, () => Note("menu closed"));
        }

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            string state = ArenaMetaSystem.IsHomeOpen(world) ? "home"
                : ArenaProgressionSystem.IsUpgradeOpen(world) ? "upgrade"
                : ArenaRunSystem.IsGameOver(world) ? "game over"
                : ArenaFinale.IsModalOpen(world) ? "finale"
                : ArenaPauseSystem.IsPaused(world) ? "paused"
                : "playing";
            if (state != _lastState) { Log(world, time, $"state: {state}"); _lastState = state; _offerStep = 0; }
            foreach (var line in _scenario.ApplyEarly()) Log(world, time, line);
            foreach (var line in _scenario.ApplyRoutes(world)) Log(world, time, line);
            WarpToBoss(world, state, time);
            if ((_tutorial || _scenario.QueueTutorial) && !_tutorialQueued) { ArenaTutorial.RequestReplay(); _tutorialQueued = true; Log(world, time, "tutorial queued"); }

            // The sandboxed saves may or may not have seen the tutorial: only the "tutorial" bot plays it, the rest skip.
            if (state == "playing" && !_tutorial && TutorialSequenceSystem.IsRunning(world))
            {
                if (time >= _nextSkip) { input.Tap(Keys.Tab); _nextSkip = time + .5f; Log(world, time, "skip tutorial"); }
                return;
            }

            if (_settingsTour) { SettingsTour(time, input); return; }
            if (_recordsTour) { RecordsTour(time, input); return; }
            if (_screensTour) { FrontEndTour(world, time, input); return; }
            if (_codexTour) { CodexTour(world, time, input); return; }
            if (_codexPlay && time >= CodexPlayStart) { CodexAfterPlay(world, time, input); return; }
            if (_allTour)
            {
                if (time < AllTourFrontEnd) { FrontEndTour(world, time, input, 1.4f); return; }
                if (!_allTourReset)
                {
                    _allTourReset = true; _tourStep = 0;
                    ArenaStorySystem.ReturnToHome(world);
                    foreach (var e in world.Query<ArenaMetaProgressionComponent>().ToList())
                    {
                        var m = world.GetComponent<ArenaMetaProgressionComponent>(e);
                        m.HomeOpen = true; m.FrontEndScreen = 0; m.MenuHistoryCount = 0; m.MenuSelection = 0;
                        world.AddComponent(e, m);
                    }
                    Log(world, time, "screens-all: back home for the in-run tour");
                }
                PlayTour(world, state, time - AllTourFrontEnd, input);
                return;
            }
            if (_playTour) { PlayTour(world, state, time, input); return; }
            if (_sandboxTour) { SandboxTour(world, state, time, input); return; }
            if (_screenKey != null && (VectorScreenTour.IsFrontEnd(_screenKey) || state != "home" && state != "game over" || _screenOpened))
            {
                if (SingleScreen(world, state, time, input)) return;
            }
            if (_routeMapTour) { RouteMapTour(world, time, input); return; }
            if (_storyFlow) { StoryFlowTour(world, time, input); return; }
            if (_printerTabs) { PrinterTabsTour(world, time, input); return; }
            if (_storySelect && _storyStep < 14) { if (state != "playing") { StorySelectTour(world, time, input); return; } }
            if (_storyMission >= 0 && !_storyStarted)
            {
                input.ReleaseAll();
                if (time > .8f) StartStoryMission(world, time);
                return;
            }

            if (state != "playing")
            {
                input.ReleaseAll();
                if (time < _nextMenuAction) return;
                switch (state)
                {
                    case "home" when IsStoryBot:
                        // Story screens: Enter through debrief / cards / briefing; LAUNCH on the loadout.
                        int screen = 0;
                        foreach (var m in world.Query<ArenaMetaProgressionComponent>()) { screen = world.GetComponent<ArenaMetaProgressionComponent>(m).FrontEndScreen; break; }
                        if (screen == 1) ClickAt(input, UIMenuGeometry.LoadoutLaunch(Screen)); else input.Tap(Keys.Enter);
                        Log(world, time, $"story: menu screen {screen}");
                        _nextMenuAction = time + 2.2f;
                        break;
                    case "home":
                        // Title: ARCADE, then LAUNCH (window pixels at 1280x720).
                        if (_homeClicks++ % 2 == 0) ClickAt(input, UIMenuGeometry.HomeEntry(Screen, 0)); else ClickAt(input, ArenaMetaSystem.ArcadeLaunchRect);
                        _nextMenuAction = time + 1.6f;
                        break;
                    case "upgrade" when _offers && _offerStep < 4:
                        // A beat to read the cards (the opening input lockout), REROLL [R], then point at the middle card and
                        // BANISH it [X], then take a card.
                        if (_offerStep == 0) { }
                        else if (_offerStep == 1) { input.Tap(Keys.R); Log(world, time, "offers: reroll"); }
                        else if (_offerStep == 2)
                        {
                            input.MousePosition = UIScaling.MenuToScreen(UIMenuGeometry.LevelUpCard(Screen, 1, ArenaProgressionSystem.CardCount(world, LevelUpState(world))).Center.ToVector2());
                            Log(world, time, "offers: pointing at card 2");
                        }
                        else { input.Tap(Keys.X); Log(world, time, "offers: banish"); }
                        _offerStep++;
                        _nextMenuAction = time + 1.3f;
                        break;
                    case "upgrade":
                        // An EVOLVED card is on offer: point at it first (hover selects it, and the footage shows the card
                        // selected for a beat), then take it.
                        if (EvolutionOnOffer(world, out string evolution))
                        {
                            var cardCenter = UIScaling.MenuToScreen(UIMenuGeometry.LevelUpCard(Screen, 0, ArenaProgressionSystem.CardCount(world, LevelUpState(world))).Center.ToVector2());
                            if (Vector2.DistanceSquared(input.MousePosition, cardCenter) > 4f)
                            {
                                input.MousePosition = cardCenter;
                                Log(world, time, $"evolved card on offer: {evolution}, pointing at it");
                                _nextMenuAction = time + 1.2f;
                                break;
                            }
                            Log(world, time, $"taking evolution {evolution}");
                        }
                        input.Tap(Keys.Enter);
                        _nextMenuAction = time + .8f;
                        break;
                    case "finale":
                    {
                        // RUN COMPLETE: continue; CASH OUT / LOOP: move to LOOP (or stay on CASH OUT); modifier: move once, then pick.
                        ArenaFinale.TryGet(world, out _, out var finale);
                        if (finale.Stage == ArenaFinaleStage.Choice && !_finaleCashOut && finale.Selection == 0) { input.Tap(Keys.Right); Log(world, time, "finale: LOOP"); }
                        else if (finale.Stage == ArenaFinaleStage.Pick && _finaleStep++ % 2 == 0) { input.Tap(Keys.Right); Log(world, time, "finale: browsing modifiers"); }
                        else { input.Tap(Keys.Enter); Log(world, time, $"finale: confirm on {finale.Stage}"); }
                        _nextMenuAction = time + 1.6f;
                        break;
                    }
                    case "paused":
                        input.Tap(Keys.Escape);
                        _nextMenuAction = time + 1f;
                        break;
                    default:
                        input.Tap(Keys.Enter);
                        ClickAt(input, UIArcadeMenuGeometry.RunCompleteButton(Screen, 0));
                        _nextMenuAction = time + 1.5f;
                        break;
                }
                return;
            }

            if (!TryGetPlayer(world, out var player, out Vector2 self)) { input.ReleaseAll(); return; }
            foreach (var line in _scenario.Step(world, player, self, time)) Log(world, time, line);
            if (_tutorial && TutorialSequenceSystem.IsRunning(world)) { PlayTutorial(world, time, input, player, self); return; }
            if (IsStoryBot && ArenaStorySystem.IsActive(world) && TryStoryGoal(world, self, out var goal, out bool shootGoal))
            {
                StoryFight(world, time, input, player, self, goal, shootGoal);
                return;
            }
            Fight(world, time, input, player, self);
        }

        /// <summary>Does what each tutorial step asks, after a short pause so the prompt is readable in the footage.</summary>
        private void PlayTutorial(World world, float time, BotInput input, Entity player, Vector2 self)
        {
            string step = TutorialSequenceSystem.CurrentStepId(world);
            if (step != _tutorialStep) { _tutorialStep = step; _tutorialStepStart = time; Log(world, time, $"tutorial step: {step}"); }
            float onStep = time - _tutorialStepStart;
            var controls = VectorControls.Map;
            _pressToggle = !_pressToggle;
            switch (step)
            {
                case ArenaTutorial.Move:
                    // Loops around the arena centre.
                    float angle = time * 1.7f;
                    input.Hold(controls, VectorControls.MoveRight, onStep > .6f && MathF.Cos(angle) > .3f);
                    input.Hold(controls, VectorControls.MoveLeft, onStep > .6f && MathF.Cos(angle) < -.3f);
                    input.Hold(controls, VectorControls.MoveDown, onStep > .6f && MathF.Sin(angle) > .3f);
                    input.Hold(controls, VectorControls.MoveUp, onStep > .6f && MathF.Sin(angle) < -.3f);
                    break;
                case ArenaTutorial.Secondary:
                    Fight(world, time, input, player, self);
                    input.Hold(controls, VectorControls.Fire, false);
                    input.Hold(controls, VectorControls.Secondary, onStep > 1.2f);
                    break;
                case ArenaTutorial.Dash:
                    Fight(world, time, input, player, self);
                    input.Hold(controls, VectorControls.Fire, false);
                    if (onStep > 1.6f) input.Hold(controls, VectorControls.MoveRight, true);
                    input.Hold(controls, VectorControls.Dash, onStep > 1.6f && _pressToggle);
                    break;
                case ArenaTutorial.Ability:
                    Fight(world, time, input, player, self);
                    input.Hold(controls, VectorControls.Fire, false);
                    input.Hold(controls, VectorControls.Ability, onStep > 1.8f && _pressToggle);
                    break;
                default: // fire, good luck
                    Fight(world, time, input, player, self);
                    if (onStep < .8f) input.Hold(controls, VectorControls.Fire, false);
                    break;
            }
        }

        private void Fight(World world, float time, BotInput input, Entity player, Vector2 self)
        {
            if (world.TryGetComponent<StatsComponent>(player, out var stats))
            {
                if (_lastHealth >= 0f && stats.Health < _lastHealth) Log(world, time, $"player hit: {stats.Health:0.#}/{stats.MaxHealth:0.#}");
                _lastHealth = stats.Health;
            }

            // Nearest living enemy, plus a push away from anything crowding the player.
            Vector2 nearest = Vector2.Zero; float nearestDist = float.MaxValue; int enemies = 0;
            Vector2 crowd = Vector2.Zero;
            foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(enemy, out var es) && es.IsDead) continue;
                enemies++;
                Vector2 c = ArenaWorld.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value);
                float d = Vector2.Distance(c, self);
                if (d < nearestDist) { nearestDist = d; nearest = c; }
                if (d < 110f && d > .01f) crowd += (self - c) / d * (1f - d / 110f);
            }

            // Sidestep enemy shots that are heading at us.
            Vector2 dodge = Vector2.Zero;
            foreach (var shot in world.Query<ArenaProjectileComponent, PositionComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(shot);
                if (projectile.IsPlayerOwned) continue;
                Vector2 rel = self - world.GetComponent<PositionComponent>(shot).Value;
                float dist = rel.Length();
                if (dist > 150f || Vector2.Dot(rel, projectile.Direction) <= 0f) continue;
                Vector2 side = new Vector2(-projectile.Direction.Y, projectile.Direction.X);
                float sign = Vector2.Dot(rel, side) >= 0f ? 1f : -1f;
                dodge += side * sign * (1f - dist / 150f) * 2f;
            }

            if (time >= _nextStrafeFlip) { _strafeSign = -_strafeSign; _nextStrafeFlip = time + 2.2f; }
            Vector2 move = Vector2.Zero;
            if (enemies > 0)
            {
                Vector2 away = nearestDist > .01f ? (self - nearest) / nearestDist : Vector2.UnitX;
                if (nearestDist < 170f) move += away;
                else if (nearestDist > 320f) move -= away;
                move += new Vector2(-away.Y, away.X) * _strafeSign * .8f;
            }
            if (_reckless) move = nearestDist < float.MaxValue && enemies > 0 ? nearest - self : Vector2.Zero;
            else move += crowd * 2.2f + dodge;
            // HEALTH DROPS prototype: a hurt ship goes for a repair capsule in reach (footage of the pickup).
            if (!_reckless && world.TryGetComponent<StatsComponent>(player, out var botStats) && botStats.Health < botStats.MaxHealth)
                foreach (var capsule in world.Query<ECS_Base.Mechanics.Pickups.Components.HealPickupComponent, PositionComponent>())
                {
                    Vector2 toCapsule = world.GetComponent<PositionComponent>(capsule).Value - self;
                    if (toCapsule.Length() > 420f || toCapsule.LengthSquared() < 1f) continue;
                    move += Vector2.Normalize(toCapsule) * 2.6f;
                    break;
                }
            if (ArenaRewrite.IsOn(world)) TrackRewriteAllies(world, time, player);
            // PROTOTYPE REWRITE: walk up to a rewritable enemy (without shooting it) and hold REWRITE until it switches.
            // Story boss fights (M14 guards, M15 ring fragments and the pinned core): the mission's rewrite objective first.
            Entity storyTarget = IsStoryBot && ArenaStorySystem.IsActive(world) && ArenaRewrite.IsOn(world) ? StoryRewriteTarget(world, self) : null;
            bool rewriting = (enemies > 0 || storyTarget != null) && !_reckless && ArenaRewrite.IsOn(world) && RewriteStep(world, time, player, self, dodge, ref move, storyTarget);
            // An enemy channel on one of our allies (M15 SPLIT core): shoot the caster to break it.
            var fightCaster = IsStoryBot ? ChannelingCaster(world) : null;
            if (fightCaster != null && !_casterLogged) { _casterLogged = true; Log(world, time, "enemy channel on an ally: shooting the caster"); }

            // PROTOTYPE GRAZE: now and then dash straight through a shot coming at us (it counts as a graze), so the
            // meter fills naturally in the footage. Overrides the walk for the dash itself.
            int dashThroughFrame = enemies > 0 && !_reckless && !rewriting ? DashThroughStep(world, time, player, self, ref move) : -1;

            // Stay off the walls.
            Rectangle bounds = ArenaWorld.NavigationBounds(world);
            const float margin = 90f;
            if (self.X < bounds.Left + margin) move.X += 1.5f;
            if (self.X > bounds.Right - margin) move.X -= 1.5f;
            if (self.Y < bounds.Top + margin) move.Y += 1.5f;
            if (self.Y > bounds.Bottom - margin) move.Y -= 1.5f;

            // Press whatever the (possibly customised) bindings say, not hardcoded WASD/Space.
            var controls = VectorControls.Map;
            input.Hold(controls, VectorControls.MoveLeft, move.X < -.3f);
            input.Hold(controls, VectorControls.MoveRight, move.X > .3f);
            input.Hold(controls, VectorControls.MoveUp, move.Y < -.3f);
            input.Hold(controls, VectorControls.MoveDown, move.Y > .3f);

            if (enemies > 0) input.MousePosition = WorldToScreen(world, nearest);
            if (fightCaster != null) input.MousePosition = WorldToScreen(world, ArenaWorld.GetCenter(world, fightCaster, world.GetComponent<PositionComponent>(fightCaster).Value));
            // Every few seconds fire the secondary instead (holding primary blocks it), so its recharge shows on the HUD.
            bool secondary = enemies > 0 && !_passive && time % 6f > 5.3f;
            bool fire = enemies > 0 && (!_passive || time % 3f < 1.1f) && !secondary;
            if (rewriting) { secondary = false; fire = false; }
            if (fightCaster != null && !(rewriting && _rewriteHold)) { secondary = false; fire = true; }
            input.Hold(controls, VectorControls.Rewrite, rewriting && _rewriteHold);
            input.Hold(controls, VectorControls.Fire, fire);
            input.Hold(controls, VectorControls.Secondary, secondary);
            // Ability whenever something is near (alternate frames make a fresh press), a dash when something is very close.
            _frame++;
            input.Hold(controls, VectorControls.Ability, !_passive && !rewriting && enemies > 0 && nearestDist < 260f && _frame % 2 == 0);
            bool dashHeld = dashThroughFrame >= 0 ? dashThroughFrame == 1 : !_passive && !rewriting && crowd.Length() > .7f && _frame % 2 == 0;
            if (_dashDemo && enemies > 0) DashDemo(time, input, controls, self, nearest, ref dashHeld);
            input.Hold(controls, VectorControls.Dash, dashHeld);

            // ECHOES: log echo count and charge changes (footage notes).
            int echoes = world.Query<ECS_Base.Mechanics.Echoes.Components.EchoPlaybackComponent>().Count();
            if (echoes != _echoesLogged) { _echoesLogged = echoes; Log(world, time, $"echoes alive: {echoes}"); }
            if (world.TryGetComponent<ECS_Base.Mechanics.Echoes.Components.EchoChargeComponent>(player, out var echoCharge) && (int)echoCharge.Charge != _echoChargeLogged)
            {
                _echoChargeLogged = (int)echoCharge.Charge;
                Log(world, time, $"echo charge {_echoChargeLogged}/{echoCharge.Threshold:0}");
            }

            if (time >= _nextReport)
            {
                _nextReport = time + 5f;
                Log(world, time, $"enemies={enemies} nearest={(enemies > 0 ? nearestDist : 0):0} hp={_lastHealth:0.#}" +
                                 (storyTarget != null ? $" story rewrite target #{storyTarget.Id} {Vector2.Distance(self, ArenaWorld.GetCenter(world, storyTarget, world.GetComponent<PositionComponent>(storyTarget).Value)):0} px" : ""));
                if (ArenaFeatures.TryGet(world, out _, out var features) && (ArenaFeatures.GrazeMode(world) != ArenaGrazeMode.Off || ArenaFeatures.IsWreckageOn(world)))
                {
                    int grazes = 0; float meter = 0f;
                    foreach (var grazer in world.Query<ECS_Base.Mechanics.Graze.Components.GrazerComponent>())
                    { var g = world.GetComponent<ECS_Base.Mechanics.Graze.Components.GrazerComponent>(grazer); grazes += g.TotalGrazes; meter = g.Meter; }
                    Log(world, time, $"features: grazes={grazes} meter={meter:0} payoffs={features.GrazePayoffs} wreckage={ECS_Base.Mechanics.Debris.Systems.DebrisSystem.Count(world)} blocked={features.WreckBlocks}");
                }
            }
        }

        /// <summary>Footage for the dash modules: a dash across the nearest enemy's line every 2 s, a fresh fire press 0.1 s in
        /// and a second dash press 0.35 s in (each does nothing without its module).</summary>
        private void DashDemo(float time, BotInput input, ECS_Base.Mechanics.Input.InputBindingMap controls, Vector2 self, Vector2 nearest, ref bool dashHeld)
        {
            dashHeld = false;
            if (time >= _dashDemoNext) { _dashDemoNext = time + 2f; _dashDemoFrame = 0; }
            if (_dashDemoFrame < 0 || _dashDemoFrame > 36) return;
            int frame = _dashDemoFrame++;
            Vector2 side = nearest - self;
            side = side.LengthSquared() > 1f ? Vector2.Normalize(new Vector2(-side.Y, side.X)) : Vector2.UnitX;
            if (_reckless) side = Vector2.Normalize(nearest - self + new Vector2(.01f, 0f));
            input.Hold(controls, VectorControls.MoveLeft, side.X < -.3f);
            input.Hold(controls, VectorControls.MoveRight, side.X > .3f);
            input.Hold(controls, VectorControls.MoveUp, side.Y < -.3f);
            input.Hold(controls, VectorControls.MoveDown, side.Y > .3f);
            dashHeld = frame == 0 || frame == 21;
            bool firing = !(frame >= 1 && frame < 6); // release, then a fresh press at 0.1 s
            input.Hold(controls, VectorControls.Fire, firing);
        }

        private int _echoesLogged, _echoChargeLogged;
        private float _nextDashThrough = 2f, _dashThroughStart = -1f;
        private int _dashThroughFrames, _dashThroughs;
        private Vector2 _dashThroughDirection;

        /// <summary>
        /// GRAZE bot (passive and default bots, graze on): when the dash is ready and an enemy shot is coming straight at
        /// us 40-95 px out, steer into it along the 8-way direction that lines up with it and dash (frame 0 releases the
        /// key, frame 1 presses it, then hold the direction ~.25 s). At most one every 1.6-3.2 s. Returns the frame of the
        /// manoeuvre, or -1 when not dashing through anything (normal play).
        /// </summary>
        private int DashThroughStep(World world, float time, Entity player, Vector2 self, ref Vector2 move)
        {
            if (ArenaFeatures.GrazeMode(world) == ArenaGrazeMode.Off) return -1;
            if (_dashThroughStart >= 0f)
            {
                if (time - _dashThroughStart > .25f) { _dashThroughStart = -1f; return -1; }
                move = _dashThroughDirection * 3f;
                return _dashThroughFrames++;
            }
            if (time < _nextDashThrough || !world.TryGetComponent<ArenaDashComponent>(player, out var dash) || dash.Cooldown > 0f || dash.IsDashing) return -1;
            foreach (var shot in world.Query<ArenaProjectileComponent, PositionComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(shot);
                if (projectile.IsPlayerOwned) continue;
                Vector2 toShot = ArenaHooks.Center(world, shot) - self;
                float distance = toShot.Length();
                if (distance < 40f || distance > 95f || Vector2.Dot(-toShot / distance, projectile.Direction) < .9f) continue;
                // The 8-way direction nearest the shot; only when that line passes close enough to hit it.
                float angle = MathF.Round(MathF.Atan2(toShot.Y, toShot.X) / (MathF.PI / 4f)) * (MathF.PI / 4f);
                Vector2 direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                if (MathF.Abs(direction.X * toShot.Y - direction.Y * toShot.X) > 11f) continue;
                _dashThroughDirection = direction;
                _dashThroughStart = time;
                _dashThroughFrames = 1;
                _nextDashThrough = time + 1.6f + (_dashThroughs++ % 3) * .8f;
                move = direction * 3f;
                Log(world, time, $"graze bot: dash through a shot ({distance:0} px)");
                return 0;
            }
            return -1;
        }

        private readonly HashSet<int> _rewriteAllies = new HashSet<int>();

        /// <summary>Footage notes: when a REWRITE ally leaves (killed, worn out or replaced; stdout says which) and when the prompt shows.</summary>
        private bool _rewritePromptShown;
        private void TrackRewriteAllies(World world, float time, Entity player)
        {
            var now = ArenaRewrite.Allies(world).Select(a => a.Id).ToHashSet();
            foreach (int gone in _rewriteAllies.Where(id => !now.Contains(id)).ToList()) Log(world, time, $"rewrite ally #{gone} gone (shatter)");
            _rewriteAllies.Clear();
            _rewriteAllies.UnionWith(now);
            bool prompt = ArenaRewrite.PromptTarget(world, player) != null;
            if (prompt && !_rewritePromptShown) Log(world, time, "rewrite prompt shown");
            _rewritePromptShown = prompt;
        }

        private bool _rewriteHold;
        private float _rewriteInRangeSince = -1f;
        private float _nextRewrite, _rewriteGiveUp = -1f;
        private int _rewritesLogged, _rewriteCancelsLogged;
        private string _channelNote = "none";

        /// <summary>
        /// REWRITE bot: picks the nearest rewritable enemy within reach, closes to ~70 px (sidestepping shots), holds
        /// REWRITE until the channel completes, then lets go and fights for a couple of seconds before the next one.
        /// Gives up on a target it cannot reach in 5 s. Returns false while it is not busy rewriting (normal fighting).
        /// </summary>
        private bool RewriteStep(World world, float time, Entity player, Vector2 self, Vector2 dodge, ref Vector2 move, Entity preferred = null)
        {
            if (!world.TryGetComponent<ECS_Base.Mechanics.Conversion.Components.ChannelComponent>(player, out var channel)) return false;
            if (channel.Completions != _rewritesLogged)
            {
                _rewritesLogged = channel.Completions;
                string what = string.Join("+", ArenaRewrite.Allies(world).Select(a => world.GetComponent<ArenaRewrittenComponent>(a).Role)) +
                              $" objects {ECS_Base.Mechanics.Conversion.Data.ObjectRewrite.Rewritten(world).Count}";
                Log(world, time, $"rewrite #{_rewritesLogged} complete: in play {what} (allies {ArenaRewrite.Allies(world).Count}, rewrites in play {ArenaRewrite.RewriteCount(world, player)})");
            }
            if (channel.Cancels != _rewriteCancelsLogged)
            {
                _rewriteCancelsLogged = channel.Cancels;
                Log(world, time, $"rewrite cancelled ({_rewriteCancelsLogged} so far; last target {_channelNote})");
            }
            if (channel.IsChanneling)
            {
                var locked = ECS_Base.Mechanics.Core.EntityLookup.Find(world, channel.TargetId);
                _channelNote = locked == null || !world.HasComponent<PositionComponent>(locked) ? "gone"
                    : $"#{locked.Id} {(world.TryGetComponent<ArenaEnemyComponent>(locked, out var le) ? le.Role.ToString() : "object")} " +
                      $"{Vector2.Distance(self, ArenaWorld.GetCenter(world, locked, world.GetComponent<PositionComponent>(locked).Value)):0} px, held {_rewriteHold}";
            }
            if (channel.AwaitRelease) { _rewriteHold = false; _nextRewrite = time + 2.5f; _rewriteGiveUp = -1f; return false; }

            Entity target = channel.IsChanneling ? ECS_Base.Mechanics.Core.EntityLookup.Find(world, channel.TargetId) : null;
            if (target != null && !world.HasComponent<PositionComponent>(target)) target = null;
            if (target == null && preferred != null && ArenaRewrite.IsRewritable(world, preferred) && world.HasComponent<PositionComponent>(preferred))
                target = preferred; // an objective: no waiting, no giving up
            else if (target == null)
            {
                if (time < _nextRewrite) { _rewriteHold = false; return false; }
                // Nearest within reach, preferring roles not already on our side (variety for the footage).
                var owned = ArenaRewrite.Allies(world).Select(a => world.GetComponent<ArenaRewrittenComponent>(a).Role).ToHashSet();
                float best = float.MaxValue;
                foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>())
                {
                    if (!ArenaRewrite.IsRewritable(world, enemy)) continue;
                    float d = Vector2.Distance(self, ArenaWorld.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value));
                    if (d > 340f) continue;
                    if (owned.Contains(world.GetComponent<ArenaEnemyComponent>(enemy).Role)) d += 200f;
                    if (d < best) { best = d; target = enemy; }
                }
                if (target == null) { _rewriteHold = false; return false; }
                if (_rewriteGiveUp < 0f) _rewriteGiveUp = time + 5f;
                else if (time > _rewriteGiveUp) { _rewriteGiveUp = -1f; _nextRewrite = time + 2f; _rewriteHold = false; return false; }
            }
            Vector2 at = ArenaWorld.GetCenter(world, target, world.GetComponent<PositionComponent>(target).Value);
            Vector2 offset = at - self;
            float distance = offset.Length();
            Vector2 toward = distance > .01f ? offset / distance : Vector2.UnitX;
            // Stand off a big body (the Chorus core) instead of ramming it: contact knocks the ship out of range.
            float radius = world.TryGetComponent<ArenaVisualComponent>(target, out var targetVisual) ? MathF.Max(targetVisual.BaseSize.X, targetVisual.BaseSize.Y) * .5f : 14f;
            float far = MathF.Max(70f, radius + 40f), near = MathF.Max(45f, radius + 22f);
            move = (distance > far ? toward * 1.3f : distance < near ? -toward : new Vector2(-toward.Y, toward.X) * .4f) + dodge;
            // In range: wait a beat before holding (a player reads the prompt first, and the footage shows it).
            bool inRange = distance < ArenaRewriteTuning.Range - 6f;
            if (!inRange) _rewriteInRangeSince = -1f;
            else if (_rewriteInRangeSince < 0f) _rewriteInRangeSince = time;
            _rewriteHold = channel.IsChanneling || (inRange && time - _rewriteInRangeSince >= .5f);
            return true;
        }
        /// <summary>The entity the channel is locked on, or null.</summary>
        private static Entity CurrentRewriteTarget(World world, Entity player) =>
            world.TryGetComponent<ECS_Base.Mechanics.Conversion.Components.ChannelComponent>(player, out var channel) && channel.IsChanneling
                ? ECS_Base.Mechanics.Core.EntityLookup.Find(world, channel.TargetId) : null;

        /// <summary>
        /// Story rewrite objectives, nearest first: a held shape (M1's waiting Chaser, M4's captives), a gate Shielder (M2) within 700 px,
        /// a rewritable object (M5's pylons) within 900 px. Null: rewrite opportunistically.
        /// </summary>
        private Entity StoryRewriteTarget(World world, Vector2 self)
        {
            Entity best = null; float bestDistance = float.MaxValue;
            void Consider(Entity e, float reach)
            {
                if (!ArenaRewrite.IsRewritable(world, e) || !world.HasComponent<PositionComponent>(e)) return;
                float d = Vector2.Distance(self, ArenaWorld.GetCenter(world, e, world.GetComponent<PositionComponent>(e).Value));
                if (d <= reach && d < bestDistance) { bestDistance = d; best = e; }
            }
            // A pinned boss (M8 ECHO's finish) before anything else.
            foreach (var e in world.Query<ECS_Base.Mechanics.Conversion.Components.RewriteFinishComponent>().ToList()) Consider(e, float.MaxValue);
            if (best != null) return best;
            foreach (var e in world.Query<ArenaHeldShapeComponent>().ToList()) Consider(e, float.MaxValue);
            if (best != null) return best;
            // M11: FALSE NOVA said "the left one": until something refused us, try the leftmost body (it is the real one:
            // the refusal is the beat), then only copies.
            var mind = world.Query<ECS_Base.Mechanics.Conversion.Components.RewriteRejectComponent, PositionComponent>().FirstOrDefault();
            if (mind != null && _rejected.Count == 0)
            {
                var cells = world.Query<ArenaBrainGhostComponent>().Where(g => world.HasComponent<ECS_Base.Mechanics.Conversion.Components.RewritableComponent>(g)).Append(mind).ToList();
                if (cells.Count > 1)
                {
                    var left = cells.OrderBy(e => ArenaWorld.GetCenter(world, e, world.GetComponent<PositionComponent>(e).Value).X).First();
                    Consider(left, 700f);
                    if (best != null) return best;
                }
            }
            foreach (var e in world.Query<ArenaBrainGhostComponent>().ToList()) if (_rejected.Count > 0) Consider(e, 500f);
            if (best != null) return best;
            // M14: the King's guards (each one pushes the walls back).
            foreach (var e in world.Query<ArenaThroneGuardComponent>().ToList()) Consider(e, 1200f);
            if (best != null) return best;
            // M10: a short Divider piece close by (turn it on the rest).
            foreach (var e in world.Query<ArenaWormSegmentComponent>().ToList()) Consider(e, 420f);
            if (best != null) return best;
            foreach (var e in world.Query<ArenaStoryGateGuardComponent>().ToList()) Consider(e, 700f);
            foreach (var e in world.Query<StoryWardenComponent>().ToList()) Consider(e, 1400f); // round 2 THE QUIET
            foreach (var e in ECS_Base.Mechanics.Conversion.Data.ObjectRewrite.Rewritable(world).ToList())
                if (!world.HasComponent<ArenaBrainGhostComponent>(e) || _rejected.Count > 0) Consider(e, 900f);
            if (best != null && _rejected.Contains(best.Id)) best = null;
            return best;
        }

        /// <summary>M11: bodies that refused our channel (shoot them, never rewrite them again).</summary>
        private readonly HashSet<int> _rejected = new();
        private int _rejectionsSeen;

        /// <summary>The enemy channel on one of our allies (M13 casters, M15 SPLIT core), or null.</summary>
        private static Entity ChannelingCaster(World world)
        {
            foreach (var caster in world.Query<ECS_Base.Mechanics.Conversion.Components.RewriteCasterComponent, PositionComponent>())
                if (world.GetComponent<ECS_Base.Mechanics.Conversion.Components.RewriteCasterComponent>(caster).IsChanneling) return caster;
            return null;
        }

        /// <summary>Sidestep enemy shots heading at us (the Arcade fight's dodge).</summary>
        private static Vector2 Dodge(World world, Vector2 self)
        {
            Vector2 dodge = Vector2.Zero;
            foreach (var shot in world.Query<ArenaProjectileComponent, PositionComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(shot);
                if (projectile.IsPlayerOwned) continue;
                Vector2 rel = self - world.GetComponent<PositionComponent>(shot).Value;
                float dist = rel.Length();
                if (dist > 150f || Vector2.Dot(rel, projectile.Direction) <= 0f) continue;
                Vector2 side = new Vector2(-projectile.Direction.Y, projectile.Direction.X);
                float sign = Vector2.Dot(rel, side) >= 0f ? 1f : -1f;
                dodge += side * sign * (1f - dist / 150f) * 2f;
            }
            return dodge;
        }

        /// <summary>
        /// Next Story objective: a living node or carrier to shoot, an uncaptured ring to stand in, the relay during a hold,
        /// or the exit. Nodes come first (gate generators sit in front of their gates).
        /// </summary>
        private static bool TryStoryGoal(World world, Vector2 self, out Vector2 goal, out bool shoot)
        {
            goal = Vector2.Zero; shoot = false;
            float best = float.MaxValue;
            // COURIER: stay just ahead of the courier so it keeps moving.
            foreach (var courier in world.Query<ArenaStoryCourierComponent, EscortPayloadComponent, PositionComponent>())
            {
                var payload = world.GetComponent<EscortPayloadComponent>(courier);
                Vector2 c = ArenaWorld.GetCenter(world, courier, world.GetComponent<PositionComponent>(courier).Value);
                Vector2 next = payload.NextWaypoint < payload.Path.Length ? payload.Path[payload.NextWaypoint] : c;
                Vector2 ahead = next - c;
                goal = c + (ahead.LengthSquared() > 1f ? Vector2.Normalize(ahead) * 90f : Vector2.Zero);
                return true;
            }
            // Round 2 SPLIT SIGNAL: the nearest half that nobody holds yet (an ally near us takes ours over).
            foreach (var ring in world.Query<StorySplitRingComponent, PositionComponent>())
            {
                var half = world.GetComponent<StorySplitRingComponent>(ring);
                if (half.Locked || half.HolderId >= 0) continue;
                Vector2 c = world.GetComponent<PositionComponent>(ring).Value + new Vector2(12f);
                float d = Vector2.Distance(c, self);
                if (d < best) { best = d; goal = c; }
            }
            if (best < float.MaxValue) return true;
            // REWRITE objectives first: a caged captive or M1's waiting Chaser (walk up to it; never shoot it).
            if (ArenaRewrite.IsOn(world))
                foreach (var held in world.Query<ArenaHeldShapeComponent, ArenaEnemyComponent, PositionComponent>())
                {
                    Vector2 c = ArenaWorld.GetCenter(world, held, world.GetComponent<PositionComponent>(held).Value);
                    float d = Vector2.Distance(c, self);
                    if (d < best) { best = d; goal = c; }
                }
            if (best < float.MaxValue) return true;
            foreach (var node in world.Query<ArenaStoryDestructibleNodeComponent, PositionComponent, StatsComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(node);
                if (world.HasComponent<ECS_Base.Mechanics.Conversion.Components.RewrittenObjectComponent>(node)) continue; // already ours
                // Rewritable nodes (M9 anchors, M10 generators): walk up and rewrite, don't shoot (shot first if not).
                bool rewrite = ArenaRewrite.IsOn(world) && world.HasComponent<ECS_Base.Mechanics.Conversion.Components.RewritableComponent>(node);
                if (stats.IsDead || stats.Health <= 0f || (stats.IsProtected && !rewrite)) continue; // locked anchors wait their turn
                Vector2 c = ArenaWorld.GetCenter(world, node, world.GetComponent<PositionComponent>(node).Value);
                float d = Vector2.Distance(c, self);
                if (d < best) { best = d; goal = c; shoot = !rewrite; }
            }
            foreach (var pod in world.Query<ArenaStoryCarrierComponent, PositionComponent, StatsComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(pod);
                if (stats.IsDead || stats.Health <= 0f) continue;
                Vector2 c = ArenaWorld.GetCenter(world, pod, world.GetComponent<PositionComponent>(pod).Value);
                float d = Vector2.Distance(c, self);
                if (d < best) { best = d; goal = c; shoot = true; }
            }
            if (best < float.MaxValue) return true;
            foreach (var zone in world.Query<UplinkZoneComponent, PositionComponent>())
            {
                if (world.GetComponent<UplinkZoneComponent>(zone).IsCaptured) continue;
                Vector2 c = world.GetComponent<PositionComponent>(zone).Value + new Vector2(12f);
                float d = Vector2.Distance(c, self);
                if (d < best) { best = d; goal = c; }
            }
            if (best < float.MaxValue) return true;
            // Route markers (FALSE SIGNAL): the nearest one not reached yet.
            foreach (var marker in world.Query<StoryWaypointComponent, PositionComponent>())
            {
                if (world.GetComponent<StoryWaypointComponent>(marker).Reached) continue;
                Vector2 c = world.GetComponent<PositionComponent>(marker).Value;
                float d = Vector2.Distance(c, self);
                if (d < best) { best = d; goal = c; }
            }
            if (best < float.MaxValue) return true;
            foreach (var exit in world.Query<ArenaStoryExitBeaconComponent, PositionComponent>())
            {
                goal = world.GetComponent<PositionComponent>(exit).Value + new Vector2(24f);
                return true;
            }
            foreach (var relay in world.Query<ArenaStoryRelayComponent, PositionComponent>())
            {
                goal = world.GetComponent<PositionComponent>(relay).Value + new Vector2(12f);
                return true;
            }
            return false; // e.g. the Watcher: fight normally
        }

        /// <summary>Head for the goal along the navigation field, hold back from lasers that are on or about to be, shoot what is in the way.</summary>
        private void StoryFight(World world, float time, BotInput input, Entity player, Vector2 self, Vector2 goal, bool shootGoal)
        {
            if (world.TryGetComponent<StatsComponent>(player, out var stats))
            {
                if (_lastHealth >= 0f && stats.Health < _lastHealth) Log(world, time, $"player hit: {stats.Health:0.#}/{stats.MaxHealth:0.#}");
                _lastHealth = stats.Health;
            }
            // M11: a refused channel marks that body as the real one.
            if (world.TryGetComponent<ECS_Base.Mechanics.Conversion.Components.ChannelComponent>(player, out var seen) && seen.Rejections != _rejectionsSeen)
            {
                _rejectionsSeen = seen.Rejections;
                foreach (var e in world.Query<ECS_Base.Mechanics.Conversion.Components.RewriteRejectComponent>()) _rejected.Add(e.Id);
                Log(world, time, "rewrite REJECTED: that one is the real False Mind, shooting it");
            }
            // A REWRITE objective far away: travel to it like any goal (pathing, shooting other things), rewrite when close.
            bool rewriteOn = ArenaRewrite.IsOn(world);
            var objectiveTarget = rewriteOn ? StoryRewriteTarget(world, self) : null;
            int objectiveId = objectiveTarget?.Id ?? -1;
            if (objectiveId != _lastObjectiveId)
            {
                _lastObjectiveId = objectiveId;
                if (objectiveTarget != null)
                {
                    string kind = world.HasComponent<HazardLaserComponent>(objectiveTarget) ? "laser"
                        : world.HasComponent<ECS_Base.Mechanics.Conversion.Components.RewriteFinishComponent>(objectiveTarget) ? "pinned boss"
                        : world.HasComponent<ArenaWormSegmentComponent>(objectiveTarget) ? "divider piece"
                        : world.HasComponent<ArenaHeldShapeComponent>(objectiveTarget) ? "held shape" : "object";
                    Vector2 c = ArenaWorld.GetCenter(world, objectiveTarget, world.GetComponent<PositionComponent>(objectiveTarget).Value);
                    Log(world, time, $"rewrite objective: {kind} at ({c.X:0},{c.Y:0}), {Vector2.Distance(c, self):0} px");
                }
            }
            bool lockedOn = rewriteOn && CurrentRewriteTarget(world, player) != null;
            if (objectiveTarget != null && !lockedOn)
            {
                Vector2 at = ArenaWorld.GetCenter(world, objectiveTarget, world.GetComponent<PositionComponent>(objectiveTarget).Value);
                // A laser emitter sits on a wall: head for a spot beside its beam, a little way out.
                if (world.TryGetComponent<HazardLaserComponent>(objectiveTarget, out var emitter))
                {
                    Vector2 down = emitter.End - emitter.Start;
                    down = down.LengthSquared() > .01f ? Vector2.Normalize(down) : Vector2.UnitY;
                    Vector2 side = new Vector2(-down.Y, down.X);
                    if (Vector2.Dot(self - emitter.Start, side) < 0f) side = -side;
                    at = emitter.Start + down * 45f + side * 55f;
                }
                if (Vector2.Distance(at, self) > 240f) { goal = at; shootGoal = false; objectiveTarget = null; }
            }
            Vector2 move = goal - self;
            float goalDistance = move.Length();
            if (shootGoal && goalDistance < 230f) move = Vector2.Zero; // close enough to shoot it
            if (move.LengthSquared() > 1f && NavigationFieldSystem.TryGetField(world, out var field))
                move = field.SteerToward(self, goal, move, 16f);
            // Lasers: if a beam is on (or warning) and close, back off along its normal instead of walking in.
            var rewritingLaser = CurrentRewriteTarget(world, player) ?? objectiveTarget;
            foreach (var laserEntity in world.Query<HazardLaserComponent>())
            {
                var laser = world.GetComponent<HazardLaserComponent>(laserEntity);
                if (!laser.IsActive && !laser.IsWarning) continue;
                if (laser.Rewritten) continue; // ours: it burns them, not us
                if (rewritingLaser != null && rewritingLaser.Id == laserEntity.Id)
                {
                    // Rewriting its emitter: stay beside it, but never on the beam itself.
                    Vector2 line = laser.End - laser.Start;
                    float u = line.LengthSquared() > .01f ? MathHelper.Clamp(Vector2.Dot(self - laser.Start, line) / line.LengthSquared(), 0f, 1f) : 0f;
                    Vector2 off = self - (laser.Start + line * u);
                    if (off.Length() < 32f && off.LengthSquared() > .01f) move = Vector2.Normalize(off);
                    continue;
                }
                Vector2 ab = laser.End - laser.Start;
                float t = ab.LengthSquared() > .01f ? MathHelper.Clamp(Vector2.Dot(self - laser.Start, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
                Vector2 away = self - (laser.Start + ab * t);
                if (away.Length() < 70f && away.LengthSquared() > .01f) move = Vector2.Normalize(away);
            }
            // COLLAPSE: get off flashing or fallen floor first.
            var tiles = world.Query<CollapsingFloorTileComponent>().Select(e => world.GetComponent<CollapsingFloorTileComponent>(e)).ToList();
            if (tiles.Count > 0 && CollapsingFloorSystem.StateUnder(tiles, self) != FloorTileState.Solid)
            {
                Vector2 safe = CollapsingFloorSystem.SafePoint(tiles, self) - self;
                if (safe.LengthSquared() > 1f) move = Vector2.Normalize(safe);
            }
            // REWRITE (Story always has it after M1's handover): objective targets first (held shapes, M2's gate Shielders,
            // M5's pylons), otherwise now and then the nearest rewritable enemy.
            bool rewriting = false;
            if (rewriteOn)
            {
                TrackRewriteAllies(world, time, player);
                Vector2 dodge = Dodge(world, self);
                Vector2 rewriteMove = move;
                // Opportunistic rewrites only with no ally out (the run keeps moving toward its goal).
                if (objectiveTarget != null || lockedOn || ArenaRewrite.Allies(world).Count == 0)
                    rewriting = RewriteStep(world, time, player, self, dodge, ref rewriteMove, objectiveTarget);
                if (rewriting)
                {
                    move = rewriteMove;
                    var lockOn = CurrentRewriteTarget(world, player) ?? objectiveTarget; // around walls, not into them
                    if (lockOn != null && NavigationFieldSystem.TryGetField(world, out var navigation))
                    {
                        Vector2 at = ArenaWorld.GetCenter(world, lockOn, world.GetComponent<PositionComponent>(lockOn).Value);
                        if (Vector2.Distance(at, self) > 90f) move = navigation.SteerToward(self, at, move, 16f);
                    }
                    // Rewriting a laser's emitter: keep to its side of the beam (the beam is on half the time).
                    if (lockOn != null && world.TryGetComponent<HazardLaserComponent>(lockOn, out var beam) && !beam.Rewritten)
                    {
                        Vector2 line = beam.End - beam.Start;
                        float u = line.LengthSquared() > .01f ? MathHelper.Clamp(Vector2.Dot(self - beam.Start, line) / line.LengthSquared(), 0f, 1f) : 0f;
                        Vector2 off = self - (beam.Start + line * u);
                        if (off.Length() < 40f) move = off.LengthSquared() > .01f ? Vector2.Normalize(off) : new Vector2(-line.Y, line.X) / Math.Max(1f, line.Length());
                        else if (u > .05f) move += Vector2.Normalize(beam.Start - self) * .6f; // slide up beside it, toward the emitter
                    }
                }
            }
            // Nearest enemy (to shoot when the goal is not a target).
            Vector2 nearest = Vector2.Zero; float nearestDist = float.MaxValue;
            foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(enemy, out var es) && es.IsDead) continue;
                if (world.HasComponent<ArenaHeldShapeComponent>(enemy) || world.HasComponent<ArenaStoryGateGuardComponent>(enemy)) continue; // rewrite targets, not shooting ones
                Vector2 c = ArenaWorld.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value);
                float d = Vector2.Distance(c, self);
                if (d < nearestDist) { nearestDist = d; nearest = c; }
            }
            // A Divider body on top of us (it hunts the ship down the trench): step off it and dash.
            bool underBody = false;
            foreach (var segment in world.Query<ArenaWormSegmentComponent, PositionComponent>())
            {
                if (world.HasComponent<ArenaRewrittenComponent>(segment)) continue;
                if (world.TryGetComponent<StatsComponent>(segment, out var ss) && ss.IsDead) continue;
                Vector2 away = self - ArenaWorld.GetCenter(world, segment, world.GetComponent<PositionComponent>(segment).Value);
                if (away.Length() >= 46f) continue;
                underBody = true;
                move = away.LengthSquared() > .01f ? Vector2.Normalize(away) : Vector2.UnitY;
                break;
            }
            var controls = VectorControls.Map;
            input.Hold(controls, VectorControls.MoveLeft, move.X < -.3f);
            input.Hold(controls, VectorControls.MoveRight, move.X > .3f);
            input.Hold(controls, VectorControls.MoveUp, move.Y < -.3f);
            input.Hold(controls, VectorControls.MoveDown, move.Y > .3f);
            // The Chorus writing one of ours back: shoot the caster first (one hit breaks it).
            var caster = ChannelingCaster(world);
            if (caster != null)
            {
                Vector2 casterAt = ArenaWorld.GetCenter(world, caster, world.GetComponent<PositionComponent>(caster).Value);
                if (Vector2.Distance(casterAt, self) < 600f)
                {
                    if (!_casterLogged) { _casterLogged = true; Log(world, time, $"enemy channel on an ally: shooting the caster at ({casterAt.X:0},{casterAt.Y:0})"); }
                    nearest = casterAt; nearestDist = 0f; rewriting = false;
                }
            }
            // M11: once refused, the real Mind is the target.
            foreach (var id in _rejected)
            {
                var real = ECS_Base.Mechanics.Core.EntityLookup.Find(world, id);
                if (real == null || !world.HasComponent<PositionComponent>(real) || rewriting) continue;
                Vector2 realAt = ArenaWorld.GetCenter(world, real, world.GetComponent<PositionComponent>(real).Value);
                if (Vector2.Distance(realAt, self) < 600f) { nearest = realAt; nearestDist = 0f; }
            }
            Vector2 aim = shootGoal && goalDistance < 420f ? goal : nearestDist < 420f ? nearest : goal;
            input.MousePosition = WorldToScreen(world, aim);
            // A boss sitting on us (the Watcher drifts onto the ship and pins it to a wall): dash out toward the goal.
            bool pinned = false;
            foreach (var boss in world.Query<ArenaBossComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(boss, out var bs) && bs.IsDead) continue;
                if (Vector2.Distance(ArenaWorld.GetCenter(world, boss, world.GetComponent<PositionComponent>(boss).Value), self) < 120f) pinned = true;
            }
            pinned |= underBody;
            _storyDashToggle = pinned && !_storyDashToggle;
            input.Hold(controls, VectorControls.Dash, _storyDashToggle);
            input.Hold(controls, VectorControls.Rewrite, rewriting && _rewriteHold);
            input.Hold(controls, VectorControls.Fire, !rewriting && (shootGoal || nearestDist < 420f));
            if (time >= _nextReport)
            {
                _nextReport = time + 5f;
                Log(world, time, $"story goal=({goal.X:0},{goal.Y:0}) self=({self.X:0},{self.Y:0}) hp={_lastHealth:0.#}");
            }
        }

        private bool _storyDashToggle, _casterLogged;
        private int _lastObjectiveId = -1;

        private static bool TryGetPlayer(World world, out Entity player, out Vector2 center)
        {
            foreach (var e in world.Query<PlayerComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(e, out var s) && s.IsDead) continue;
                player = e;
                center = ArenaWorld.GetCenter(world, e, world.GetComponent<PositionComponent>(e).Value);
                return true;
            }
            player = null; center = Vector2.Zero;
            return false;
        }

        private static Vector2 WorldToScreen(World world, Vector2 point)
        {
            foreach (var e in world.Query<CameraComponent>())
            {
                var camera = world.GetComponent<CameraComponent>(e);
                return (point - camera.Position) * camera.Zoom;
            }
            return point;
        }

        private static ArenaExperienceComponent LevelUpState(World world)
        {
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>()) return world.GetComponent<ArenaExperienceComponent>(player);
            return default;
        }

        private static bool EvolutionOnOffer(World world, out string name)
        {
            var experience = LevelUpState(world);
            name = experience.EvolutionOffered ? ArenaEvolutions.Get(experience.Evolution).Name : null;
            return experience.Choosing && experience.EvolutionOffered;
        }

        private static void Log(World world, float time, string message) => Console.WriteLine($"[bot {time,6:0.00}s] {message}");
    }
}
