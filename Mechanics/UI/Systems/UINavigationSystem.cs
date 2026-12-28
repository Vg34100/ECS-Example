using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Converts keyboard/controller edge presses into reusable menu navigation commands.
    /// Content systems decide what each cursor entry means; this system owns only input and wrapping.
    /// </summary>
    public class UINavigationSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public void Update(World world)
        {
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            bool up = Pressed(keyboard, _previousKeyboard, Keys.Up) || Pressed(gamePad.DPad.Up, _previousGamePad.DPad.Up) || Pressed(gamePad.ThumbSticks.Left.Y > .6f, _previousGamePad.ThumbSticks.Left.Y > .6f);
            bool down = Pressed(keyboard, _previousKeyboard, Keys.Down) || Pressed(gamePad.DPad.Down, _previousGamePad.DPad.Down) || Pressed(gamePad.ThumbSticks.Left.Y < -.6f, _previousGamePad.ThumbSticks.Left.Y < -.6f);
            bool left = Pressed(keyboard, _previousKeyboard, Keys.Left) || Pressed(gamePad.DPad.Left, _previousGamePad.DPad.Left) || Pressed(gamePad.ThumbSticks.Left.X < -.6f, _previousGamePad.ThumbSticks.Left.X < -.6f);
            bool right = Pressed(keyboard, _previousKeyboard, Keys.Right) || Pressed(gamePad.DPad.Right, _previousGamePad.DPad.Right) || Pressed(gamePad.ThumbSticks.Left.X > .6f, _previousGamePad.ThumbSticks.Left.X > .6f);
            bool confirm = Pressed(keyboard, _previousKeyboard, Keys.Enter) || Pressed(keyboard, _previousKeyboard, Keys.Space) || Pressed(gamePad.Buttons.A, _previousGamePad.Buttons.A);
            bool cancel = Pressed(keyboard, _previousKeyboard, Keys.Escape) || Pressed(keyboard, _previousKeyboard, Keys.Back) || Pressed(gamePad.Buttons.B, _previousGamePad.Buttons.B);
            bool pagePrevious = Pressed(keyboard, _previousKeyboard, Keys.Q) || Pressed(keyboard, _previousKeyboard, Keys.PageUp) || Pressed(gamePad.Buttons.LeftShoulder, _previousGamePad.Buttons.LeftShoulder);
            bool pageNext = Pressed(keyboard, _previousKeyboard, Keys.E) || Pressed(keyboard, _previousKeyboard, Keys.Tab) || Pressed(keyboard, _previousKeyboard, Keys.PageDown) || Pressed(gamePad.Buttons.RightShoulder, _previousGamePad.Buttons.RightShoulder);

            foreach (var entity in world.Query<UIScreenComponent, UISelectionCursorComponent, UISelectionCommandComponent>())
            {
                var screen = world.GetComponent<UIScreenComponent>(entity);
                if (!screen.Visible)
                {
                    // A hidden screen keeps no command: the press that closed it (LAUNCH) used to wait here and fire
                    // again the moment the screen reopened by itself (a Story debrief skipped in one frame).
                    var stale = world.GetComponent<UISelectionCommandComponent>(entity);
                    if (HasAny(stale)) { stale.Clear(); world.AddComponent(entity, stale); }
                    continue;
                }
                var cursor = world.GetComponent<UISelectionCursorComponent>(entity);
                var command = world.GetComponent<UISelectionCommandComponent>(entity);
                command.Clear();
                if (cursor.Count > 0)
                {
                    if (up || left) { cursor.Index = (cursor.Index + cursor.Count - 1) % cursor.Count; command.Previous = true; }
                    if (down || right) { cursor.Index = (cursor.Index + 1) % cursor.Count; command.Next = true; }
                }
                command.Up = up;
                command.Down = down;
                command.Left = left;
                command.Right = right;
                command.Confirm = confirm;
                command.Cancel = cancel;
                command.PagePrevious = pagePrevious;
                command.PageNext = pageNext;
                command.Consumed = true;
                world.AddComponent(entity, cursor);
                world.AddComponent(entity, command);
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }

        private static bool HasAny(UISelectionCommandComponent c) =>
            c.Up || c.Down || c.Left || c.Right || c.Previous || c.Next || c.Confirm || c.Cancel || c.PagePrevious || c.PageNext || c.Consumed;

        private static bool Pressed(KeyboardState current, KeyboardState previous, Keys key) => current.IsKeyDown(key) && previous.IsKeyUp(key);
        private static bool Pressed(ButtonState current, ButtonState previous) => current == ButtonState.Pressed && previous == ButtonState.Released;
        private static bool Pressed(bool current, bool previous) => current && !previous;
    }
}
