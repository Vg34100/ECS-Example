using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Playtest
{
    /// <summary>Virtual devices a bot writes to. Installed as <see cref="InputDevices.Override"/> during autoplay.</summary>
    public sealed class BotInput : IInputSource
    {
        private readonly HashSet<Keys> _held = new HashSet<Keys>();
        private readonly HashSet<Keys> _tapped = new HashSet<Keys>();
        private int _clickFrames;

        /// <summary>Mouse position in window pixels (the 1280x720 back buffer).</summary>
        public Vector2 MousePosition = new Vector2(640, 360);
        public bool LeftButton;
        public bool RightButton;
        /// <summary>Cumulative mouse wheel value (add or subtract 120 per notch to scroll).</summary>
        public int ScrollWheel;

        private readonly HashSet<InputMouseButton> _heldButtons = new HashSet<InputMouseButton>();
        private readonly HashSet<Buttons> _tappedPad = new HashSet<Buttons>();

        /// <summary>A virtual controller: off by default (mouse owns aim). Bots that film pad navigation turn it on and
        /// tap buttons with <see cref="TapButton"/>; prompts then follow the pad.</summary>
        public bool PadConnected;

        /// <summary>Presses a pad button for one frame (needs <see cref="PadConnected"/>).</summary>
        public void TapButton(Buttons button) => _tappedPad.Add(button);

        public void Hold(Keys key, bool down) { if (down) _held.Add(key); else _held.Remove(key); }
        public bool IsHeld(Keys key) => _held.Contains(key);
        public void ReleaseAll() { _held.Clear(); _heldButtons.Clear(); LeftButton = RightButton = false; }

        /// <summary>Holds whatever a rebindable action is bound to (key or mouse button), so bots follow custom bindings.</summary>
        public void Hold(InputBinding binding, bool down)
        {
            if (binding.Device == InputBindingDevice.Key) Hold(binding.Key, down);
            else if (binding.Device == InputBindingDevice.Mouse) { if (down) _heldButtons.Add(binding.Button); else _heldButtons.Remove(binding.Button); }
        }

        /// <summary>
        /// Holds one binding of the action: a key if it has one (a held mouse button released as a menu opens would
        /// click whatever the cursor is over), else its mouse button.
        /// </summary>
        public void Hold(InputBindingMap map, string action, bool down)
        {
            InputBinding chosen = InputBinding.None;
            for (int slot = 0; slot < InputBindingMap.SlotsPerAction; slot++)
            {
                var binding = map.Get(action, slot);
                if (binding.Device == InputBindingDevice.Key) { chosen = binding; break; }
                if (chosen.IsNone) chosen = binding;
            }
            if (!chosen.IsNone) Hold(chosen, down);
        }

        /// <summary>Presses a key for one frame (the next update sees it down, the one after sees it up).</summary>
        public void Tap(Keys key) => _tapped.Add(key);

        /// <summary>Moves the mouse and presses the left button for two frames.</summary>
        public void Click(Vector2 position) { MousePosition = position; _clickFrames = 2; }

        /// <summary>Called once per update after the game has read input.</summary>
        public void EndFrame()
        {
            _tapped.Clear();
            _tappedPad.Clear();
            if (_clickFrames > 0) _clickFrames--;
        }

        public KeyboardState Keyboard() => new KeyboardState(_held.Concat(_tapped).Distinct().ToArray());

        public MouseState Mouse() => new MouseState((int)MousePosition.X, (int)MousePosition.Y, ScrollWheel,
            LeftButton || _clickFrames > 0 || _heldButtons.Contains(InputMouseButton.Left) ? ButtonState.Pressed : ButtonState.Released,
            _heldButtons.Contains(InputMouseButton.Middle) ? ButtonState.Pressed : ButtonState.Released,
            RightButton || _heldButtons.Contains(InputMouseButton.Right) ? ButtonState.Pressed : ButtonState.Released,
            _heldButtons.Contains(InputMouseButton.XButton1) ? ButtonState.Pressed : ButtonState.Released,
            _heldButtons.Contains(InputMouseButton.XButton2) ? ButtonState.Pressed : ButtonState.Released);

        public GamePadState GamePad() => PadConnected
            ? new GamePadState(Vector2.Zero, Vector2.Zero, 0f, 0f, _tappedPad.ToArray())
            : GamePadState.Default; // disconnected unless a bot plugs the virtual pad in: mouse owns aim
    }
}
