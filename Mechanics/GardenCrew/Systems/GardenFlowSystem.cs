using System;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.GameShell.Data;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Presentation;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.GardenCrew.Systems
{
    /// <summary>
    /// The game shell: title (continue / new game / settings / quit), pause (resume / settings / controls / quit to
    /// title), settings (music, effects, fullscreen, controls), key rebinding, the nest panel, the day summary (saves and
    /// starts the next day) and the win screen. Runs on every screen (IAlwaysUpdate-style: it never suspends itself).
    /// </summary>
    public class GardenFlowSystem : IAlwaysUpdateSystem
    {
        private readonly GardenSession _session;
        private readonly ShellInputReader _reader = new ShellInputReader();
        private ShellMenu _title, _pause, _settings, _controls;
        private GardenScreen _lastScreen = (GardenScreen)(-1);
        private InputSnapshot _prevSnapshot;
        private GardenScreen _settingsReturn = GardenScreen.Paused, _controlsReturn = GardenScreen.Paused;

        public GardenFlowSystem(GardenSession session) { _session = session; }

        public void Update(World world, float deltaTime)
        {
            _session.Clock += deltaTime;
            foreach (var b in _session.Banners.ToList())
            {
                if (GardenFlow.IsPlaying(world)) b.Age += deltaTime;
                if (b.Age > b.Time) _session.Banners.Remove(b);
            }

            var screen = GardenFlow.Screen(world);
            if (screen != _lastScreen) { OnEnter(world, screen); _lastScreen = screen; }
            foreach (var e in world.Query<GardenFlowComponent>().ToList())
            {
                var f = world.GetComponent<GardenFlowComponent>(e);
                f.ScreenTime += deltaTime;
                world.AddComponent(e, f);
            }

            var snapshot = InputSnapshot.Capture();
            if (_session.CapturingAction != null)
            {
                Capture(snapshot);
                _prevSnapshot = snapshot;
                _reader.Read(deltaTime);
                return;
            }
            var prevSnapshot = _prevSnapshot;
            var input = _reader.Read(deltaTime);
            _prevSnapshot = snapshot;

            switch (screen)
            {
                case GardenScreen.Title: TitleScreen(world, input, deltaTime); break;
                case GardenScreen.Playing:
                    if (_reader.PausePressed) { GardenFlow.Set(world, GardenScreen.Paused); GardenSounds.Play(GardenSfx.UiConfirm); }
                    break;
                case GardenScreen.Paused: MenuScreen(world, _pause, input, PauseAction); break;
                case GardenScreen.Settings: MenuScreen(world, _settings, input, SettingsAction); break;
                case GardenScreen.Controls: MenuScreen(world, _controls, input, ControlsAction); break;
                case GardenScreen.NestPanel: NestPanel(world, input); break;
                case GardenScreen.Map:
                    // The map pauses the day; any of back / confirm / pause / the map key closes it.
                    if (Flow(world).ScreenTime > .15f && (input.Back || input.Confirm || _reader.PausePressed ||
                        GardenControls.Map.WasPressed(GardenControls.MapScreen, snapshot, prevSnapshot) ||
                        Input.InputDevices.GamePad().IsButtonDown(Microsoft.Xna.Framework.Input.Buttons.Back) && Flow(world).ScreenTime > .4f))
                    {
                        GardenFlow.Set(world, GardenScreen.Playing);
                        GardenSounds.Play(GardenSfx.UiConfirm, .5f);
                    }
                    break;
                case GardenScreen.DaySummary:
                    if (Flow(world).ScreenTime > .8f && input.Confirm) NextDay(world);
                    break;
                case GardenScreen.Win:
                    if (Flow(world).ScreenTime > 1.5f && input.Confirm) { GardenSaveStore.SaveProgress(_session.Progress); _session.HasSave = true; ToTitle(); }
                    break;
            }
        }

        private static GardenFlowComponent Flow(World world)
        {
            foreach (var e in world.Query<GardenFlowComponent>()) return world.GetComponent<GardenFlowComponent>(e);
            return default;
        }

        private void OnEnter(World world, GardenScreen screen)
        {
            _reader.Reset();
            if (screen == GardenScreen.Map) _session.MapSeen = true;
            switch (screen)
            {
                case GardenScreen.Title: _session.ActiveMenu = _title = BuildTitle(); break;
                case GardenScreen.Paused: _session.ActiveMenu = _pause = new ShellMenu("PAUSED",
                    ShellRow.Button("resume", "RESUME"), ShellRow.Button("settings", "SETTINGS"), ShellRow.Button("controls", "CONTROLS"),
                    ShellRow.Button("title", "QUIT TO TITLE"), ShellRow.Button("quit", "QUIT GAME")); break;
                case GardenScreen.Settings:
                    if (Flow(world).ReturnTo == GardenScreen.Title || Flow(world).ReturnTo == GardenScreen.Paused) _settingsReturn = Flow(world).ReturnTo;
                    _session.ActiveMenu = _settings = BuildSettings();
                    break;
                case GardenScreen.Controls:
                    _controlsReturn = Flow(world).ReturnTo == GardenScreen.Settings ? GardenScreen.Settings : GardenScreen.Paused;
                    _session.ActiveMenu = _controls = BuildControls();
                    break;
                default: _session.ActiveMenu = null; break;
            }
            if (screen == GardenScreen.Playing) { GardenSounds.Volume = _session.Settings.SfxVolume; _session.InRun = true; }
            if (screen == GardenScreen.Title) _session.InRun = false;
        }

        // ------------------------------------------------------------------ title

        private ShellMenu BuildTitle()
        {
            var menu = new ShellMenu(GardenRules.Title);
            if (_session.HasSave)
            {
                var p = GardenSaveStore.LoadProgress();
                string detail = p == null ? string.Empty : p.Complete ? "GARDEN COMPLETE" : $"DAY {p.Day}   DIAL {p.DialPieces}/{GardenTreasures.DialPieces}";
                menu.Rows.Add(ShellRow.Button("continue", "CONTINUE", detail));
            }
            menu.Rows.Add(ShellRow.Button("new", "NEW GAME"));
            menu.Rows.Add(ShellRow.Button("settings", "SETTINGS"));
            menu.Rows.Add(ShellRow.Button("quit", "QUIT"));
            menu.Index = menu.FirstSelectable();
            return menu;
        }

        private void TitleScreen(World world, ShellMenuInput input, float dt)
        {
            foreach (var e in world.Query<ECS_Base.Mechanics.Camera3D.Components.ThirdPersonRigComponent>().ToList())
            {
                var rig = world.GetComponent<ECS_Base.Mechanics.Camera3D.Components.ThirdPersonRigComponent>(e);
                rig.YawTarget += dt * .06f;
                world.AddComponent(e, rig);
            }
            MenuScreen(world, _title, input, (w, row) =>
            {
                switch (row.Id)
                {
                    case "continue":
                        var saved = GardenSaveStore.LoadProgress();
                        if (saved == null) return;
                        _session.Progress = saved;
                        StartDay();
                        break;
                    case "new":
                        _session.Progress = GardenSaveStore.NewGame();
                        GardenSaveStore.SaveProgress(_session.Progress);
                        _session.HasSave = true;
                        StartDay();
                        break;
                    case "settings": GardenFlow.Set(w, GardenScreen.Settings, GardenScreen.Title); break;
                    case "quit": _session.Quit?.Invoke(); break;
                }
            }, allowBack: false);
        }

        private void StartDay()
        {
            _session.Report = new GardenDayReport { Day = _session.Progress.Day };
            _session.PendingScreen = GardenScreen.Playing;
            _session.RequestRebuild?.Invoke();
        }

        private void ToTitle()
        {
            _session.PendingScreen = GardenScreen.Title;
            _session.Banners.Clear();
            _session.RequestRebuild?.Invoke();
        }

        // ------------------------------------------------------------------ menus

        private void MenuScreen(World world, ShellMenu menu, ShellMenuInput input, Action<World, ShellRow> onActivate, bool allowBack = true)
        {
            if (menu == null) return;
            var result = menu.Handle(input, out var row);
            switch (result)
            {
                case ShellMenuResult.Moved: GardenSounds.Play(GardenSfx.UiMove, .6f); break;
                case ShellMenuResult.Changed: GardenSounds.Play(GardenSfx.UiMove, .6f); onActivate(world, row); break;
                case ShellMenuResult.Activated: GardenSounds.Play(GardenSfx.UiConfirm, .7f); onActivate(world, row); break;
                case ShellMenuResult.Back when allowBack:
                    GardenSounds.Play(GardenSfx.UiBack, .6f);
                    onActivate(world, new ShellRow { Id = "back" });
                    break;
            }
            if (GardenFlow.Screen(world) == GardenScreen.Paused && _reader.PausePressed && menu == _pause && result != ShellMenuResult.Back)
                GardenFlow.Set(world, GardenScreen.Playing);
        }

        private void PauseAction(World world, ShellRow row)
        {
            switch (row.Id)
            {
                case "resume":
                case "back": GardenFlow.Set(world, GardenScreen.Playing); break;
                case "settings": GardenFlow.Set(world, GardenScreen.Settings, GardenScreen.Paused); break;
                case "controls": GardenFlow.Set(world, GardenScreen.Controls, GardenScreen.Paused); break;
                case "title": ToTitle(); break;
                case "quit": _session.Quit?.Invoke(); break;
            }
        }

        private ShellMenu BuildSettings() => new ShellMenu("SETTINGS",
            ShellRow.Slider("music", "MUSIC VOLUME", _session.Settings.MusicVolume),
            ShellRow.Slider("sfx", "EFFECTS VOLUME", _session.Settings.SfxVolume),
            ShellRow.Toggle("fullscreen", "FULLSCREEN", _session.Settings.Fullscreen),
            ShellRow.Button("controls", "CONTROLS"),
            ShellRow.Toggle("tutorial", "SHOW TUTORIAL ON DAY 1", !_session.Settings.TutorialDone),
            ShellRow.Choice("look", "RETRO LOOK", Math.Clamp(_session.Settings.RetroLook, 0, 3), GardenLook.Names),
            ShellRow.Button("back", "BACK"));

        private void SettingsAction(World world, ShellRow row)
        {
            var s = _session.Settings;
            switch (row.Id)
            {
                case "music": s.MusicVolume = row.Value; break;
                case "sfx": s.SfxVolume = row.Value; GardenSounds.Volume = s.SfxVolume; break;
                case "fullscreen": s.Fullscreen = row.Value >= .5f; _session.SetFullscreen?.Invoke(s.Fullscreen); break;
                case "tutorial": s.TutorialDone = row.Value < .5f; break;
                case "look": s.RetroLook = row.Selected; _session.Scenario.Look = null; break;
                case "controls": GardenFlow.Set(world, GardenScreen.Controls, GardenScreen.Settings); return;
                case "back": GardenFlow.Set(world, _settingsReturn); break;
            }
            GardenSaveStore.SaveSettings(s);
        }

        private ShellMenu BuildControls()
        {
            var menu = new ShellMenu("CONTROLS");
            foreach (var action in GardenControls.Map.Actions)
                menu.Rows.Add(ShellRow.Button("bind:" + action, action, BindingText(action)));
            menu.Rows.Add(ShellRow.Button("reset", "RESET TO DEFAULTS"));
            menu.Rows.Add(ShellRow.Button("back", "BACK"));
            menu.Index = menu.FirstSelectable();
            return menu;
        }

        private static string BindingText(string action)
        {
            var a = GardenControls.Map.Get(action, 0);
            var b = GardenControls.Map.Get(action, 1);
            return b.IsNone ? a.Label : $"{a.Label}  /  {b.Label}";
        }

        private void ControlsAction(World world, ShellRow row)
        {
            if (row.Id.StartsWith("bind:")) { _session.CapturingAction = row.Id.Substring(5); return; }
            switch (row.Id)
            {
                case "reset":
                    GardenControls.Map.ResetToDefaults();
                    GardenControls.Store(_session.Settings);
                    GardenSaveStore.SaveSettings(_session.Settings);
                    RefreshControls();
                    break;
                case "back": GardenFlow.Set(world, _controlsReturn); break;
            }
        }

        private void RefreshControls()
        {
            if (_controls == null) return;
            foreach (var r in _controls.Rows)
                if (r.Id.StartsWith("bind:")) r.Detail = BindingText(r.Id.Substring(5));
        }

        private void Capture(InputSnapshot now)
        {
            var pressed = now.FirstNewPress(_prevSnapshot);
            if (pressed.IsNone) return;
            if (pressed.Device == InputBindingDevice.Key && pressed.Key == Keys.Escape) { _session.CapturingAction = null; return; }
            GardenControls.Map.Assign(_session.CapturingAction, 0, pressed);
            GardenControls.Store(_session.Settings);
            GardenSaveStore.SaveSettings(_session.Settings);
            _session.CapturingAction = null;
            RefreshControls();
            GardenSounds.Play(GardenSfx.UiConfirm, .7f);
        }

        // ------------------------------------------------------------------ nest panel

        private void NestPanel(World world, ShellMenuInput input)
        {
            var kinds = Enumerable.Range(0, GardenKinds.Count).Where(k => _session.Progress.IsUnlocked((HelperKind)k)).ToList();
            foreach (var e in world.Query<GardenFlowComponent>().ToList())
            {
                var f = world.GetComponent<GardenFlowComponent>(e);
                if (kinds.Count == 0 || input.Back || input.Confirm || _reader.PausePressed) { GardenFlow.Set(world, GardenScreen.Playing); return; }
                if (input.Up) f.PanelRow = (f.PanelRow + kinds.Count - 1) % kinds.Count;
                if (input.Down) f.PanelRow = (f.PanelRow + 1) % kinds.Count;
                f.PanelRow = Math.Clamp(f.PanelRow, 0, kinds.Count - 1);
                int kind = kinds[f.PanelRow];
                if (input.Right) TakeOut(world, kind);
                if (input.Left) PutBack(world, kind);
                world.AddComponent(e, f);
            }
        }

        public void TakeOut(World world, int kind)
        {
            if (_session.Progress.Stored[kind] <= 0) return;
            var keeper = world.Query<KeeperComponent>().FirstOrDefault();
            if (keeper == null) return;
            if (SquadRules.CountFollowers(world, keeper.Id) >= GardenRules.MaxFollowers) return;
            if (world.GetComponentCount<SquadMemberComponent>() >= GardenRules.FieldCap) return;
            _session.Progress.Stored[kind]--;
            var at = GardenRules.NestPosition + new Vector3(0f, 0f, 1.3f);
            GardenLayout.SpawnHelper(world, keeper.Id, (HelperKind)kind, at, SquadState.Following);
            GardenSounds.Play(GardenSfx.Pull, .5f);
        }

        public void PutBack(World world, int kind)
        {
            var keeper = world.Query<KeeperComponent>().FirstOrDefault();
            if (keeper == null) return;
            Entity pick = null;
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (m.LeaderId == keeper.Id && m.Kind == kind && m.State == SquadState.Following) { pick = e; break; }
            }
            if (pick == null) return;
            world.RemoveEntity(pick);
            _session.Progress.Stored[kind]++;
            GardenSounds.Play(GardenSfx.UiBack, .5f);
        }

        // ------------------------------------------------------------------ day end

        private void NextDay(World world)
        {
            var p = _session.Progress;
            p.Day++;
            GardenSaveStore.SaveProgress(p);
            _session.HasSave = true;
            StartDay();
        }
    }
}
