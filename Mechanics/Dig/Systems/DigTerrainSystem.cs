using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Stats.Systems;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Cave-ins. Every frame the falling bodies move (DigRubble: player gravity, hits by momentum, stamped back on
    /// landing); 20 times a second the stress pass runs over chunks that changed (DigCollapse: LOAD-BEARING rock, or
    /// the simple neighbour rule with the hook off), cracking groups whose warning ran out fall, the rest telegraph.
    /// A still map costs nothing.
    /// </summary>
    public class DigTerrainSystem
    {
        public const float Tick = 0.05f;
        private readonly StatsSystem _stats;
        private readonly DigCollapsePreference _preference;
        private readonly System.Diagnostics.Stopwatch _timer = new System.Diagnostics.Stopwatch();
        private double _tickMs, _tickMax, _stepMs;
        private int _ticks, _frames;
        private long _cells;

        public DigTerrainSystem(StatsSystem stats = null, DigCollapsePreference preference = null)
        {
            _stats = stats;
            _preference = preference;
        }

        public void Update(World world, float deltaTime)
        {
            if (deltaTime <= 0f || DigFlowSystem.BlocksGameplay(world))
                return;
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var map))
                return;

            var state = DigCollapse.GetState(world, _preference);
            state.Time += deltaTime;
            _timer.Restart();
            DigRubble.Step(world, ref map, state, _stats, deltaTime);
            _stepMs += _timer.Elapsed.TotalMilliseconds;

            map.SettleTimer += deltaTime;
            if (map.SettleTimer >= Tick)
            {
                map.SettleTimer = 0f;
                bool init = !state.Initialized;
                _timer.Restart();
                DigCollapse.Tick(world, ref map, state);
                double ms = _timer.Elapsed.TotalMilliseconds;
                if (init) System.Console.WriteLine($"[dig-collapse] {(state.LoadBearing ? "LOAD-BEARING" : "simple rule")}: whole map {map.Width}x{map.Height} in {ms:0.0} ms");
                else { _tickMs += ms; _tickMax = System.Math.Max(_tickMax, ms); _ticks++; _cells += state.LastRecomputeCells; }
            }
            world.AddComponent(worldEntity, map);

            // Cost log every ~10 s (autoplay stdout).
            if (++_frames >= 600)
            {
                System.Console.WriteLine($"[dig-collapse] tick {(_ticks > 0 ? _tickMs / _ticks : 0):0.000} ms avg (max {_tickMax:0.00}), bodies {_stepMs / _frames:0.000} ms/frame, " +
                                         $"{_cells} cells re-checked, {state.CollapsesFired} collapses, {state.BodiesSpawned} bodies so far, {state.Pending.Count} cracking");
                _tickMs = _tickMax = _stepMs = 0; _ticks = _frames = 0; _cells = 0;
            }
        }
    }
}
