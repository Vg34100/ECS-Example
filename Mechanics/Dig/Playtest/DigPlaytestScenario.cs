using System;
using System.Globalization;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Autoplay setup for Dig (--scenario, keys split by '/', values after ':'), e.g. <c>seed:7/skip:hub/iron:200</c>.
    /// Keys: seed:N (run seeds), skip:title (start at the hub) | skip:hub (start in a run), iron:N and relics:N (hub
    /// currency), debtleft:N (debt nearly paid: see the win screen), hp:N, air:N (DIVE air), closeup (start at max zoom),
    /// divefor:N (bot digs down N s before heading home), feel (stamp the feel test course; use with bot feel), collapse
    /// (stamp the cave-in course; use with bot collapse), stress:off (LOAD-BEARING rock off: the simple support rule). The art agent owns style:/zoom:/stylecycle:/map: keys.
    /// </summary>
    public sealed class DigPlaytestScenario
    {
        public int Seed;
        public DigScreen? StartScreen;
        public int? Iron, Relics, DebtLeft;
        public float? Health, Air;
        public bool Closeup;
        /// <summary>Stamp the movement/digging test course (DigFeelCourse) into the run map.</summary>
        public bool Feel;
        /// <summary>Stamp the cave-in test course (DigCollapseCourse) into the run map.</summary>
        public bool Collapse;
        /// <summary>stress:off|on: the LOAD-BEARING hook (null = leave the session preference alone).</summary>
        public bool? LoadBearing;
        public float DiveFor = 12f;
        private bool _metaApplied;

        public static DigPlaytestScenario Parse(string text)
        {
            var s = new DigPlaytestScenario();
            if (string.IsNullOrWhiteSpace(text)) return s;
            foreach (var part in text.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split(':', 2);
                string key = kv[0].Trim().ToLowerInvariant();
                string value = kv.Length > 1 ? kv[1].Trim() : string.Empty;
                float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number);
                switch (key)
                {
                    case "seed": s.Seed = (int)number; break;
                    case "skip": s.StartScreen = value == "hub" ? DigScreen.Run : DigScreen.Hub; break;
                    case "iron": s.Iron = (int)number; break;
                    case "relics": s.Relics = (int)number; break;
                    case "debtleft": s.DebtLeft = (int)number; break;
                    case "hp": s.Health = number; break;
                    case "air": s.Air = number; break;
                    case "closeup": s.Closeup = true; break;
                    case "feel": s.Feel = true; break;
                    case "collapse": s.Collapse = true; break;
                    case "stress": s.LoadBearing = value != "off"; break;
                    case "divefor": s.DiveFor = number; break;
                }
            }
            return s;
        }

        /// <summary>Once per process (autoplay saves are a sandbox copy).</summary>
        public void ApplyToMeta(DigMetaState meta)
        {
            if (_metaApplied || meta == null) return;
            _metaApplied = true;
            if (Iron.HasValue) meta.Iron = Iron.Value;
            if (Relics.HasValue) meta.Relics = Relics.Value;
            if (DebtLeft.HasValue) { meta.DebtPaid = Math.Max(0, meta.DebtTotal - DebtLeft.Value); meta.SentenceServed = false; }
        }

        public void ApplyToRun(World world)
        {
            foreach (var e in world.Query<DigPlayerComponent, StatsComponent>())
            {
                if (!Health.HasValue) break;
                var stats = world.GetComponent<StatsComponent>(e);
                stats.Health = Math.Min(stats.MaxHealth, Health.Value);
                world.AddComponent(e, stats);
                break;
            }
            foreach (var e in world.Query<DigRunComponent>())
            {
                if (!Air.HasValue) break;
                var run = world.GetComponent<DigRunComponent>(e);
                if (run.Mode == DigMode.Dive) { run.Oxygen = Math.Min(run.OxygenMax, Air.Value); world.AddComponent(e, run); }
                break;
            }
            if (Feel)
                ECS_Base.Mechanics.Dig.Playtest.DigFeelCourse.Build(world);
            if (Collapse)
                ECS_Base.Mechanics.Dig.Playtest.DigCollapseCourse.Build(world);
            if (Closeup)
                foreach (var e in world.Query<DigCameraComponent>())
                {
                    var cam = world.GetComponent<DigCameraComponent>(e);
                    cam.TargetZoom = cam.MaxZoom;
                    world.AddComponent(e, cam);
                    break;
                }
        }
    }
}
