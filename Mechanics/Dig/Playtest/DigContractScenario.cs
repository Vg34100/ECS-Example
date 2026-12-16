using System;
using System.Globalization;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// CONTRACT footage keys (same --scenario text as DigPlaytestScenario, which ignores them): contract:N (the first
    /// contract built is number N), day:N (it starts on day N, 1-based), banked:N (haul already banked), dayfor:N (every
    /// day lasts N s instead of DigContractRules.DaySeconds: short clips of a whole day). Footage only.
    /// </summary>
    public sealed class DigContractScenario
    {
        public int Contract;
        public int Day;
        public int? Banked;
        public float? DaySeconds;
        private bool _firstUsed;

        public static DigContractScenario Parse(string text)
        {
            var s = new DigContractScenario();
            if (string.IsNullOrWhiteSpace(text)) return s;
            foreach (var part in text.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split(':', 2);
                if (kv.Length < 2) continue;
                if (!float.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float n)) continue;
                switch (kv[0].Trim().ToLowerInvariant())
                {
                    case "contract": s.Contract = Math.Max(1, (int)n); break;
                    case "day": s.Day = Math.Max(0, (int)n - 1); break;
                    case "banked": s.Banked = Math.Max(0, (int)n); break;
                    case "dayfor": s.DaySeconds = Math.Max(5f, n); break;
                }
            }
            return s;
        }

        /// <summary>The contract a fresh CONTRACT run starts with (the scenario's contract/day/banked once, then plain).</summary>
        public DigContractState FirstContract(int seed, int contract)
        {
            var state = DigContractState.New(seed, _firstUsed || Contract <= 0 ? contract : Contract);
            if (!_firstUsed)
            {
                state.Day = Math.Clamp(Day, 0, state.Days - 1);
                if (Banked.HasValue) state.Banked = Banked.Value;
            }
            _firstUsed = true;
            return state;
        }

        /// <summary>After a day is built: the footage day length.</summary>
        public void ApplyToDay(World world)
        {
            if (!DaySeconds.HasValue || !DigWorldUtils.TryGetRun(world, out var e, out var run) || run.Mode != DigMode.Contract) return;
            run.TimeLimit = DaySeconds.Value;
            world.AddComponent(e, run);
        }
    }
}
