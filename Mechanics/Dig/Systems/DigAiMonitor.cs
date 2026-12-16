using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Data;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// DevMode only: counts each creature's facing flips, back-and-forth reversals and decision changes
    /// (<see cref="DecisionFlipTracker"/>) and writes one <c>[dig-ai]</c> line per creature every
    /// <see cref="Window"/> s to stdout. It only watches; nothing reads it back. Runs after DigCritterSystem.
    /// </summary>
    public class DigAiMonitor
    {
        public const float Window = 10f;
        private readonly DecisionFlipTracker _tracker = new DecisionFlipTracker();
        private readonly System.Collections.Generic.Dictionary<int, float> _lastQuickLog = new System.Collections.Generic.Dictionary<int, float>();
        private float _time, _windowTimer;
        private World _world;

        public DigAiMonitor()
        {
            // A turn back within the quick window: one line per creature per second at most.
            _tracker.OnQuick = (id, time) =>
            {
                if (_lastQuickLog.TryGetValue(id, out var last) && time - last < 1f) return;
                _lastQuickLog[id] = time;
                Console.WriteLine($"[dig-ai] {Name(_world, id)} turned back within {_tracker.QuickWindow:0.0}s at t={time:0.0}s{Where(_world, id)}");
            };
        }

        public void Update(World world, float deltaTime)
        {
            if (!DevMode.Enabled || deltaTime <= 0f) return;
            if (DigFlowSystem.BlocksGameplay(world) || DigFeedbackUtils.IsHitStopActive(world)) return;
            _time += deltaTime;
            _world = world;
            Observe(world, _tracker, _time);
            _windowTimer += deltaTime;
            if (_windowTimer < Window) return;
            _windowTimer = 0f;
            _tracker.Drain((id, c) =>
            {
                if (c.Frames < 30) return;
                Console.WriteLine($"[dig-ai] {Name(world, id)} {Window:0}s: facing flips {c.FacingFlips}, reversals {c.Reversals}, quick {c.Quick}, decisions {c.DecisionChanges}");
            });
        }

        private static string Name(World world, int id)
        {
            if (world == null) return $"#{id}";
            foreach (var e in world.Query<DigEnemyComponent>())
                if (e.Id == id) return $"{world.GetComponent<DigEnemyComponent>(e).Kind.ToString().ToLowerInvariant()}#{id}";
            return $"gone#{id}";
        }

        private static string Where(World world, int id)
        {
            if (world == null) return "";
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent>())
                if (e.Id == id) { var p = world.GetComponent<PositionComponent>(e).Value; return $" ({p.X:0},{p.Y:0})"; }
            return "";
        }

        /// <summary>Feeds every creature's drawn facing, decision and x into <paramref name="tracker"/> (public for tests).</summary>
        public static void Observe(World world, DecisionFlipTracker tracker, float time)
        {
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var kind = world.GetComponent<DigEnemyComponent>(e).Kind;
                tracker.Observe(e.Id, time, DigCritterFacing.Of(world, e, kind), DigCritterFacing.Decision(world, e, kind), world.GetComponent<PositionComponent>(e).Value.X);
            }
        }
    }
}
