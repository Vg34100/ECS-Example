using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Input
{
    public enum InputBindingDevice : byte { None, Key, Mouse }

    public enum InputMouseButton : byte { Left, Right, Middle, XButton1, XButton2 }

    /// <summary>One physical input: a keyboard key or a mouse button (or nothing).</summary>
    public readonly struct InputBinding : IEquatable<InputBinding>
    {
        public InputBindingDevice Device { get; }
        public Keys Key { get; }
        public InputMouseButton Button { get; }

        private InputBinding(InputBindingDevice device, Keys key, InputMouseButton button)
        {
            Device = device; Key = key; Button = button;
        }

        public static InputBinding None => default;
        public static InputBinding FromKey(Keys key) => key == Keys.None ? None : new InputBinding(InputBindingDevice.Key, key, default);
        public static InputBinding FromMouse(InputMouseButton button) => new InputBinding(InputBindingDevice.Mouse, Keys.None, button);

        public bool IsNone => Device == InputBindingDevice.None;

        public bool IsDown(KeyboardState keyboard, MouseState mouse) => Device switch
        {
            InputBindingDevice.Key => keyboard.IsKeyDown(Key),
            InputBindingDevice.Mouse => MouseButtonState(mouse, Button) == ButtonState.Pressed,
            _ => false
        };

        public static ButtonState MouseButtonState(MouseState mouse, InputMouseButton button) => button switch
        {
            InputMouseButton.Left => mouse.LeftButton,
            InputMouseButton.Right => mouse.RightButton,
            InputMouseButton.Middle => mouse.MiddleButton,
            InputMouseButton.XButton1 => mouse.XButton1,
            InputMouseButton.XButton2 => mouse.XButton2,
            _ => ButtonState.Released
        };

        /// <summary>Short on-screen name, e.g. "W", "SPACE", "LMB".</summary>
        public string Label
        {
            get
            {
                if (Device == InputBindingDevice.Mouse)
                    return Button switch { InputMouseButton.Left => "LMB", InputMouseButton.Right => "RMB", InputMouseButton.Middle => "MMB", InputMouseButton.XButton1 => "MOUSE 4", _ => "MOUSE 5" };
                if (Device != InputBindingDevice.Key) return "-";
                return Key switch
                {
                    Keys.LeftShift => "L SHIFT", Keys.RightShift => "R SHIFT",
                    Keys.LeftControl => "L CTRL", Keys.RightControl => "R CTRL",
                    Keys.LeftAlt => "L ALT", Keys.RightAlt => "R ALT",
                    Keys.Escape => "ESC", Keys.Back => "BACKSPACE", Keys.Enter => "ENTER",
                    Keys.OemComma => ",", Keys.OemPeriod => ".", Keys.OemMinus => "-", Keys.OemPlus => "=",
                    Keys.OemQuestion => "/", Keys.OemSemicolon => ";", Keys.OemQuotes => "'", Keys.OemTilde => "`",
                    Keys.OemOpenBrackets => "[", Keys.OemCloseBrackets => "]", Keys.OemPipe => "\\",
                    >= Keys.D0 and <= Keys.D9 => ((int)(Key - Keys.D0)).ToString(),
                    >= Keys.NumPad0 and <= Keys.NumPad9 => "NUM " + (int)(Key - Keys.NumPad0),
                    _ => Key.ToString().ToUpperInvariant()
                };
            }
        }

        /// <summary>Save form: "Key:W", "Mouse:Left", or "" for none.</summary>
        public override string ToString() => Device switch
        {
            InputBindingDevice.Key => "Key:" + Key,
            InputBindingDevice.Mouse => "Mouse:" + Button,
            _ => string.Empty
        };

        public static bool TryParse(string text, out InputBinding binding)
        {
            binding = None;
            if (string.IsNullOrWhiteSpace(text)) return true; // explicit "unbound"
            int colon = text.IndexOf(':');
            if (colon <= 0) return false;
            string kind = text.Substring(0, colon), value = text.Substring(colon + 1);
            if (kind.Equals("Key", StringComparison.OrdinalIgnoreCase) && Enum.TryParse(value, true, out Keys key) && Enum.IsDefined(typeof(Keys), key))
            { binding = FromKey(key); return true; }
            if (kind.Equals("Mouse", StringComparison.OrdinalIgnoreCase) && Enum.TryParse(value, true, out InputMouseButton button) && Enum.IsDefined(typeof(InputMouseButton), button))
            { binding = FromMouse(button); return true; }
            return false;
        }

        public bool Equals(InputBinding other) => Device == other.Device &&
            (Device == InputBindingDevice.None || (Device == InputBindingDevice.Key ? Key == other.Key : Button == other.Button));
        public override bool Equals(object obj) => obj is InputBinding other && Equals(other);
        public override int GetHashCode() => Device == InputBindingDevice.Key ? HashCode.Combine(Device, Key) : HashCode.Combine(Device, Button);
        public static bool operator ==(InputBinding a, InputBinding b) => a.Equals(b);
        public static bool operator !=(InputBinding a, InputBinding b) => !a.Equals(b);
    }

    /// <summary>Keyboard + mouse at one moment; keep the previous one to detect presses.</summary>
    public readonly struct InputSnapshot
    {
        public KeyboardState Keyboard { get; }
        public MouseState Mouse { get; }
        public InputSnapshot(KeyboardState keyboard, MouseState mouse) { Keyboard = keyboard; Mouse = mouse; }

        /// <summary>Reads through <see cref="InputDevices"/>, so autoplay overrides apply.</summary>
        public static InputSnapshot Capture() => new InputSnapshot(InputDevices.Keyboard(), InputDevices.Mouse());

        /// <summary>The first key or mouse button that went down between <paramref name="previous"/> and this snapshot.</summary>
        public InputBinding FirstNewPress(InputSnapshot previous)
        {
            foreach (var key in Keyboard.GetPressedKeys())
                if (key != Keys.None && !previous.Keyboard.IsKeyDown(key)) return InputBinding.FromKey(key);
            foreach (InputMouseButton button in Enum.GetValues(typeof(InputMouseButton)))
                if (InputBinding.MouseButtonState(Mouse, button) == ButtonState.Pressed && InputBinding.MouseButtonState(previous.Mouse, button) == ButtonState.Released)
                    return InputBinding.FromMouse(button);
            return InputBinding.None;
        }
    }

    /// <summary>What <see cref="InputBindingMap.Assign"/> had to do to keep every binding unique.</summary>
    public readonly struct InputBindingChange
    {
        /// <summary>The binding already belonged to another slot, which now holds the assigned slot's old binding.</summary>
        public bool Swapped { get; }
        public string OtherAction { get; }
        public int OtherSlot { get; }
        public InputBinding OtherNow { get; }
        public InputBindingChange(string otherAction, int otherSlot, InputBinding otherNow)
        {
            Swapped = true; OtherAction = otherAction; OtherSlot = otherSlot; OtherNow = otherNow;
        }
    }

    /// <summary>
    /// Named actions (e.g. "Fire") mapped to up to <see cref="SlotsPerAction"/> keys or mouse buttons, with defaults.
    /// Assigning a binding that another slot already uses swaps the two, so a binding never drives two actions.
    /// Persist with <see cref="ToSaveData"/> / <see cref="LoadSaveData"/>. Gamepad input is not part of the map.
    /// </summary>
    public sealed class InputBindingMap
    {
        public const int SlotsPerAction = 2;

        private readonly List<string> _actions = new List<string>();
        private readonly Dictionary<string, InputBinding[]> _defaults = new Dictionary<string, InputBinding[]>();
        private readonly Dictionary<string, InputBinding[]> _current = new Dictionary<string, InputBinding[]>();

        public IReadOnlyList<string> Actions => _actions;

        public InputBindingMap Define(string action, InputBinding primary, InputBinding alternate = default)
        {
            if (_defaults.ContainsKey(action)) throw new ArgumentException($"Action '{action}' is already defined.", nameof(action));
            _actions.Add(action);
            _defaults[action] = new[] { primary, alternate };
            _current[action] = new[] { primary, alternate };
            return this;
        }

        public bool HasAction(string action) => _current.ContainsKey(action);

        public InputBinding Get(string action, int slot) => _current.TryGetValue(action, out var slots) && slot >= 0 && slot < SlotsPerAction ? slots[slot] : InputBinding.None;
        public InputBinding GetDefault(string action, int slot) => _defaults.TryGetValue(action, out var slots) && slot >= 0 && slot < SlotsPerAction ? slots[slot] : InputBinding.None;

        /// <summary>The first slot bound to <paramref name="binding"/>, or false.</summary>
        public bool TryFindOwner(InputBinding binding, out string action, out int slot)
        {
            action = null; slot = -1;
            if (binding.IsNone) return false;
            foreach (var name in _actions)
                for (int i = 0; i < SlotsPerAction; i++)
                    if (_current[name][i] == binding) { action = name; slot = i; return true; }
            return false;
        }

        /// <summary>True when the binding in this slot is also used by another slot (only possible via loaded data).</summary>
        public bool HasConflict(string action, int slot)
        {
            var binding = Get(action, slot);
            if (binding.IsNone) return false;
            foreach (var name in _actions)
                for (int i = 0; i < SlotsPerAction; i++)
                    if ((name != action || i != slot) && _current[name][i] == binding) return true;
            return false;
        }

        /// <summary>True when neither slot of the action has a binding.</summary>
        public bool IsUnbound(string action)
        {
            for (int i = 0; i < SlotsPerAction; i++) if (!Get(action, i).IsNone) return false;
            return true;
        }

        public InputBindingChange Assign(string action, int slot, InputBinding binding)
        {
            if (!_current.TryGetValue(action, out var slots)) throw new ArgumentException($"Unknown action '{action}'.", nameof(action));
            if (slot < 0 || slot >= SlotsPerAction) throw new ArgumentOutOfRangeException(nameof(slot));
            var previous = slots[slot];
            if (previous == binding) return default;
            InputBindingChange change = default;
            if (TryFindOwner(binding, out var otherAction, out int otherSlot))
            {
                _current[otherAction][otherSlot] = previous;
                change = new InputBindingChange(otherAction, otherSlot, previous);
            }
            slots[slot] = binding;
            return change;
        }

        public void Clear(string action, int slot)
        {
            if (_current.TryGetValue(action, out var slots) && slot >= 0 && slot < SlotsPerAction) slots[slot] = InputBinding.None;
        }

        public void ResetToDefaults()
        {
            foreach (var action in _actions) _current[action] = (InputBinding[])_defaults[action].Clone();
        }

        public bool IsDown(string action, KeyboardState keyboard, MouseState mouse)
        {
            if (!_current.TryGetValue(action, out var slots)) return false;
            for (int i = 0; i < SlotsPerAction; i++) if (slots[i].IsDown(keyboard, mouse)) return true;
            return false;
        }

        public bool IsDown(string action, InputSnapshot now) => IsDown(action, now.Keyboard, now.Mouse);

        /// <summary>Reads the devices through <see cref="InputDevices"/>.</summary>
        public bool IsDown(string action) => IsDown(action, InputSnapshot.Capture());

        /// <summary>True on the frame any of the action's bindings goes down.</summary>
        public bool WasPressed(string action, InputSnapshot now, InputSnapshot previous)
        {
            if (!_current.TryGetValue(action, out var slots)) return false;
            for (int i = 0; i < SlotsPerAction; i++)
                if (slots[i].IsDown(now.Keyboard, now.Mouse) && !slots[i].IsDown(previous.Keyboard, previous.Mouse)) return true;
            return false;
        }

        /// <summary>Action name to slot strings ("Key:W", "Mouse:Left", "" = unbound).</summary>
        public Dictionary<string, string[]> ToSaveData()
        {
            var data = new Dictionary<string, string[]>();
            foreach (var action in _actions)
            {
                var slots = _current[action];
                var saved = new string[SlotsPerAction];
                for (int i = 0; i < SlotsPerAction; i++) saved[i] = slots[i].ToString();
                data[action] = saved;
            }
            return data;
        }

        /// <summary>
        /// Starts from the defaults, then applies saved slots. Unknown actions and unreadable entries are ignored
        /// (that slot keeps its default); a saved binding that would duplicate an earlier one is dropped.
        /// </summary>
        public void LoadSaveData(IDictionary<string, string[]> data)
        {
            ResetToDefaults();
            if (data == null) return;
            foreach (var action in _actions)
            {
                if (!data.TryGetValue(action, out var saved) || saved == null) continue;
                for (int i = 0; i < SlotsPerAction && i < saved.Length; i++)
                    if (InputBinding.TryParse(saved[i], out var binding)) _current[action][i] = binding;
            }
            // Keep bindings unique: the first owner (action order, then slot) wins.
            var seen = new HashSet<InputBinding>();
            foreach (var action in _actions)
                for (int i = 0; i < SlotsPerAction; i++)
                {
                    var binding = _current[action][i];
                    if (binding.IsNone) continue;
                    if (!seen.Add(binding)) _current[action][i] = InputBinding.None;
                }
        }
    }
}
