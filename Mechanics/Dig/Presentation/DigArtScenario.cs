using System;
using System.Globalization;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Playtest;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// Art keys of a Dig --scenario string ('/'-separated key:value; other keys are ignored and left to other parsers):
    /// style:carved|strata|scanner|classic, zoom:N (fixed camera zoom) or zoom:tour (1x, 2x, then 4x every 10 s),
    /// map:big (regenerates a 4x-area map, for perf checks), stylecycle:N (presses F6 every N seconds).
    /// </summary>
    public sealed class DigArtScenario
    {
        public DigArtStyleKind? Style { get; private set; }
        public float? Zoom { get; private set; }
        public bool ZoomTour { get; private set; }
        public bool BigMap { get; private set; }
        public float? StyleCycleSeconds { get; private set; }

        public static DigArtScenario Parse(string scenario)
        {
            var result = new DigArtScenario();
            if (string.IsNullOrWhiteSpace(scenario))
                return result;

            foreach (var raw in scenario.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                var part = raw.Trim();
                int colon = part.IndexOf(':');
                string key = (colon < 0 ? part : part.Substring(0, colon)).Trim().ToLowerInvariant();
                string value = colon < 0 ? string.Empty : part.Substring(colon + 1).Trim();
                switch (key)
                {
                    case "style":
                        if (DigArtStyles.TryParse(value, out var kind))
                            result.Style = kind;
                        break;
                    case "zoom":
                        if (value.Equals("tour", StringComparison.OrdinalIgnoreCase))
                            result.ZoomTour = true;
                        else if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var zoom) && zoom > 0f)
                            result.Zoom = Math.Clamp(zoom, 0.5f, 8f);
                        break;
                    case "stylecycle":
                        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var every) && every > 0f)
                            result.StyleCycleSeconds = every;
                        break;
                    case "map":
                        result.BigMap = value.Equals("big", StringComparison.OrdinalIgnoreCase);
                        break;
                }
            }

            return result;
        }

        /// <summary>Camera zoom the scenario wants at <paramref name="time"/> seconds, or null to leave the camera alone.</summary>
        public float? ZoomAt(float time)
        {
            if (ZoomTour)
                return time < 10f ? 1f : time < 20f ? 2f : 4f;
            return Zoom;
        }
    }

    /// <summary>Wraps a Dig bot: applies the art scenario on the first step (and the zoom every step), then delegates.</summary>
    public sealed class DigArtScenarioBot : IPlaytestBot
    {
        private readonly DigArtScenario _scenario;
        private readonly IPlaytestBot _inner;
        private readonly DigArtStylePreference _preference;
        private bool _applied;
        private float _nextCycle = -1f;
        private readonly DigLookScenario _look;
        private World _warpedWorld;

        public DigArtScenarioBot(string scenario, IPlaytestBot inner, DigArtStylePreference preference = null)
        {
            _scenario = DigArtScenario.Parse(scenario);
            _look = DigLookScenario.Parse(scenario);
            _inner = _look.UiTour ? new DigUiTourBot(inner) : inner;
            _preference = preference;
        }

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            if (!_applied)
            {
                _applied = true;
                if (_scenario.BigMap)
                    ReplaceWithBigMap(world);
                if (_scenario.Style.HasValue)
                {
                    DigArtStyles.Set(world, _scenario.Style.Value);
                    if (_preference != null) _preference.Kind = _scenario.Style.Value;
                    Console.WriteLine($"[dig-art] scenario style {DigArtStyles.Get(_scenario.Style.Value).Name}");
                }
            }

            if (_look.WarpBiome != null && !ReferenceEquals(_warpedWorld, world) && DigWorldUtils.TryGetRun(world, out _, out _))
            {
                _warpedWorld = world;
                DigLookScenario.Warp(world, _look.WarpBiome);
            }

            float? zoom = _scenario.ZoomAt(time);
            if (zoom.HasValue)
            {
                foreach (var e in world.Query<CameraComponent>())
                {
                    var camera = world.GetComponent<CameraComponent>(e);
                    camera.Zoom = zoom.Value;
                    world.AddComponent(e, camera);
                    // Dig's own camera eases toward its target: pin that too, or it pulls the zoom back.
                    if (world.HasComponent<DigCameraComponent>(e))
                    {
                        var dig = world.GetComponent<DigCameraComponent>(e);
                        dig.TargetZoom = zoom.Value;
                        world.AddComponent(e, dig);
                    }
                }
            }

            _inner?.Step(world, time, deltaTime, input);

            if (_scenario.StyleCycleSeconds.HasValue)
            {
                if (_nextCycle < 0f)
                    _nextCycle = _scenario.StyleCycleSeconds.Value;
                if (time >= _nextCycle)
                {
                    input.Tap(Microsoft.Xna.Framework.Input.Keys.F6);
                    _nextCycle += _scenario.StyleCycleSeconds.Value;
                }
            }
        }

        private static void ReplaceWithBigMap(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var old))
                return;

            int width = old.Width * 2, height = old.Height * 2;
            var generated = DigWorldGenerator.Generate(width, height, old.SurfaceY, old.Seed);
            world.AddComponent(worldEntity, new DigWorldComponent(width, height, old.SurfaceY, generated.Cells, generated.WallCells, old.Seed));
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>())
                world.AddComponent(e, new PositionComponent(generated.PlayerSpawn.X, generated.PlayerSpawn.Y));
            Console.WriteLine($"[dig-art] scenario map:big {width}x{height}");
        }
    }
}
