using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Telemetry.Data;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using ECS_Base.Mechanics.VectorArena.Telemetry;

namespace ECS_Base.Mechanics.VectorArena.Balance
{
    /// <summary>One batch of simulated runs (the <c>--simulate</c> command line).</summary>
    public sealed class ArenaSimOptions
    {
        public int Runs = 4;
        public int Seed = 1;
        public string Out = "sim";
        public ArenaSimSkill Skill = ArenaSimSkill.Preset("average");
        public ArenaSimPolicy Policy = ArenaSimPolicy.Random;
        public ArenaMode Mode = ArenaMode.Arcade;
        public int Tier;
        public ArenaLoadoutWeapon Primary = ArenaLoadoutWeapon.SingleShot;
        public ArenaLoadoutWeapon Secondary = ArenaLoadoutWeapon.RayGun;
        public ArenaLoadoutAbility Ability = ArenaLoadoutAbility.Bomb;
        public ArenaShip Ship = ArenaShip.Vector;
        public int MaxWave = 40;
        public float MaxMinutes = 40f;
        public string Label = "";
        /// <summary>Print the slowest systems after the batch (time per system).</summary>
        public bool Profile;

        public static ArenaSimOptions Parse(string[] args)
        {
            var o = new ArenaSimOptions();
            string Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
            if (Arg("--runs") is string runs) o.Runs = int.Parse(runs, CultureInfo.InvariantCulture);
            if (Arg("--seed") is string seed) o.Seed = int.Parse(seed, CultureInfo.InvariantCulture);
            if (Arg("--out") is string output) o.Out = output;
            if (Arg("--skill") is string skill) o.Skill = ArenaSimSkill.Preset(skill);
            if (Arg("--aim") is string aim) o.Skill.AimError = F(aim);
            if (Arg("--react") is string react) o.Skill.Reaction = F(react);
            if (Arg("--dodge") is string dodge) o.Skill.Dodge = F(dodge);
            if (Arg("--rewrite") is string rewrite) o.Skill.RewriteUse = F(rewrite);
            if (Arg("--policy") is string policy) o.Policy = Enum.Parse<ArenaSimPolicy>(policy, true);
            if (Arg("--mode") is string mode && ArenaModes.TryParse(mode, out var m)) o.Mode = m;
            if (Arg("--tier") is string tier) o.Tier = int.Parse(tier, CultureInfo.InvariantCulture);
            if (Arg("--primary") is string primary) o.Primary = Enum.Parse<ArenaLoadoutWeapon>(primary, true);
            if (Arg("--secondary") is string secondary) o.Secondary = Enum.Parse<ArenaLoadoutWeapon>(secondary, true);
            if (Arg("--ability") is string ability) o.Ability = Enum.Parse<ArenaLoadoutAbility>(ability, true);
            if (Arg("--ship") is string ship) o.Ship = Enum.Parse<ArenaShip>(ship, true);
            if (Arg("--max-wave") is string maxWave) o.MaxWave = int.Parse(maxWave, CultureInfo.InvariantCulture);
            if (Arg("--max-minutes") is string maxMinutes) o.MaxMinutes = F(maxMinutes);
            if (Arg("--label") is string label) o.Label = label;
            o.Profile = Array.IndexOf(args, "--profile") >= 0;
            return o;
        }
    }

    /// <summary>
    /// Headless VECTOR runs at full speed: the real gameplay systems (<see cref="ArenaSimPipeline"/>), a skill-model pilot
    /// (<see cref="ArenaSimBot"/>) on a virtual pad, fixed 1/60 s steps, no window, no audio, no saves. Every run writes a
    /// normal run log, so tools/vector-runs.py reads bot runs and player runs the same way. One process runs its batch
    /// in sequence (input is process-wide); tools/vector-sim.py starts many processes in parallel.
    /// </summary>
    public static class ArenaSimulator
    {
        public const float Step = 1f / 60f;

        public static int Run(string[] args)
        {
            var options = ArenaSimOptions.Parse(args);
            var console = Console.Out;
            Directory.CreateDirectory(options.Out);
            var store = new FileRunLogStore(Path.GetFullPath(options.Out), keep: 100000);
            var total = Stopwatch.StartNew();
            long steps = 0;
            for (int i = 0; i < options.Runs; i++)
            {
                var result = RunOne(options, options.Seed * 1000 + i, store, quiet: true, profile: options.Profile ? Profile : null);
                steps += result.Steps;
                console.WriteLine(string.Format(CultureInfo.InvariantCulture, "[sim] run {0}/{1} seed {2}: wave {3} {4} {5:0.0} game-min in {6:0.0} s",
                    i + 1, options.Runs, options.Seed * 1000 + i, result.Wave, result.Result, result.GameSeconds / 60f, result.WallSeconds));
            }
            double wall = total.Elapsed.TotalSeconds;
            if (options.Profile)
                foreach (var pair in System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderByDescending(Profile, p => p.Value), 15))
                    console.WriteLine(string.Format(CultureInfo.InvariantCulture, "[sim-profile] {0,-36} {1,8:0} ms  {2,6:0.000} ms/step", pair.Key, pair.Value, pair.Value / Math.Max(1, steps)));
            console.WriteLine(string.Format(CultureInfo.InvariantCulture, "[sim] {0} runs, {1} steps in {2:0.0} s = {3:0} steps/s ({4:0.0}x real time)",
                options.Runs, steps, wall, steps / Math.Max(.001, wall), steps * Step / Math.Max(.001, wall)));
            return 0;
        }

