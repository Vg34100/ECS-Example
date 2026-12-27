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

        /// <summary>Screen 6 input. Up/Down move, Left/Right adjust, Confirm cycles or opens Controls.
        /// A click on a slider bar sets that value; a click on a choice arrow steps that way.</summary>
        private void UpdateSettingsScreen(World world, ref ArenaMetaProgressionComponent meta, UISelectionCommandComponent command, bool confirm, Point? click)
        {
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
                var line = UIMenuGeometry.SettingsRow(SettingsBounds, SettingsSections, row);
                if (IsSlider(row) && UIMenuGeometry.SettingsControl(line).Contains(click.Value))
                {
                    int target = UIMenuGeometry.SettingsSliderStep(UIMenuGeometry.SettingsSliderTrack(line), click.Value);
                    int change = target - SliderStep(row);
                    if (change != 0) ChangeSetting(world, ref meta, row, change, wrap: false);
                    return;
                }
                if (UIMenuGeometry.SettingsArrow(line, -1).Contains(click.Value)) { ChangeSetting(world, ref meta, row, -1, wrap: true); return; }
            }
            if (confirm) ChangeSetting(world, ref meta, row, 1, wrap: true);
            else if (command.Left || command.Right)
            {
                if (row == SetControls) return;
                VectorAudioService.PlayUiSound(UiSound.Toggle, command.Right ? 1f : 0f);
                ChangeSetting(world, ref meta, row, command.Right ? 1 : -1, wrap: false);
            }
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

        private static int FindSettingsPointer(int screen, Point point)
        {
            var bounds = new Rectangle(0, 0, 1280, 720);
            if (screen == SettingsScreen) return UIMenuGeometry.FindSettingsRow(SettingsBounds, SettingsSections, SettingsEntryCount, point);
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
                "VECTOR's CRT screen filter: curvature, colour fringe and vignette.",
                filters ? "How much the screen bulges toward the corners." : "How much the screen bulges toward the corners. Turn POST PROCESS on to see it.",
                filters ? "Red/blue colour fringe toward the screen edges." : "Red/blue colour fringe toward the screen edges. Turn POST PROCESS on to see it.",
                filters ? "Darkening toward the screen corners." : "Darkening toward the screen corners. Turn POST PROCESS on to see it.",
                "REDUCED tones down hit flashes, i-frame blinking, kill bursts, muzzle flashes and impact frames, and steadies flickering warnings.",
                "How much the camera shakes on hits, kills and boss attacks. OFF keeps the camera still.",
                "Controller vibration on hits, dashes, abilities, big kills, bosses and REWRITE. LOW is gentler. Only a connected gamepad vibrates.",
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
