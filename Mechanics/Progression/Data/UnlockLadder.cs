using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Progression.Data
{
    /// <summary>One step of an unlock ladder: <see cref="Id"/> opens once counter <see cref="Counter"/> reaches <see cref="Target"/>.
    /// <see cref="Minute"/> is the play time (minutes) the step is planned for, so a pacing curve can be checked.</summary>
    public sealed class UnlockStep
    {
        public string Id { get; init; } = "";
        public string Counter { get; init; } = "";
        public int Target { get; init; } = 1;
        public float Minute { get; init; }
        public string Label { get; init; } = "";
    }

    /// <summary>
    /// Pacing: what opens when, as data. Each step names a counter the game keeps (runs played, best wave, bosses beaten)
    /// and a target. <see cref="IsOpen"/> asks one step; <see cref="LargestGap"/> checks a planned curve ("something new
    /// every 10-15 minutes"). Steps must be listed in planned order (minutes never go down).
    /// </summary>
    public sealed class UnlockLadder
    {
        private readonly UnlockStep[] _steps;
        public UnlockLadder(IEnumerable<UnlockStep> steps)
        {
            _steps = steps.ToArray();
            var ids = new HashSet<string>();
            for (int i = 0; i < _steps.Length; i++)
            {
                if (string.IsNullOrEmpty(_steps[i].Id) || !ids.Add(_steps[i].Id)) throw new ArgumentException($"unlock step '{_steps[i].Id}' is empty or repeated");
                if (i > 0 && _steps[i].Minute < _steps[i - 1].Minute) throw new ArgumentException($"unlock step '{_steps[i].Id}' is planned before the one above it");
            }
        }

        public IReadOnlyList<UnlockStep> Steps => _steps;
        public UnlockStep Get(string id) => _steps.FirstOrDefault(s => s.Id == id);

        public static bool IsOpen(UnlockStep step, Func<string, int> counter) =>
            step == null || string.IsNullOrEmpty(step.Counter) || counter(step.Counter) >= step.Target;

        public IEnumerable<UnlockStep> Open(Func<string, int> counter) => _steps.Where(s => IsOpen(s, counter));

        /// <summary>The longest planned wait (minutes) between consecutive steps up to <paramref name="untilMinute"/>.</summary>
        public float LargestGap(float untilMinute)
        {
            float gap = 0f, previous = 0f;
            foreach (var step in _steps)
            {
                if (step.Minute > untilMinute) break;
                gap = Math.Max(gap, step.Minute - previous);
                previous = step.Minute;
            }
            return gap;
        }
    }
}
