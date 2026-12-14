using System;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.Progression.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.GameConfigs.Prototypes.Playtest
{
    /// <summary>
    /// Footage-only bot for the <c>topdown</c> prototype: walks toward the nearest enemy, fires arrows at range
    /// (shots follow the movement direction), swings the sword up close, raises the shield when a shot is near,
    /// drops a bomb now and then; with no reachable enemy left it collects pickups and wanders. Sidesteps when stuck on a
    /// wall. Not a balance or AI test.
    /// </summary>
    public sealed class TopDownPlaytestBot : IPlaytestBot
    {
        private readonly BotKeyPresses _sword = new BotKeyPresses(Keys.J);
        private readonly BotKeyPresses _bomb = new BotKeyPresses(Keys.L);
        private Vector2 _lastPos;
        private float _stuckTime, _sidestepUntil, _nextLog, _nextBomb = 7f, _wanderUntil, _nextSwing, _retreatUntil;
        private Vector2 _sidestep, _wander;
        private int _sideFlip = 1;
        private readonly Random _random = new Random(7);
        private readonly System.Collections.Generic.Dictionary<int, float> _skip = new System.Collections.Generic.Dictionary<int, float>();
        private int _targetId = -1;
        private float _targetBest, _targetSince;

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            input.ReleaseAll();
            Entity player = null;
            foreach (var e in world.Query<PlayerComponent, TopDownMovementComponent>()) { player = e; break; }
            if (player == null || !world.TryGetComponent<PositionComponent>(player, out var posC)) { Apply(time, input); return; }
            var pos = posC.Value;
            if (world.TryGetComponent<StatsComponent>(player, out var stats) && stats.IsDead) { Apply(time, input); return; }

            // Nearest living enemy.
            Entity target = null;
            float best = float.MaxValue;
            Vector2 targetPos = Vector2.Zero;
            int alive = 0;
            foreach (var e in world.Query<EnemyComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(e, out var s) && s.IsDead) continue;
                alive++;
                if (_skip.TryGetValue(e.Id, out float until) && time < until) continue;
                var p = world.GetComponent<PositionComponent>(e).Value;
                float d = Vector2.Distance(p, pos);
                if (d < best) { best = d; target = e; targetPos = p; }
            }

            int arrows = world.TryGetComponent<AmmoComponent>(player, out var ammo) ? ammo.Arrows : 0;
            if (time >= _nextLog)
            {
                _nextLog = time + 1f;
                Console.WriteLine($"[topdown-bot] t={time:0.0} pos=({pos.X:0},{pos.Y:0}) hp={stats.Health} enemies={alive} nearest={(target == null ? -1 : best):0} arrows={arrows}");
            }

            // Give up on a target it cannot reach (across water) for a while.
            if (target != null)
            {
                if (target.Id != _targetId) { _targetId = target.Id; _targetBest = best; _targetSince = time; }
                else if (best < _targetBest - 8f) { _targetBest = best; _targetSince = time; }
                else if (time - _targetSince > 5f) { _skip[target.Id] = time + 12f; _targetId = -1; }
            }

            Vector2 move = Vector2.Zero;
            if (time > 0.4f && time < 1.4f) input.Hold(Keys.K, true); // show the shield first
            if (target != null)
            {
                Vector2 to = targetPos - pos;
                if (best > 34f) move = to; // else stand and swing
                if (best <= 40f && time >= _nextSwing) { FaceToward(to, input); _sword.Press(time, 0.06f); _nextSwing = time + 0.45f; }
                else if (best <= 140f && arrows > 0 && IsAligned(to)) input.Hold(Keys.Space, true);
                if (time >= _nextBomb && best < 90f) { _bomb.Press(time, 0.06f); _nextBomb = time + 11f; _retreatUntil = time + 1.3f; }
                if (time < _retreatUntil) { move = -to; input.Hold(Keys.Space, false); } // bombs hurt the player too: back off
            }
            else
            {
                // Nothing to fight: go for the closest pickup (giving up on unreachable ones), else wander.
                Entity pickup = null;
                float bp = float.MaxValue;
                foreach (var e in world.Query<CollectibleComponent, PositionComponent>())
                {
                    if (_skip.TryGetValue(e.Id, out float until) && time < until) continue;
                    var p = world.GetComponent<PositionComponent>(e).Value;
                    float d = Vector2.Distance(p, pos);
                    if (d < bp) { bp = d; move = p - pos; pickup = e; }
                }
                if (pickup != null)
                {
                    if (pickup.Id != _targetId) { _targetId = pickup.Id; _targetBest = bp; _targetSince = time; }
                    else if (bp < _targetBest - 8f) { _targetBest = bp; _targetSince = time; }
                    else if (time - _targetSince > 4f) { _skip[pickup.Id] = time + 30f; _targetId = -1; }
                }
                if (bp == float.MaxValue)
                {
                    if (time >= _wanderUntil)
                    {
                        double a = _random.NextDouble() * Math.PI * 2;
                        _wander = new Vector2((float)Math.Cos(a), (float)Math.Sin(a));
                        _wanderUntil = time + 1.5f;
                    }
                    move = _wander;
                }
            }

            // Shield up when an enemy shot is close.
            foreach (var e in world.Query<ProjectileComponent, PositionComponent>())
            {
                var pr = world.GetComponent<ProjectileComponent>(e);
                if (pr.Owner != ProjectileComponent.ProjectileOwner.Enemy) continue;
                if (Vector2.Distance(world.GetComponent<PositionComponent>(e).Value, pos) < 36f) { input.Hold(Keys.K, true); break; }
            }

            // Stuck on a wall: sidestep at right angles for a moment.
            if (move.LengthSquared() > 1f)
            {
                if (Vector2.Distance(pos, _lastPos) < 0.2f) _stuckTime += deltaTime; else _stuckTime = 0f;
                if (_stuckTime > 0.35f && time >= _sidestepUntil)
                {
                    var n = Vector2.Normalize(move);
                    _sidestep = new Vector2(-n.Y, n.X) * _sideFlip;
                    _sideFlip = -_sideFlip;
                    _sidestepUntil = time + 0.6f;
                    _stuckTime = 0f;
                }
                if (time < _sidestepUntil) move = _sidestep;
                Hold(move, input);
            }
            _lastPos = pos;
            Apply(time, input);
        }

        private void Apply(float time, BotInput input) { _sword.Apply(time, input); _bomb.Apply(time, input); }

        /// <summary>Arrows fly along one of 8 directions: only shoot when the target is close to one.</summary>
        private static bool IsAligned(Vector2 to)
        {
            float ax = Math.Abs(to.X), ay = Math.Abs(to.Y);
            return ax < 10f || ay < 10f || Math.Abs(ax - ay) < 14f;
        }

        private static void FaceToward(Vector2 to, BotInput input) => Hold(to, input);

        private static void Hold(Vector2 dir, BotInput input)
        {
            float ax = Math.Abs(dir.X), ay = Math.Abs(dir.Y);
            float m = Math.Max(ax, ay);
            if (m < 0.001f) return;
            if (ax > m * 0.4f) input.Hold(dir.X < 0 ? Keys.A : Keys.D, true);
            if (ay > m * 0.4f) input.Hold(dir.Y < 0 ? Keys.W : Keys.S, true);
        }
    }
}
