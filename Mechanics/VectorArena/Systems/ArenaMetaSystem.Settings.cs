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

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Settings (screen 6) and Controls / key rebinding (screen 17).</summary>
    public partial class ArenaMetaSystem
    {
        public const int SettingsScreen = 6, ControlsScreen = 17;

        // Settings rows (screen 6).
        private const int SetDisplay = 0, SetFilters = 1, SetCurvature = 2, SetChromatic = 3, SetVignette = 4,
            SetReducedFlashing = 5, SetUiScale = 6, SetMaster = 7, SetSfx = 8, SetMute = 9, SetControls = 10;
        public const int SettingsEntryCount = 11;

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
                    meta.ReducedFlashing = !meta.ReducedFlashing;
                    settings.ReducedFlashing = meta.ReducedFlashing;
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
                case SetMute:
                    settings.Muted = !settings.Muted;
                    VectorAudioService.Muted = settings.Muted;
                    break;
                default:
                    return;
            }
            VectorSaveService.SaveSettings();
            ApplySettings(world, meta);
            Save(meta);
        }

        /// <summary>Screen 6 input. Up/Down move, Left/Right adjust, Confirm cycles or opens Controls.</summary>
        private void UpdateSettingsScreen(World world, ref ArenaMetaProgressionComponent meta, UISelectionCommandComponent command, bool confirm)
        {
            int row = Math.Clamp(meta.MenuSelection, 0, SettingsEntryCount - 1);
            if (confirm && row == SetControls)
            {
                _controlsStatus = string.Empty;
                PushMenuScreen(ref meta, ControlsScreen);
                return;
            }
            if (confirm) ChangeSetting(world, ref meta, row, 1, wrap: true);
            else if (command.Left || command.Right)
            {
                if (row == SetControls) return;
                VectorAudioService.PlayUi();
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
                VectorAudioService.PlayUi();
                return true;
            }
            if (press == InputBinding.FromKey(Keys.F11))
            {
                _controlsStatus = "F11 IS RESERVED FOR FULLSCREEN. PRESS ANOTHER KEY";
                VectorAudioService.PlayWarning();
                return true;
            }
            var map = VectorControls.Map;
            string action = map.Actions[_captureSlot / InputBindingMap.SlotsPerAction];
            int slot = _captureSlot % InputBindingMap.SlotsPerAction;
            var change = map.Assign(action, slot, press);
            _controlsStatus = $"{VectorControls.Label(action)} = {press.Label}";
            if (change.Swapped)
                _controlsStatus += change.OtherNow.IsNone
                    ? $"   //   {press.Label} WAS ON {VectorControls.Label(change.OtherAction)}: THAT SLOT IS NOW EMPTY"
                    : $"   //   SWAPPED: {VectorControls.Label(change.OtherAction)} NOW USES {change.OtherNow.Label}";
            _captureSlot = -1;
            // The click that picked a mouse button would otherwise "confirm" the slot again on release.
            if (now.Mouse.LeftButton == ButtonState.Pressed) _ignoreNextLeftRelease = true;
            VectorAudioService.PlayConfirm();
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
                VectorAudioService.PlayUi();
                VectorSaveService.SaveSettings();
            }
        }

        private static int FindSettingsPointer(int screen, Point point)
        {
            var bounds = new Rectangle(0, 0, 1280, 720);
            if (screen == SettingsScreen) return UIMenuGeometry.FindListRow(bounds, SettingsEntryCount, point);
            return UIMenuGeometry.FindBinding(bounds, VectorControls.Map.Actions.Count, InputBindingMap.SlotsPerAction, point);
        }

        /// <summary>Menu contents for screen 6.</summary>
        private static void FillSettingsMenu(ref UISelectionMenuComponent menu, ArenaMetaProgressionComponent meta)
        {
            var settings = VectorSaveService.Settings;
            menu.Title = "SETTINGS";
            menu.Entries = new[]
            {
                $"DISPLAY // {(settings.Fullscreen ? "FULLSCREEN" : "WINDOWED")}",
                $"POST PROCESS // {(meta.FiltersEnabled ? "ON" : "OFF")}",
                $"CRT CURVATURE // {Percent(settings.CrtCurvature, CurvatureMax)}{(meta.FiltersEnabled ? "" : " (POST PROCESS OFF)")}",
                $"CHROMATIC FRINGE // {Percent(settings.ChromaticOffset, ChromaticMax)}{(meta.FiltersEnabled ? "" : " (POST PROCESS OFF)")}",
                $"VIGNETTE // {Percent(settings.VignetteStrength, VignetteMax)}{(meta.FiltersEnabled ? "" : " (POST PROCESS OFF)")}",
                $"REDUCED FLASHING // {(meta.ReducedFlashing ? "ON" : "OFF")}",
                $"UI SCALE // {UIScaling.Clamp(meta.UiScale):0.0}x",
                $"MASTER VOLUME // {(settings.Muted ? "MUTED" : $"{(int)Math.Round(settings.MasterVolume * 100)}%")}",
                $"SFX VOLUME // {(int)Math.Round(settings.SfxVolume * 100)}%",
                $"MUTE AUDIO // {(settings.Muted ? "ON" : "OFF")}",
                "CONTROLS >"
            };
            menu.Details = new[]
            {
                "Borderless fullscreen at your desktop resolution, letterboxed. F11 or Alt+Enter also toggles. The window can be resized.",
                "Toggle VECTOR's CRT presentation filter (curvature, chromatic fringe, vignette).",
                "Screen bulge toward the corners. LEFT/RIGHT to adjust, ENTER to cycle.",
                "Red/blue colour fringe toward the screen edges. LEFT/RIGHT to adjust, ENTER to cycle.",
                "Darkening toward the screen corners. LEFT/RIGHT to adjust, ENTER to cycle.",
                "Tones down hit flashes, i-frame blinking, kill bursts, muzzle flashes and camera shake.",
                "HUD scale 0.8x-1.3x. Below 1.0x menus shrink too (useful with strong curvature or TV overscan).",
                "Adjust overall master audio output level.",
                "Adjust procedural weapon and impact sound effects volume.",
                "Mute or unmute all sound playback.",
                "Rebind keyboard and mouse controls. The gamepad layout is fixed."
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
