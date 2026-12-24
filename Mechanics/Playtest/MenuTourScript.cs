using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Playtest
{
    /// <summary>
    /// Footage helper: taps keys at fixed times (seconds since the bot started), e.g. to open and walk the settings and
    /// pause menus for screenshots. Parse "2:Down 2.6:Enter 3.5:Down*5@0.8" (key*count@gap repeats).
    /// </summary>
    public sealed class MenuTourScript
    {
        private readonly List<(float Time, Keys Key)> _taps = new List<(float, Keys)>();
        private int _next;

        public IReadOnlyList<(float Time, Keys Key)> Taps => _taps;

        public static MenuTourScript Parse(string script)
        {
            var tour = new MenuTourScript();
            foreach (var token in (script ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = token.IndexOf(':');
                if (colon <= 0) continue;
                float t = float.Parse(token.Substring(0, colon), System.Globalization.CultureInfo.InvariantCulture);
                string rest = token.Substring(colon + 1);
                int count = 1; float gap = .8f;
                int at = rest.IndexOf('@');
                if (at > 0) { gap = float.Parse(rest.Substring(at + 1), System.Globalization.CultureInfo.InvariantCulture); rest = rest.Substring(0, at); }
                int star = rest.IndexOf('*');
                if (star > 0) { count = int.Parse(rest.Substring(star + 1)); rest = rest.Substring(0, star); }
                var key = Enum.Parse<Keys>(rest, true);
                for (int i = 0; i < count; i++) tour._taps.Add((t + i * gap, key));
            }
            tour._taps.Sort((a, b) => a.Time.CompareTo(b.Time));
            return tour;
        }

        public bool Done => _next >= _taps.Count;

        /// <summary>Taps every key whose time has come (one per call, so two taps never land in one frame).</summary>
        public void Step(float time, BotInput input)
        {
            if (_next < _taps.Count && time >= _taps[_next].Time) { input.Tap(_taps[_next].Key); _next++; }
        }
    }
}
