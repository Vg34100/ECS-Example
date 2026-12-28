namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Input guard for a menu that can open on its own (a mission ends, the run is lost) while the player is still
    /// pressing things for gameplay. When the menu opens (closed -> open) it ignores confirm / back / clicks for
    /// <c>openFrames</c> frames; when it changes to another screen the caller wants guarded, for <c>changeFrames</c>.
    /// A pointer button held when the guard armed (or pressed while it is up) never counts as a click on release:
    /// only a press that starts after the guard is a click. Feed it every frame, open or not.
    /// </summary>
    public struct UIOpenInputGuard
    {
        private bool _seen, _wasOpen, _pointerStale;
        private int _screen, _frames;

        /// <summary>Frames of lockout left.</summary>
        public int FramesLeft => _frames;

        /// <summary>True on the frame the menu opened or its screen changed (callers re-seat a cursor kept elsewhere).</summary>
        public bool Changed { get; private set; }

        /// <summary>
        /// One frame. <paramref name="open"/>: the menu is up; <paramref name="screen"/>: which screen it shows;
        /// <paramref name="pointerDown"/>: the pointer's main button is held; <paramref name="changeFrames"/>: lockout for a
        /// screen change (0 = changes are not guarded). Returns true when the menu may take input this frame.
        /// </summary>
        public bool Update(bool open, int screen, bool pointerDown, int openFrames, int changeFrames)
        {
            if (!_seen) { _seen = true; _wasOpen = open; _screen = screen; Changed = false; return true; }
            Changed = open && (!_wasOpen || screen != _screen);
            if (open && !_wasOpen) Arm(openFrames, pointerDown);
            else if (open && screen != _screen && changeFrames > 0) Arm(changeFrames, pointerDown);
            _wasOpen = open;
            _screen = screen;
            if (!open) { _frames = 0; return true; }
            if (_frames > 0)
            {
                _frames--;
                if (pointerDown) _pointerStale = true;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Filters a click (the pointer's release this frame): false while the release belongs to a press from before the
        /// guard. <paramref name="pointerDown"/> is the button state now.
        /// </summary>
        public bool FilterClick(bool clicked, bool pointerDown)
        {
            if (!_pointerStale) return clicked;
            if (!pointerDown) _pointerStale = false; // that press is over; the next one counts
            return false;
        }

        private void Arm(int frames, bool pointerDown)
        {
            _frames = frames;
            _pointerStale = pointerDown;
        }
    }
}
