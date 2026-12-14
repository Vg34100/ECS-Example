using System;
using System.Linq;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>Run HUD look: A = cleaned plates (corners), B = diegetic helmet visor + wrist strap at the screen edges,
    /// C = minimal (readouts float by the miner; the full panel only on demand: TAB or when something changes).</summary>
    public enum DigHudVariant { A = 0, B = 1, C = 2 }

    /// <summary>Ambient particles: Off, A = lamp-lit dust motes, B = drips and falling grit from ceilings,
    /// C = biome glow (topsoil fireflies, cavern spores, deep embers).</summary>
    public enum DigAmbientVariant { Off = 0, A = 1, B = 2, C = 3 }

    /// <summary>Back wall / far layer: Off = the CARVED back walls as they were, A = depth-shaded strata (no parallax),
    /// B = parallax rock strata behind the tunnels, C = parallax cave silhouettes in biome fog. Stone-brick walls
    /// (cavern slate blocks, shop planks) stay exactly as they are in every variant.</summary>
    public enum DigBackdropVariant { Off = 0, A = 1, B = 2, C = 3 }

    /// <summary>The presentation variants of a world (one entity; missing = defaults).</summary>
    public struct DigPresentationComponent
    {
        public DigHudVariant Hud;
        public DigAmbientVariant Ambient;
        public DigBackdropVariant Backdrop;
    }

    /// <summary>Variants chosen this session (scenario keys hud:/ambient:/bg:, dev keys F9/F10/F12), kept by the config
    /// across Dig's per-screen world rebuilds.</summary>
    public sealed class DigPresentationPreference
    {
        public DigHudVariant Hud = DigPresentation.DefaultHud;
        public DigAmbientVariant Ambient = DigPresentation.DefaultAmbient;
        public DigBackdropVariant Backdrop = DigPresentation.DefaultBackdrop;

        /// <summary>Reads hud:A|B|C, ambient:off|A|B|C and bg:off|A|B|C from a '/'-separated scenario string.</summary>
        public void ApplyScenario(string scenario)
        {
            if (string.IsNullOrWhiteSpace(scenario)) return;
            foreach (var raw in scenario.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = raw.Split(':', 2);
                string key = kv[0].Trim().ToLowerInvariant();
                string value = kv.Length > 1 ? kv[1].Trim() : string.Empty;
                switch (key)
                {
                    case "hud": if (DigPresentation.TryParse(value, out DigHudVariant hud)) Hud = hud; break;
                    case "ambient": if (DigPresentation.TryParse(value, out DigAmbientVariant ambient)) Ambient = ambient; break;
                    case "bg": if (DigPresentation.TryParse(value, out DigBackdropVariant bg)) Backdrop = bg; break;
                }
            }
        }
    }

    public static class DigPresentation
    {
        public const DigHudVariant DefaultHud = DigHudVariant.A;
        public const DigAmbientVariant DefaultAmbient = DigAmbientVariant.A;
        public const DigBackdropVariant DefaultBackdrop = DigBackdropVariant.Off;

        public static DigPresentationComponent Get(World world)
        {
            foreach (var e in world.Query<DigPresentationComponent>())
                return world.GetComponent<DigPresentationComponent>(e);
            return new DigPresentationComponent { Hud = DefaultHud, Ambient = DefaultAmbient, Backdrop = DefaultBackdrop };
        }

        public static void Set(World world, DigPresentationComponent value)
        {
            foreach (var e in world.Query<DigPresentationComponent>())
            {
                world.AddComponent(e, value);
                return;
            }
            world.AddComponent(world.CreateEntity(), value);
        }

        public static bool TryParse<T>(string value, out T variant) where T : struct, Enum
        {
            variant = default;
            if (string.IsNullOrWhiteSpace(value)) return false;
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase) || value.Equals("classic", StringComparison.OrdinalIgnoreCase)) value = "Off";
            return Enum.TryParse(value.Trim(), true, out variant) && Enum.IsDefined(typeof(T), variant);
        }

        public static T Next<T>(T value) where T : struct, Enum
        {
            var all = Enum.GetValues<T>();
            int i = Array.IndexOf(all, value);
            return all[(i + 1) % all.Length];
        }

        public static string Name(DigHudVariant v) => v switch
        {
            DigHudVariant.B => "HUD B: VISOR + WRIST",
            DigHudVariant.C => "HUD C: MINIMAL",
            _ => "HUD A: PLATES",
        };

        public static string Name(DigAmbientVariant v) => v switch
        {
            DigAmbientVariant.A => "AMBIENT A: DUST MOTES",
            DigAmbientVariant.B => "AMBIENT B: DRIPS + GRIT",
            DigAmbientVariant.C => "AMBIENT C: SPORES + EMBERS",
            _ => "AMBIENT OFF",
        };

        public static string Name(DigBackdropVariant v) => v switch
        {
            DigBackdropVariant.A => "BACKGROUND A: DEEP STRATA",
            DigBackdropVariant.B => "BACKGROUND B: PARALLAX ROCK",
            DigBackdropVariant.C => "BACKGROUND C: FOG SILHOUETTES",
            _ => "BACKGROUND OFF",
        };
    }

    /// <summary>
    /// Keeps the world's <see cref="DigPresentationComponent"/> in step with the session preference, and (dev builds)
    /// F9 cycles the HUD, F10 the ambience, F12 the background, each with a short label.
    /// </summary>
    public sealed class DigPresentationSystem
    {
        private readonly DigPresentationPreference _preference;
        private KeyboardState _previous;

        public DigPresentationSystem(DigPresentationPreference preference)
        {
            _preference = preference ?? new DigPresentationPreference();
        }

        public void Update(World world, float deltaTime)
        {
            var want = new DigPresentationComponent { Hud = _preference.Hud, Ambient = _preference.Ambient, Backdrop = _preference.Backdrop };
            var have = DigPresentation.Get(world);
            if (!world.Query<DigPresentationComponent>().Any() || have.Hud != want.Hud || have.Ambient != want.Ambient || have.Backdrop != want.Backdrop)
                DigPresentation.Set(world, want);

            var keyboard = InputDevices.Keyboard();
            bool Pressed(Keys k) => keyboard.IsKeyDown(k) && _previous.IsKeyUp(k);
            if (DevMode.Enabled)
            {
                if (Pressed(Keys.F9)) { _preference.Hud = DigPresentation.Next(_preference.Hud); Label(world, DigPresentation.Name(_preference.Hud) + "   (F9)"); }
                if (Pressed(Keys.F10)) { _preference.Ambient = DigPresentation.Next(_preference.Ambient); Label(world, DigPresentation.Name(_preference.Ambient) + "   (F10)"); }
                if (Pressed(Keys.F12)) { _preference.Backdrop = DigPresentation.Next(_preference.Backdrop); Label(world, DigPresentation.Name(_preference.Backdrop) + "   (F12)"); }
            }
            _previous = keyboard;
        }

        public static void Label(World world, string text)
        {
            foreach (var e in world.Query<DigArtStyleLabelComponent>().ToList())
                world.RemoveEntity(e);
            var label = world.CreateEntity();
            world.AddComponent(label, new DigArtStyleLabelComponent { TimeLeft = DigArtStyleSystem.LabelSeconds, Text = text });
            Console.WriteLine($"[dig-ui] {text}");
        }
    }

    /// <summary>Footage wrapper (scenario keys hudcycle:N, ambientcycle:N, bgcycle:N): advances that variant every N
    /// seconds of the recording, so one short run shows every option. Never a gameplay setting.</summary>
    public sealed class DigPresentationCycleBot : ECS_Base.Mechanics.Playtest.IPlaytestBot
    {
        private readonly ECS_Base.Mechanics.Playtest.IPlaytestBot _inner;
        private readonly DigPresentationPreference _preference;
        private readonly float _hud, _ambient, _bg;
        private int _hudStep, _ambientStep, _bgStep;

        public DigPresentationCycleBot(string scenario, ECS_Base.Mechanics.Playtest.IPlaytestBot inner, DigPresentationPreference preference)
        {
            _inner = inner;
            _preference = preference;
            if (string.IsNullOrWhiteSpace(scenario)) return;
            foreach (var raw in scenario.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = raw.Split(':', 2);
                if (kv.Length < 2 || !float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float n) || n <= 0f) continue;
                switch (kv[0].Trim().ToLowerInvariant())
                {
                    case "hudcycle": _hud = n; break;
                    case "ambientcycle": _ambient = n; break;
                    case "bgcycle": _bg = n; break;
                }
            }
        }

        public static bool Wants(string scenario) =>
            !string.IsNullOrWhiteSpace(scenario) && (scenario.Contains("hudcycle:") || scenario.Contains("ambientcycle:") || scenario.Contains("bgcycle:"));

        public void Step(World world, float time, float deltaTime, ECS_Base.Mechanics.Playtest.BotInput input)
        {
            if (_hud > 0f && (int)(time / _hud) > _hudStep) { _hudStep = (int)(time / _hud); _preference.Hud = DigPresentation.Next(_preference.Hud); Console.WriteLine($"[dig-ui] t={time:0.0} {DigPresentation.Name(_preference.Hud)}"); }
            if (_ambient > 0f && (int)(time / _ambient) > _ambientStep) { _ambientStep = (int)(time / _ambient); _preference.Ambient = DigPresentation.Next(_preference.Ambient); Console.WriteLine($"[dig-ui] t={time:0.0} {DigPresentation.Name(_preference.Ambient)}"); }
            if (_bg > 0f && (int)(time / _bg) > _bgStep) { _bgStep = (int)(time / _bg); _preference.Backdrop = DigPresentation.Next(_preference.Backdrop); Console.WriteLine($"[dig-ui] t={time:0.0} {DigPresentation.Name(_preference.Backdrop)}"); }
            _inner?.Step(world, time, deltaTime, input);
        }
    }
}