        public readonly struct SimResult
        {
            public readonly int Wave; public readonly string Result; public readonly float GameSeconds; public readonly double WallSeconds; public readonly long Steps;
            public SimResult(int wave, string result, float game, double wall, long steps) { Wave = wave; Result = result; GameSeconds = game; WallSeconds = wall; Steps = steps; }
        }

        private static readonly Dictionary<string, double> Profile = new Dictionary<string, double>();

        /// <summary>
        /// A fresh world with the gameplay pipeline and a run already started (mode, VOLTAGE, loadout, ship), as
        /// RunOne uses it; tests drive it with their own input. Returns the player.
        /// </summary>
        public static Entity Setup(World world, SystemManager systems, ArenaSimOptions options, int seed, ArenaTelemetrySystem telemetry = null)
        {
            WorldRandom.Seed(world, seed);
            ArenaSimPipeline.AddSystems(systems, telemetry);
            var player = ArenaSimPipeline.CreateWorld(world);
            ArenaModeRun.Begin(world, options.Mode);
            ArenaVoltageRun.BeginRun(world, ArenaModeRun.TierFor(options.Mode, options.Tier));
            var meta = new ArenaMetaProgressionComponent { HomeOpen = false, PrimaryWeapon = options.Primary, SecondaryWeapon = options.Secondary, Ability = options.Ability };
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>()) { world.AddComponent(metaEntity, meta); break; }
            ArenaMetaSystem.ApplyToPlayer(world, meta);
            if (options.Ship != ArenaShip.Vector) ArenaShips.Apply(world, player, options.Ship);
            return player;
        }

        /// <summary>One simulated run, start to death (or the wave/time cap). Writes its log to <paramref name="store"/>.</summary>

        public static SimResult RunOne(ArenaSimOptions options, int seed, IRunLogStore store, bool quiet = false, Action<World, int> beforeStep = null,
            Dictionary<string, double> profile = null)
        {
            var previousOut = Console.Out;
            var previousInput = InputDevices.Override;
            bool previousSilent = Audio.AudioOutput.Silent;
            Audio.AudioOutput.Silent = true;
            if (quiet) Console.SetOut(TextWriter.Null);
            var watch = Stopwatch.StartNew();
            var systems = new SystemManager();
            long steps = 0;
            try
            {
                var world = new World();
                var telemetry = new ArenaTelemetrySystem(store)
                {
                    StartExtras = log => log.Bool("sim", true).Int("seed", seed).Str("skill", options.Skill.Name).Str("bot", options.Skill.ToString())
                        .Str("policy", options.Policy.ToString()).Str("label", options.Label)
                };
                Setup(world, systems, options, seed, telemetry);
                if (profile != null)
                    systems.Timing = (system, draw, ms) => { string key = system.GetType().Name; profile[key] = (profile.TryGetValue(key, out double t) ? t : 0) + ms; };

                var bot = new ArenaSimBot(options.Skill, options.Policy, seed);
                InputDevices.Override = bot;
                int maxSteps = (int)(options.MaxMinutes * 60f / Step);
                string result = "death";
                int wave = 0;
                for (; steps < maxSteps; steps++)
                {
                    beforeStep?.Invoke(world, (int)steps);
                    bot.Think(world, Step);
                    systems.Update(world, Step);
                    bot.EndFrame();
                    var run = RunState(world);
                    wave = run.Wave;
                    if (run.IsGameOver) { result = "death"; break; }
                    if (ArenaModeRun.IsFinished(world, out var reason)) { result = reason; break; }
                    if (wave > options.MaxWave) { result = "wavecap"; break; }
                }
                if (steps >= maxSteps) result = "timecap";
                if (result == "wavecap" || result == "timecap") telemetry.EndRun(world, result);
                float game = RunState(world).ElapsedTime;
                systems.Clear(); // disposes the telemetry system: a capped run is logged as ended there
                return new SimResult(wave, result, game, watch.Elapsed.TotalSeconds, steps);
            }
            finally
            {
                ECS_Base.Mechanics.Audio.UiSounds.UiSoundBus.Clear();
                InputDevices.Override = previousInput;
                Audio.AudioOutput.Silent = previousSilent;
                if (quiet) Console.SetOut(previousOut);
            }
        }

        private static ArenaRunComponent RunState(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>()) return world.GetComponent<ArenaRunComponent>(entity);
            return new ArenaRunComponent();
        }
    }
}
