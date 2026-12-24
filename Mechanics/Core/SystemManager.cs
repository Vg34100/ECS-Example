// Mechanics/Core/SystemManager.cs - Manages all systems with reflection-based auto-discovery
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ECS_Base.Mechanics.Editor.Components;

namespace ECS_Base.Mechanics.Core
{
    public class SystemManager
    {
        private List<object> _systems = new List<object>();
        private List<(object system, MethodInfo updateMethod)> _updateSystems = new List<(object, MethodInfo)>();
        private List<(object system, MethodInfo drawMethod)> _drawSystems = new List<(object, MethodInfo)>();

        // Startup profiling: time since the previous AddSystem (mostly this system's constructor). Slow ones are logged.
        private static readonly System.Diagnostics.Stopwatch _addTimer = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>Optional per-system timing for dev perf probes: called after every Update/Draw call with
        /// (system, isDraw, milliseconds). Null (the default) = nothing is timed.</summary>
        public Action<object, bool, double> Timing { get; set; }
        public T AddSystem<T>(T system) where T : class
        {
            _systems.Add(system);
            long sinceLast = _addTimer.ElapsedMilliseconds; _addTimer.Restart();
            if (sinceLast > 40) Console.WriteLine($"[startup] {sinceLast} ms before {system.GetType().Name}");

            // Check for Update method using reflection
            var updateMethod = system.GetType().GetMethod("Update");
            if (updateMethod != null)
            {
                _updateSystems.Add((system, updateMethod));
            }

            // Check for Draw method using reflection
            var drawMethod = system.GetType().GetMethod("Draw");
            if (drawMethod != null)
            {
                _drawSystems.Add((system, drawMethod));
            }

            return system;
        }

        public void Update(World world, float deltaTime)
        {
            bool isEditing = false;
            foreach (var entity in world.Query<EditorStateComponent>())
            {
                var state = world.GetComponent<EditorStateComponent>(entity);
                isEditing = state.IsEditing;
                break;
            }

            // Hit stop freezes game time; IRealtimeSystem systems still get the real delta.
            float gameDelta = HitStop.Advance(world, deltaTime);

            foreach (var (system, updateMethod) in _updateSystems)
            {
                if (isEditing && !(system is IEditorSystem) && !(system is IAlwaysUpdateSystem))
                    continue;

                var parameters = updateMethod.GetParameters();
                var timing = Timing;
                long started = timing != null ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;

                try
                {
                    // Handle different Update method signatures automatically
                    if (parameters.Length == 1)
                    {
                        updateMethod.Invoke(system, new object[] { world });
                    }
                    else if (parameters.Length == 2)
                    {
                        updateMethod.Invoke(system, new object[] { world, system is IRealtimeSystem ? deltaTime : gameDelta });
                    }
                }
                catch (Exception ex)
                {
                    var actual = ex.InnerException ?? ex;
                    var message = $"Error updating system {system.GetType().Name}: {actual.Message}";
                    System.Diagnostics.Debug.WriteLine(message);
                    Console.WriteLine(message);
                }
                timing?.Invoke(system, false, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
        }

        /// <summary>Raised (system name, message) when a draw system throws; Game1 routes it to the dev display log.</summary>
        public static event Action<string, string> DrawFailed;

        public void Draw(World world)
        {
            foreach (var (system, drawMethod) in _drawSystems)
            {
                var timing = Timing;
                long started = timing != null ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                try
                {
                    drawMethod.Invoke(system, new object[] { world });
                }
                catch (Exception ex)
                {
                    var actual = ex.InnerException ?? ex;
                    var message = $"Error drawing system {system.GetType().Name}: {actual.Message}";
                    System.Diagnostics.Debug.WriteLine(message);
                    Console.WriteLine(message);
                    DrawFailed?.Invoke(system.GetType().Name, $"{actual.GetType().Name}: {actual.Message}");
                }
                timing?.Invoke(system, true, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
        }

        public T GetSystem<T>() where T : class
        {
            return _systems.OfType<T>().FirstOrDefault();
        }

        public bool HasSystem<T>() where T : class
        {
            return _systems.OfType<T>().Any();
        }

        public void RemoveSystem<T>() where T : class
        {
            var systemToRemove = _systems.OfType<T>().FirstOrDefault();
            if (systemToRemove != null)
            {
                _systems.Remove(systemToRemove);
                _updateSystems.RemoveAll(x => x.system == systemToRemove);
                _drawSystems.RemoveAll(x => x.system == systemToRemove);
            }
        }

        /// <summary>Drop every system. Systems that own GPU objects or sound instances implement IDisposable and are
        /// disposed here, so a world restart frees what the old world's systems made instead of leaving it to the GC.</summary>
        public void Clear()
        {
            foreach (var system in _systems.Distinct().ToList())
            {
                if (system is not IDisposable disposable) continue;
                try { disposable.Dispose(); }
                catch (Exception ex) { Console.WriteLine($"Error disposing system {system.GetType().Name}: {ex.Message}"); }
            }
            _systems.Clear();
            _updateSystems.Clear();
            _drawSystems.Clear();
        }

        public void PrintSystemInfo()
        {
            System.Diagnostics.Debug.WriteLine("=== System Manager Info ===");
            System.Diagnostics.Debug.WriteLine($"Total Systems: {_systems.Count}");
            System.Diagnostics.Debug.WriteLine($"Update Systems: {_updateSystems.Count}");
            System.Diagnostics.Debug.WriteLine($"Draw Systems: {_drawSystems.Count}");

            foreach (var system in _systems)
            {
                System.Diagnostics.Debug.WriteLine($"- {system.GetType().Name}");
            }
        }
    }
}
