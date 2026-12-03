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

        public void Hold(Keys key, bool down) { if (down) _held.Add(key); else _held.Remove(key); }
        public bool IsHeld(Keys key) => _held.Contains(key);
        public void ReleaseAll() { _held.Clear(); LeftButton = RightButton = false; }

        /// <summary>Presses a key for one frame (the next update sees it down, the one after sees it up).</summary>
        public void Tap(Keys key) => _tapped.Add(key);

        /// <summary>Moves the mouse and presses the left button for two frames.</summary>
        public void Click(Vector2 position) { MousePosition = position; _clickFrames = 2; }

        /// <summary>Called once per update after the game has read input.</summary>
        public void EndFrame()
        {
            _tapped.Clear();
            if (_clickFrames > 0) _clickFrames--;
        }

        public KeyboardState Keyboard() => new KeyboardState(_held.Concat(_tapped).Distinct().ToArray());

        public MouseState Mouse() => new MouseState((int)MousePosition.X, (int)MousePosition.Y, 0,
            LeftButton || _clickFrames > 0 ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released,
            RightButton ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released, ButtonState.Released);

        public GamePadState GamePad() => GamePadState.Default; // disconnected: mouse owns aim
    }
}
