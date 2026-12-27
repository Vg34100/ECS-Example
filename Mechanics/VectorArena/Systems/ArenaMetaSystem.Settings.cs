using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.UiSounds;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Settings (screen 6) and Controls / key rebinding (screen 17).</summary>
    public partial class ArenaMetaSystem
    {
        public const int SettingsScreen = 6, ControlsScreen = 17;

        // Settings rows (screen 6), in screen order. Sections start at the rows named in SettingsSections.
        public const int SetDisplay = 0, SetUiScale = 1, SetFilters = 2, SetCurvature = 3, SetChromatic = 4, SetVignette = 5,
            SetReducedFlashing = 6, SetScreenShake = 7, SetRumble = 8,
            SetMaster = 9, SetSfx = 10, SetMusic = 11, SetReactiveMusic = 12, SetMute = 13, SetConfineMouse = 14, SetControls = 15, SetReplayTutorial = 16;
        public const int SettingsEntryCount = 17;
        public static readonly string[] SettingsSections =
            { "DISPLAY", null, "CRT FILTER", null, null, null, "ACCESSIBILITY", null, null, "AUDIO", null, null, null, null, "INPUT", null, null };
        public static readonly Rectangle SettingsBounds = new Rectangle(0, 0, 1280, 720);

        // Categories (round 2, 2026-12-27): the left column of the Settings screen. Rows keep their ids; each row names its
        // category. Walking order = category order (DISPLAY, AUDIO, CONTROLS, ACCESSIBILITY), rows in id order inside each.
        public const int CategoryDisplay = 0, CategoryAudio = 1, CategoryControls = 2, CategoryAccessibility = 3;
        public static readonly string[] SettingsCategories = { "DISPLAY", "AUDIO", "CONTROLS", "ACCESSIBILITY" };
        public static readonly string[] SettingsCategoryDetails = { "Window, UI size, CRT filter", "Volume and music", "Mouse, keys, tutorial", "Flashes, shake, rumble" };
        public static readonly int[] SettingsCategoryOf =
        {
            CategoryDisplay, CategoryDisplay, CategoryDisplay, CategoryDisplay, CategoryDisplay, CategoryDisplay,
            CategoryAccessibility, CategoryAccessibility, CategoryAccessibility,
            CategoryAudio, CategoryAudio, CategoryAudio, CategoryAudio, CategoryAudio,
            CategoryControls, CategoryControls, CategoryControls
        };

        /// <summary>The row whose value changed last and the menu clock then (drives the SCREEN SHAKE / RUMBLE previews).</summary>
        private static int _settingChangedRow = -1;
        private static float _settingChangedAt;
        private static float _settingsClock;

        /// <summary>Up / Down walk every row (the category follows); LB / RB (Q / E) jump a category.</summary>
        internal static int NavigateSettings(int selected, UISelectionCommandComponent command)
        {
            int categories = SettingsCategories.Length;
            selected = Math.Clamp(selected, 0, SettingsEntryCount - 1);
            if (command.PageNext || command.PagePrevious)
            {
                int jumped = UISettingsNavigation.JumpCategory(selected, command.PageNext ? 1 : -1, SettingsCategoryOf, SettingsEntryCount, categories);
                if (jumped != selected) VectorAudioService.PlayUiSound(UiSound.Tab);
                return jumped;
            }
            if (command.Up) return UISettingsNavigation.Move(selected, -1, SettingsCategoryOf, SettingsEntryCount, categories);
            if (command.Down) return UISettingsNavigation.Move(selected, 1, SettingsCategoryOf, SettingsEntryCount, categories);
            return selected;
        }

        /// <summary>Screen 6 pointer: a row of the open category, or 100 + a category button.</summary>
        internal static int FindSettingsScreenPointer(int selected, Point point)
        {
            int category = UISettingsNavigation.CategoryOf(SettingsCategoryOf, Math.Clamp(selected, 0, SettingsEntryCount - 1));
            int row = UIMenuGeometry.FindSettingsTabRow(SettingsBounds, SettingsCategoryOf, SettingsSections, SettingsEntryCount, category, point);
            if (row >= 0) return row;
            int tab = UIMenuGeometry.FindSettingsCategory(SettingsBounds, SettingsCategories.Length, point);
            return tab >= 0 ? 100 + tab : -1;
        }

        internal static Rectangle SettingsRowRect(int row) => UIMenuGeometry.SettingsTabRow(SettingsBounds, SettingsCategoryOf, SettingsSections, row);

        // CRT slider ranges: the shader parameter at 100%. 10 steps each.
        public const float CurvatureMax = .03f, ChromaticMax = 2f, VignetteMax = .4f;

        private static int _captureSlot = -1;
        private static string _controlsStatus = string.Empty;
        private static bool _ignoreNextLeftRelease;
        private static int _captureCooldownFrames;
        private InputSnapshot _previousSnapshot;

        public static int ControlsEntryCount => VectorControls.Map.Actions.Count * InputBindingMap.SlotsPerAction + 1;
        public static bool IsCapturingBinding => _captureSlot >= 0;

        /// <summary>Moves a 0..max value by one tenth. Confirm cycles (wraps), arrows clamp.</summary>
        public static float StepTenth(float value, float max, int direction, bool wrap)
        {
            int step = (int)MathF.Round(Math.Clamp(value / max, 0f, 1f) * 10f) + direction;
            if (wrap) step = step > 10 ? 0 : step < 0 ? 10 : step;
            else step = Math.Clamp(step, 0, 10);
            return step / 10f * max;
        }

        private static string Percent(float value, float max) => $"{(int)MathF.Round(Math.Clamp(value / max, 0f, 1f) * 100f)}%";

        /// <summary>Confirm (direction +1, wraps) or Left/Right (direction -1/+1, clamps) on a settings row.</summary>
        private void ChangeSetting(World world, ref ArenaMetaProgressionComponent meta, int row, int direction, bool wrap)
        {
            var settings = VectorSaveService.Settings;
            switch (row)
            {
                case SetDisplay:
                    settings.Fullscreen = !settings.Fullscreen;
                    _setFullscreen?.Invoke(settings.Fullscreen);
                    break;
                case SetFilters:
                    meta.FiltersEnabled = !meta.FiltersEnabled;
                    settings.FiltersEnabled = meta.FiltersEnabled;
                    break;
                case SetCurvature: settings.CrtCurvature = StepTenth(settings.CrtCurvature, CurvatureMax, direction, wrap); break;
                case SetChromatic: settings.ChromaticOffset = StepTenth(settings.ChromaticOffset, ChromaticMax, direction, wrap); break;
                case SetVignette: settings.VignetteStrength = StepTenth(settings.VignetteStrength, VignetteMax, direction, wrap); break;
                case SetReducedFlashing:
                    // Before SCREEN SHAKE existed, Reduced Flashing also calmed the camera: pin the shake level the player
                    // had, so turning flashes back to NORMAL doesn't change their shake behind their back.
                    settings.ScreenShake ??= (int)ArenaFeelSettings.Shake(settings);
                    meta.ReducedFlashing = !meta.ReducedFlashing;
                    settings.ReducedFlashing = meta.ReducedFlashing;
                    break;
                case SetScreenShake:
                    settings.ScreenShake = ArenaFeelSettings.Step((int)ArenaFeelSettings.Shake(settings), direction, wrap);
                    break;
                case SetRumble:
                    settings.Rumble = ArenaFeelSettings.Step((int)ArenaFeelSettings.RumbleLevel(settings), direction, wrap);
                    if (settings.Rumble > 0) ArenaRumbleEvents.Preview(world);
                    break;
                case SetUiScale:
                    meta.UiScale = wrap ? (direction >= 0 ? UIScaling.Next(meta.UiScale) : UIScaling.Previous(meta.UiScale))
                        : UIScaling.Clamp(meta.UiScale + direction * UIScaling.Step);
                    settings.UiScale = meta.UiScale;
                    break;
                case SetMaster:
                    settings.MasterVolume = MathF.Round(StepTenth(settings.MasterVolume, 1f, direction, wrap), 1);
                    VectorAudioService.MasterVolume = settings.MasterVolume;
                    break;
                case SetSfx:
                    settings.SfxVolume = MathF.Round(StepTenth(settings.SfxVolume, 1f, direction, wrap), 1);
                    VectorAudioService.SfxVolume = settings.SfxVolume;
                    break;
                case SetMusic:
                    settings.MusicVolume = MathF.Round(StepTenth(settings.MusicVolume, 1f, direction, wrap), 1);
                    VectorAudioService.MusicVolume = settings.MusicVolume;
                    break;
                case SetReactiveMusic:
                    settings.ReactiveMusic = !settings.ReactiveMusic;
                    VectorAudioService.ReactiveMusic = settings.ReactiveMusic;
                    break;
                case SetMute:
                    settings.Muted = !settings.Muted;
                    VectorAudioService.Muted = settings.Muted;
                    break;
                case SetConfineMouse:
                    settings.ConfineMouse = !settings.ConfineMouse; // Game1 reads it every frame (CursorConfineSetting)
                    break;
                default:
                    return;
            }
            VectorSaveService.SaveSettings();
            ApplySettings(world, meta);
            Save(meta);
            _settingChangedRow = row;
            _settingChangedAt = _settingsClock;
        }

        private static bool IsSlider(int row) => row == SetCurvature || row == SetChromatic || row == SetVignette || row == SetMaster || row == SetSfx || row == SetMusic;

        /// <summary>Slider position 0..10 of a settings row.</summary>
        private static int SliderStep(int row)
        {
            var settings = VectorSaveService.Settings;
            float fraction = row switch
            {
                SetCurvature => settings.CrtCurvature / CurvatureMax,
                SetChromatic => settings.ChromaticOffset / ChromaticMax,
                SetVignette => settings.VignetteStrength / VignetteMax,
                SetMaster => settings.MasterVolume,
                SetSfx => settings.SfxVolume,
                SetMusic => settings.MusicVolume,
                _ => 0f
            };
            return (int)MathF.Round(Math.Clamp(fraction, 0f, 1f) * 10f);
        }

        /// <summary>Screen 6 input. Up/Down move, Left/Right adjust, Confirm cycles or opens Controls. A click on a category
        /// opens it; on a slider segment sets that value; on a choice arrow steps that way; on a pill half sets OFF / ON.</summary>
        private void UpdateSettingsScreen(World world, ref ArenaMetaProgressionComponent meta, UISelectionCommandComponent command, bool confirm, Point? click)
        {
            if (click.HasValue)
            {
                int tab = UIMenuGeometry.FindSettingsCategory(SettingsBounds, SettingsCategories.Length, click.Value);
                if (tab >= 0)
                {
                    int first = UISettingsNavigation.FirstRow(SettingsCategoryOf, SettingsEntryCount, tab);
                    if (first >= 0 && UISettingsNavigation.CategoryOf(SettingsCategoryOf, meta.MenuSelection) != tab)
                    {
                        meta.MenuSelection = first;
                        VectorAudioService.PlayUiSound(UiSound.Tab);
                    }
                    return;
                }
            }
            int row = Math.Clamp(meta.MenuSelection, 0, SettingsEntryCount - 1);
            if (confirm && row == SetControls)
            {
                _controlsStatus = string.Empty;
                PushMenuScreen(ref meta, ControlsScreen);
                return;
            }
            if (row == SetReplayTutorial)
            {
                // Queues (or un-queues) the Arcade tutorial for the next run; nothing to adjust with Left/Right.
                if (confirm) ArenaTutorial.RequestReplay(!ArenaTutorial.ReplayRequested);
                return;
            }
            if (confirm && click.HasValue)
            {
                var line = SettingsRowRect(row);
                if (IsSlider(row) && UIMenuGeometry.SettingsTabControl(line).Contains(click.Value))
                {
                    int target = UIMenuGeometry.SettingsSliderStep(UIMenuGeometry.SettingsTabSliderTrack(line), click.Value);
                    int change = target - SliderStep(row);
                    if (change != 0) ChangeSetting(world, ref meta, row, change, wrap: false);
                    return;
                }
                if (IsToggle(row))
                {
                    bool onHalf = UIMenuGeometry.SettingsTabPill(line, true).Contains(click.Value);
                    bool offHalf = UIMenuGeometry.SettingsTabPill(line, false).Contains(click.Value);
                    if (onHalf || offHalf)
                    {
                        if (onHalf != ToggleValue(meta, row)) ChangeSetting(world, ref meta, row, 1, wrap: true);
                        return;
                    }
                }
                if (UIMenuGeometry.SettingsTabArrow(line, -1).Contains(click.Value)) { ChangeSetting(world, ref meta, row, -1, wrap: false); return; }
                if (UIMenuGeometry.SettingsTabArrow(line, 1).Contains(click.Value)) { ChangeSetting(world, ref meta, row, 1, wrap: false); return; }
            }
            if (confirm) ChangeSetting(world, ref meta, row, 1, wrap: true);
            else if (command.Left || command.Right)
            {
                if (row == SetControls) return;
                VectorAudioService.PlayUiSound(UiSound.Toggle, command.Right ? 1f : 0f);
                ChangeSetting(world, ref meta, row, command.Right ? 1 : -1, wrap: false);
            }
        }

        private static bool IsToggle(int row) => row == SetFilters || row == SetReactiveMusic || row == SetMute || row == SetConfineMouse;

        private static bool ToggleValue(ArenaMetaProgressionComponent meta, int row)
        {
            var settings = VectorSaveService.Settings;
            return row switch
            {
                SetFilters => meta.FiltersEnabled,
                SetReactiveMusic => settings.ReactiveMusic,
                SetMute => settings.Muted,
                SetConfineMouse => settings.ConfineMouse,
                _ => false
            };
        }

        private static int NavigateList(int selected, int count, UISelectionCommandComponent command)
        {
            if (count <= 0) return 0;
            if (command.Up) return (selected + count - 1) % count;
            if (command.Down) return (selected + 1) % count;
            return Math.Clamp(selected, 0, count - 1);
        }

        /// <summary>
        /// Runs while a Controls slot waits for a key: the next new key or mouse press is assigned, Escape cancels.
        /// Returns true when the frame's menu input must be ignored (capture active this frame).
        /// </summary>
        private bool UpdateBindingCapture(InputSnapshot now)
        {
            if (_captureSlot < 0)
            {
                // UINavigationSystem runs after this system, so the menu command for the captured key (Enter/Space
                // confirm, Esc back) arrives one frame late: swallow that frame too.
                if (_captureCooldownFrames <= 0) return false;
                _captureCooldownFrames--;
                return true;
            }
            var press = now.FirstNewPress(_previousSnapshot);
            if (press.IsNone) return true;
            _captureCooldownFrames = 1;
            if (press == InputBinding.FromKey(Keys.Escape))
            {
                _captureSlot = -1;
                _controlsStatus = "REBIND CANCELLED";
                VectorAudioService.PlayUiSound(UiSound.Back);
                return true;
            }
            if (press == InputBinding.FromKey(Keys.F11))
            {
                _controlsStatus = "F11 IS RESERVED FOR FULLSCREEN. PRESS ANOTHER KEY";
                VectorAudioService.PlayUiSound(UiSound.Error);
                return true;
            }
            var map = VectorControls.Map;
            string action = map.Actions[_captureSlot / InputBindingMap.SlotsPerAction];
            int slot = _captureSlot % InputBindingMap.SlotsPerAction;
            var change = map.Assign(action, slot, press);
            _controlsStatus = $"{VectorControls.Label(action)} = {press.Label}";
            if (change.Swapped)
                _controlsStatus += change.OtherNow.IsNone
                    ? $". {press.Label} WAS ON {VectorControls.Label(change.OtherAction)}, THAT SLOT IS NOW EMPTY"
                    : $". SWAPPED: {VectorControls.Label(change.OtherAction)} NOW USES {change.OtherNow.Label}";
            _captureSlot = -1;
            // The click that picked a mouse button would otherwise "confirm" the slot again on release.
            if (now.Mouse.LeftButton == ButtonState.Pressed) _ignoreNextLeftRelease = true;
            VectorAudioService.PlayUiSound(UiSound.Confirm);
            VectorSaveService.SaveSettings();
            return true;
        }

        /// <summary>Screen 17 confirm / delete handling (capture itself runs in <see cref="UpdateBindingCapture"/>).</summary>
        private void UpdateControlsScreen(ref ArenaMetaProgressionComponent meta, bool confirm, InputSnapshot now)
        {
            var map = VectorControls.Map;
            int slots = map.Actions.Count * InputBindingMap.SlotsPerAction;
            int selected = meta.MenuSelection;
            if (confirm && selected == slots)
            {
                map.ResetToDefaults();
                _controlsStatus = "DEFAULT CONTROLS RESTORED";
                VectorSaveService.SaveSettings();
                return;
            }
            if (confirm && selected >= 0 && selected < slots)
            {
                _captureSlot = selected;
                _controlsStatus = string.Empty;
                return;
            }
            bool delete = now.Keyboard.IsKeyDown(Keys.Delete) && _previousSnapshot.Keyboard.IsKeyUp(Keys.Delete);
            if (delete && selected >= 0 && selected < slots)
            {
                string action = map.Actions[selected / InputBindingMap.SlotsPerAction];
                map.Clear(action, selected % InputBindingMap.SlotsPerAction);
                _controlsStatus = $"{VectorControls.Label(action)}: SLOT CLEARED";
                VectorAudioService.PlayUiSound(UiSound.Back);
                VectorSaveService.SaveSettings();
            }
        }

        private static int FindSettingsPointer(int screen, int selected, Point point)
        {
            var bounds = new Rectangle(0, 0, 1280, 720);
            if (screen == SettingsScreen) return FindSettingsScreenPointer(selected, point);
            return UIMenuGeometry.FindBinding(bounds, VectorControls.Map.Actions.Count, InputBindingMap.SlotsPerAction, point);
        }

        /// <summary>Menu contents for screen 6.</summary>
        private static void FillSettingsMenu(ref UISelectionMenuComponent menu, ArenaMetaProgressionComponent meta)
        {
            var settings = VectorSaveService.Settings;
            bool filters = meta.FiltersEnabled;
            string OnOff(bool on) => on ? "ON" : "OFF";
            menu.Title = "SETTINGS";
            menu.Bounds = SettingsBounds;
            menu.UseSettingsLayout = true;
            menu.SettingSections = SettingsSections;
            menu.Entries = new[]
            {
                "DISPLAY MODE", "UI SCALE",
                "POST PROCESS", "CRT CURVATURE", "CHROMATIC FRINGE", "VIGNETTE",
                "FLASHES", "SCREEN SHAKE", "RUMBLE",
                "MASTER VOLUME", "SFX VOLUME", "MUSIC VOLUME", "REACTIVE MUSIC", "MUTE AUDIO",
                "CONFINE MOUSE", "CONTROLS", "REPLAY TUTORIAL"
            };
            menu.SettingKinds = new[]
            {
                UISettingKind.Choice, UISettingKind.Choice,
                UISettingKind.Toggle, UISettingKind.Slider, UISettingKind.Slider, UISettingKind.Slider,
                UISettingKind.Choice, UISettingKind.Choice, UISettingKind.Choice,
                UISettingKind.Slider, UISettingKind.Slider, UISettingKind.Slider, UISettingKind.Toggle, UISettingKind.Toggle,
                UISettingKind.Toggle, UISettingKind.Link, UISettingKind.Link
            };
            menu.SettingValues = new[]
            {
                settings.Fullscreen ? 1f : 0f, 0f,
                filters ? 1f : 0f, SliderStep(SetCurvature) / 10f, SliderStep(SetChromatic) / 10f, SliderStep(SetVignette) / 10f,
                meta.ReducedFlashing ? 1f : 0f, (int)ArenaFeelSettings.Shake(settings) / 2f, (int)ArenaFeelSettings.RumbleLevel(settings) / 2f,
                SliderStep(SetMaster) / 10f, SliderStep(SetSfx) / 10f, SliderStep(SetMusic) / 10f, settings.ReactiveMusic ? 1f : 0f, settings.Muted ? 1f : 0f,
                settings.ConfineMouse ? 1f : 0f, 0f, 0f
            };
            menu.SettingValueLabels = new[]
            {
                settings.Fullscreen ? "FULLSCREEN" : "WINDOWED", $"{UIScaling.Clamp(meta.UiScale):0.0}x",
                OnOff(filters), Percent(settings.CrtCurvature, CurvatureMax), Percent(settings.ChromaticOffset, ChromaticMax), Percent(settings.VignetteStrength, VignetteMax),
                meta.ReducedFlashing ? "REDUCED" : "NORMAL", ArenaFeelSettings.ShakeLabel(ArenaFeelSettings.Shake(settings)), ArenaFeelSettings.RumbleLabel(ArenaFeelSettings.RumbleLevel(settings)),
                settings.Muted ? "MUTED" : $"{(int)Math.Round(settings.MasterVolume * 100)}%", $"{(int)Math.Round(settings.SfxVolume * 100)}%", $"{(int)Math.Round(settings.MusicVolume * 100)}%", OnOff(settings.ReactiveMusic), OnOff(settings.Muted),
                OnOff(settings.ConfineMouse), "REBIND  >", ArenaTutorial.ReplayRequested ? "NEXT ARCADE RUN" : "PLAY AGAIN  >"
            };
            menu.SettingDisabled = new[]
            {
                false, false,
                false, !filters, !filters, !filters,
                false, false, false,
                settings.Muted, settings.Muted, settings.Muted, settings.Muted, false,
                false, false, false
            };
            menu.Details = new[]
            {
                "Borderless fullscreen at your desktop resolution. F11 or Alt+Enter also toggle it, and the window can be resized.",
                "Size of the HUD, 0.8x to 1.3x. Below 1.0x the menus shrink too (useful with strong curvature or TV overscan).",
                "VECTOR's CRT screen filter: curvature, color fringe and vignette.",
                "How much the screen bulges toward the corners.",
                "Red/blue color fringe toward the screen edges.",
                "Darkening toward the screen corners.",
                "REDUCED tones down hit flashes, i-frame blinking, kill bursts, muzzle flashes and impact frames, and steadies flickering warnings.",
                "How hard the camera shakes on hits, kills and boss attacks. OFF keeps it still.",
                "How hard a connected gamepad vibrates on hits, dashes, big kills and bosses. OFF turns it off.",
                "Overall volume.",
                "Volume of weapons, impacts and menu sounds.",
                "Volume of the synth soundtrack (menu, arcade and boss themes). It always sits under the effects.",
                "The arena is the song: each enemy type brings in its own layer of the arcade theme, and kills play notes on the beat.",
                "Silence all sound.",
                "Keep the mouse cursor inside the window while you play (released in menus, on pause and when you switch away). Fullscreen always keeps it.",
                "Rebind keyboard and mouse controls. The gamepad layout is fixed.",
                ArenaTutorial.ReplayRequested
                    ? "The controls tutorial will play at the start of your next Arcade run. Confirm again to cancel."
                    : "Play the short controls tutorial again at the start of your next Arcade run."
            };
            menu.GridColumns = 0;
            menu.StatusText = string.Empty;

            // Round 2 layout: categories, choice pips, live previews for SCREEN SHAKE / RUMBLE.
            _settingsClock += 1f / 60f;
            menu.SettingCategories = SettingsCategories;
            menu.SettingCategoryDetails = SettingsCategoryDetails;
            menu.SettingCategoryOf = SettingsCategoryOf;
            int uiScaleSteps = (int)MathF.Round((UIScaling.Max - UIScaling.Min) / UIScaling.Step) + 1;
            int uiScaleIndex = (int)MathF.Round((UIScaling.Clamp(meta.UiScale) - UIScaling.Min) / UIScaling.Step);
            var counts = new int[SettingsEntryCount];
            var indices = new int[SettingsEntryCount];
            counts[SetDisplay] = 2; indices[SetDisplay] = settings.Fullscreen ? 1 : 0;
            counts[SetUiScale] = uiScaleSteps; indices[SetUiScale] = uiScaleIndex;
            counts[SetReducedFlashing] = 2; indices[SetReducedFlashing] = meta.ReducedFlashing ? 1 : 0;
            counts[SetScreenShake] = 3; indices[SetScreenShake] = (int)ArenaFeelSettings.Shake(settings);
            counts[SetRumble] = 3; indices[SetRumble] = (int)ArenaFeelSettings.RumbleLevel(settings);
            menu.SettingChoiceCounts = counts;
            menu.SettingChoiceIndices = indices;
            var previews = new UISettingPreview[SettingsEntryCount];
            var strengths = new float[SettingsEntryCount];
            previews[SetScreenShake] = UISettingPreview.Shake; strengths[SetScreenShake] = ArenaFeelSettings.ShakeScale(ArenaFeelSettings.Shake(settings));
            previews[SetRumble] = UISettingPreview.Pulse; strengths[SetRumble] = ArenaFeelSettings.RumbleScale(ArenaFeelSettings.RumbleLevel(settings));
            menu.SettingPreviews = previews;
            menu.SettingPreviewStrengths = strengths;
            menu.SettingPreviewRow = _settingChangedRow;
            menu.SettingPreviewAge = _settingsClock - _settingChangedAt;
            menu.AnimationTime = _settingsClock;
            int focused = Math.Clamp(meta.MenuSelection, 0, SettingsEntryCount - 1);
            menu.SettingNote = SettingNote(focused, filters, settings.Muted);
            menu.Hints = new[]
            {
                UIKeyHints.Vertical("SELECT"), UIKeyHints.Horizontal("ADJUST"), UIKeyHints.Key("Q / E", "LB / RB", "CATEGORY"),
                focused == SetControls || focused == SetReplayTutorial ? UIKeyHints.Confirm("OPEN") : UIKeyHints.Confirm("CHANGE"), UIKeyHints.Back()
            };
        }

        /// <summary>The highlighted line under a row's description, or empty.</summary>
        internal static string SettingNote(int row, bool filters, bool muted)
        {
            if (!filters && (row == SetCurvature || row == SetChromatic || row == SetVignette)) return "POST PROCESS is off: turn it on to see this.";
            if (muted && (row == SetMaster || row == SetSfx || row == SetMusic || row == SetReactiveMusic)) return "MUTE AUDIO is on.";
            if (row == SetRumble && !InputDevices.GamePad().IsConnected) return "No gamepad connected right now.";
            if (row == SetScreenShake) return "Change it to see the shake here.";
            return string.Empty;
        }

        /// <summary>Menu contents for screen 17.</summary>
        private static void FillControlsMenu(ref UISelectionMenuComponent menu)
        {
            var map = VectorControls.Map;
            int rows = map.Actions.Count;
            var entries = new string[rows];
            var slots = new string[rows * InputBindingMap.SlotsPerAction];
            var warnings = new bool[slots.Length];
            string unbound = null;
            for (int row = 0; row < rows; row++)
            {
                string action = map.Actions[row];
                entries[row] = VectorControls.Label(action);
                bool none = map.IsUnbound(action);
                if (none && unbound == null) unbound = entries[row];
                for (int slot = 0; slot < InputBindingMap.SlotsPerAction; slot++)
                {
                    int index = row * InputBindingMap.SlotsPerAction + slot;
                    slots[index] = map.Get(action, slot).Label;
                    warnings[index] = map.HasConflict(action, slot) || (none && slot == 0);
                }
            }
            menu.Title = "CONTROLS";
            menu.Entries = entries;
            menu.Details = Array.Empty<string>();
            menu.UseBindingsLayout = true;
            menu.BindingSlots = slots;
            menu.BindingSlotWarnings = warnings;
            menu.BindingCaptureIndex = _captureSlot;
            menu.StatusText = !string.IsNullOrEmpty(_controlsStatus) ? _controlsStatus
                : unbound != null ? $"WARNING: {unbound} HAS NO KEY" : "GAMEPAD CONTROLS ARE FIXED";
        }
    }
}
