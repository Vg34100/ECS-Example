using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ECS_Base.Mechanics.Core
{
    /// <summary>
    /// Opt-in per-system frame timing (dev/playtest <c>--perf</c>): hook <see cref="OnSystemTimed"/> into
    /// <see cref="SystemManager.Timing"/>, call <see cref="EndFrame"/> once per frame; every <see cref="ReportEvery"/>
    /// frames it writes <c>[perf]</c> lines (update/draw ms per frame: mean, p95 and worst, then the costliest systems)
    /// through <see cref="Output"/>.
    /// </summary>
    public sealed class FrameProfiler
    {
        public int ReportEvery = 600;
        public Action<string> Output = Console.WriteLine;
        /// <summary>Optional extra text for each report (e.g. entity counts).</summary>
        public Func<string> Context;

        private readonly Dictionary<string, double> _bySystem = new Dictionary<string, double>();
        private readonly List<double> _updateFrames = new List<double>(), _drawFrames = new List<double>();
        private double _update, _draw;
        private int _report;

        public void OnSystemTimed(object system, bool draw, double ms)
        {
            string key = system.GetType().Name + (draw ? " (draw)" : "");
            _bySystem[key] = (_bySystem.TryGetValue(key, out double t) ? t : 0) + ms;
            if (draw) _draw += ms; else _update += ms;
        }

        public void EndFrame()
        {
            _updateFrames.Add(_update);
            _drawFrames.Add(_draw);
            _update = _draw = 0;
            if (_updateFrames.Count >= ReportEvery) Report();
        }

        public void Report()
        {
            int frames = _updateFrames.Count;
            if (frames == 0) return;
            _report++;
            string Stats(List<double> list)
            {
                var sorted = list.OrderBy(v => v).ToList();
                return string.Format(CultureInfo.InvariantCulture, "mean {0:0.00} p95 {1:0.00} max {2:0.00}", sorted.Average(), sorted[(int)(sorted.Count * .95)], sorted[^1]);
            }
            Output(string.Format(CultureInfo.InvariantCulture, "[perf] report {0}: {1} frames; update ms {2}; draw ms {3}{4}", _report, frames, Stats(_updateFrames), Stats(_drawFrames), Context != null ? "; " + Context() : ""));
            foreach (var pair in _bySystem.OrderByDescending(p => p.Value).Take(12))
                Output(string.Format(CultureInfo.InvariantCulture, "[perf]   {0,-44} {1,7:0.000} ms/frame", pair.Key, pair.Value / frames));
            _bySystem.Clear();
            _updateFrames.Clear();
            _drawFrames.Clear();
        }
    }
}
