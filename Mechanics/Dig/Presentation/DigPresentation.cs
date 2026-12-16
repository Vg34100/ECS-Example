using System;
using System.Linq;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>Ambient particles: Off, or Mix = all three layers at once at reduced density (lamp-lit dust motes;
    /// drips, grit and ash off the ceilings; biome glow: topsoil fireflies, cavern spores, deep embers).</summary>
    public enum DigAmbientMode { Off = 0, Mix = 1 }

    /// <summary>The back wall seen behind the miner in tunnels and caves (hand-drawn tiles, Content/Dig/Art/backwalls.png):
    /// A = natural rock face (roots, damp stone, cooled basalt), B = worked mine wall (timber shoring, rails, pipes),
    /// C = layered strata with fossils / crystals / glowing veins; Mix (tried 2026-12-15, rejected as too noisy; C is the default) = all three looks of
    /// the biome in deterministic patches across the wall, so neighbouring areas differ (DigBackWalls.MixVariantAt).
    /// Stone-brick walls (cavern slate blocks, shop planks) stay exactly as they are under every variant.</summary>
    public enum DigBackWallVariant { A = 0, B = 1, C = 2, Mix = 3 }

    /// <summary>What the title shows beside its menu (2026-12-16; the painted art and the framed window are gone):
    /// A = a real generated level scrolling slowly down its route behind the menu, dimmed in the terminal palette;
    /// B = no art, the shaft's depth view (as on the hub).</summary>
    public enum DigTitleArt { A = 0, B = 1 }

    /// <summary>The presentation choices of a world (one entity; missing = defaults).</summary>
    public struct DigPresentationComponent
    {
        public DigAmbientMode Ambient;
        public DigBackWallVariant BackWall;
        public DigTitleArt TitleArt;
    }

    /// <summary>Choices made this session (scenario keys ambient:/backwall:A|B|C|mix, dev keys F10/F12), kept by the config
    /// across Dig's per-screen world rebuilds.</summary>
    public sealed class DigPresentationPreference
    {
        public DigAmbientMode Ambient = DigPresentation.DefaultAmbient;
        public DigBackWallVariant BackWall = DigPresentation.DefaultBackWall;
        public DigTitleArt TitleArt = DigPresentation.DefaultTitleArt;

        /// <summary>Reads ambient:off|mix, backwall:A|B|C and titleart:A|B from a '/'-separated scenario string.</summary>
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
                    case "ambient": if (DigPresentation.TryParse(value, out DigAmbientMode ambient)) Ambient = ambient; break;
                    case "backwall": if (DigPresentation.TryParse(value, out DigBackWallVariant wall)) BackWall = wall; break;
                    case "titleart": if (DigPresentation.TryParse(value, out DigTitleArt art)) TitleArt = art; break;
                }
            }
        }
    }

    public static class DigPresentation
    {
        public const DigAmbientMode DefaultAmbient = DigAmbientMode.Mix;
        public const DigBackWallVariant DefaultBackWall = DigBackWallVariant.C; // user 2026-12-15: the mix was too noisy; back to one noise-pattern look
        public const DigTitleArt DefaultTitleArt = DigTitleArt.A;

        public static DigPresentationComponent Get(World world)
        {
            foreach (var e in world.Query<DigPresentationComponent>())
                return world.GetComponent<DigPresentationComponent>(e);
            return new DigPresentationComponent { Ambient = DefaultAmbient, BackWall = DefaultBackWall, TitleArt = DefaultTitleArt };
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
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase)) value = "Off";
            return Enum.TryParse(value.Trim(), true, out variant) && Enum.IsDefined(typeof(T), variant);
        }

        public static T Next<T>(T value) where T : struct, Enum
        {
            var all = Enum.GetValues<T>();
            int i = Array.IndexOf(all, value);
            return all[(i + 1) % all.Length];
        }

        public static string Name(DigAmbientMode v) => v == DigAmbientMode.Mix ? "AMBIENCE: MIX" : "AMBIENCE OFF";

        public static string Name(DigBackWallVariant v) => v switch
        {
            DigBackWallVariant.B => "BACK WALL B: WORKED MINE",
            DigBackWallVariant.C => "BACK WALL C: STRATA",
            DigBackWallVariant.Mix => "BACK WALL: MIX (A/B/C PATCHES)",
            _ => "BACK WALL A: ROCK FACE",
        };

        public static string Name(DigTitleArt v) => v == DigTitleArt.B ? "TITLE B: DEPTH VIEW" : "TITLE A: LIVE LEVEL";
    }

    /// <summary>
    /// Keeps the world's <see cref="DigPresentationComponent"/> in step with the session preference, and (dev builds)
    /// F10 toggles the ambience (mix / off), F12 cycles the back wall, F9 the title art, each with a short label.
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
            var want = new DigPresentationComponent { Ambient = _preference.Ambient, BackWall = _preference.BackWall, TitleArt = _preference.TitleArt };
            var have = DigPresentation.Get(world);
            if (!world.Query<DigPresentationComponent>().Any() || have.Ambient != want.Ambient || have.BackWall != want.BackWall || have.TitleArt != want.TitleArt)
                DigPresentation.Set(world, want);

            var keyboard = InputDevices.Keyboard();
            bool Pressed(Keys k) => keyboard.IsKeyDown(k) && _previous.IsKeyUp(k);
            if (DevMode.Enabled)
            {
                if (Pressed(Keys.F10)) { _preference.Ambient = DigPresentation.Next(_preference.Ambient); Label(world, DigPresentation.Name(_preference.Ambient) + "   (F10)"); }
                if (Pressed(Keys.F12)) { _preference.BackWall = DigPresentation.Next(_preference.BackWall); Label(world, DigPresentation.Name(_preference.BackWall) + "   (F12)"); }
                if (Pressed(Keys.F9)) { _preference.TitleArt = DigPresentation.Next(_preference.TitleArt); Label(world, DigPresentation.Name(_preference.TitleArt) + "   (F9)"); }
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

    /// <summary>Footage wrapper (scenario keys ambientcycle:N, backwallcycle:N): advances that choice every N seconds
    /// of the recording, so one short run shows every option. Never a gameplay setting.</summary>
    public sealed class DigPresentationCycleBot : ECS_Base.Mechanics.Playtest.IPlaytestBot
    {
        private readonly ECS_Base.Mechanics.Playtest.IPlaytestBot _inner;
        private readonly DigPresentationPreference _preference;
        private readonly float _ambient, _wall;
        private int _ambientStep, _wallStep;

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
                    case "ambientcycle": _ambient = n; break;
                    case "backwallcycle": _wall = n; break;
                }
            }
        }

        public static bool Wants(string scenario) =>
            !string.IsNullOrWhiteSpace(scenario) && (scenario.Contains("ambientcycle:") || scenario.Contains("backwallcycle:"));

        public void Step(World world, float time, float deltaTime, ECS_Base.Mechanics.Playtest.BotInput input)
        {
            if (_ambient > 0f && (int)(time / _ambient) > _ambientStep) { _ambientStep = (int)(time / _ambient); _preference.Ambient = DigPresentation.Next(_preference.Ambient); Console.WriteLine($"[dig-ui] t={time:0.0} {DigPresentation.Name(_preference.Ambient)}"); }
            if (_wall > 0f && (int)(time / _wall) > _wallStep) { _wallStep = (int)(time / _wall); _preference.BackWall = DigPresentation.Next(_preference.BackWall); Console.WriteLine($"[dig-ui] t={time:0.0} {DigPresentation.Name(_preference.BackWall)}"); }
            _inner?.Step(world, time, deltaTime, input);
        }
    }
}
