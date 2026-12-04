using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Playtest
{
    /// <summary>
    /// Plays Vector Arcade for footage and smoke tests (not balance: it reacts instantly and never panics).
    /// Bots: "default" fires nonstop; "passive" fires in short bursts so enemies live long enough to show their tells;
    /// "reckless" walks into enemies and never dodges, to film getting hit (hit feedback, i-frames).
    /// Dev shortcut: "boss-&lt;kind&gt;" (eye, worm, brain, king, insect) jumps straight to that boss's wave;
    /// "hardboss-&lt;kind&gt;" does the same with Arcade Hard Mode on.
    /// </summary>
    public sealed class VectorPlaytestBot : IPlaytestBot
    {
        private readonly bool _passive;
        private readonly bool _reckless;
        private float _nextMenuAction;
        private int _homeClicks;
        private float _strafeSign = 1f;
        private float _nextStrafeFlip;
        private float _nextReport;
        private float _lastHealth = -1f;
        private string _lastState = "";
        private readonly ArenaBossKind? _bossWarp;
        private readonly bool _hardMode;
        private bool _warped;

        private readonly VectorPlaytestScenario _scenario;

        public VectorPlaytestBot(string name, string scenario = "")
        {
            _scenario = VectorPlaytestScenario.Parse(scenario);
            _passive = string.Equals(name, "passive", StringComparison.OrdinalIgnoreCase);
            _reckless = string.Equals(name, "reckless", StringComparison.OrdinalIgnoreCase);
            string lower = (name ?? "").ToLowerInvariant();
            _hardMode = lower.StartsWith("hardboss-");
            int dash = lower.IndexOf("boss-", StringComparison.Ordinal);
            if (dash >= 0 && Enum.TryParse(lower.Substring(dash + 5), true, out ArenaBossKind kind)) _bossWarp = kind;
        }

        /// <summary>Dev-only: turn on Hard Mode before the run, then put the run on the chosen boss's wave.</summary>
        private void WarpToBoss(World world, string state, float time)
        {
            if (_bossWarp == null || _warped) return;
            foreach (var meta in world.Query<ArenaMetaProgressionComponent>())
            {
                var m = world.GetComponent<ArenaMetaProgressionComponent>(meta);
                if (m.HardMode != _hardMode) { m.HardMode = _hardMode; world.AddComponent(meta, m); }
            }
            if (state != "playing") return;
            foreach (var run in world.Query<ArenaRunComponent>())
            {
                var r = world.GetComponent<ArenaRunComponent>(run);
                r.Wave = ArenaBossSystem.WaveForBoss(_bossWarp.Value); r.SpawnRemaining = 0; r.BossSpawnedWave = -1; r.Intermission = 5f;
                world.AddComponent(run, r);
            }
            _warped = true;
            Log(world, time, $"warped to boss wave: {_bossWarp.Value}{(_hardMode ? " (hard)" : "")}");
        }

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            string state = ArenaMetaSystem.IsHomeOpen(world) ? "home"
                : ArenaProgressionSystem.IsUpgradeOpen(world) ? "upgrade"
                : ArenaRunSystem.IsGameOver(world) ? "game over"
                : ArenaPauseSystem.IsPaused(world) ? "paused"
                : "playing";
            if (state != _lastState) { Log(world, time, $"state: {state}"); _lastState = state; }
            WarpToBoss(world, state, time);

            if (state != "playing")
            {
                input.ReleaseAll();
                if (time < _nextMenuAction) return;
                switch (state)
                {
                    case "home":
                        // Title: ARCADE, then LAUNCH (window pixels at 1280x720).
                        input.Click(_homeClicks++ % 2 == 0 ? new Vector2(640, 262) : new Vector2(640, 652));
                        _nextMenuAction = time + 1.6f;
                        break;
                    case "upgrade":
                        input.Tap(Keys.Enter);
                        _nextMenuAction = time + .8f;
                        break;
                    case "paused":
                        input.Tap(Keys.Escape);
                        _nextMenuAction = time + 1f;
                        break;
                    default:
                        input.Tap(Keys.Enter);
                        input.Click(new Vector2(640, 546));
                        _nextMenuAction = time + 1.5f;
                        break;
                }
                return;
            }

            if (!TryGetPlayer(world, out var player, out Vector2 self)) { input.ReleaseAll(); return; }
            foreach (var line in _scenario.Step(world, player, self, time)) Log(world, time, line);
            Fight(world, time, input, player, self);
        }

        private void Fight(World world, float time, BotInput input, Entity player, Vector2 self)
        {
            if (world.TryGetComponent<StatsComponent>(player, out var stats))
            {
                if (_lastHealth >= 0f && stats.Health < _lastHealth) Log(world, time, $"player hit: {stats.Health:0.#}/{stats.MaxHealth:0.#}");
                _lastHealth = stats.Health;
            }

            // Nearest living enemy, plus a push away from anything crowding the player.
            Vector2 nearest = Vector2.Zero; float nearestDist = float.MaxValue; int enemies = 0;
            Vector2 crowd = Vector2.Zero;
            foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(enemy, out var es) && es.IsDead) continue;
                enemies++;
                Vector2 c = ArenaWorld.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value);
                float d = Vector2.Distance(c, self);
                if (d < nearestDist) { nearestDist = d; nearest = c; }
                if (d < 110f && d > .01f) crowd += (self - c) / d * (1f - d / 110f);
            }

            // Sidestep enemy shots that are heading at us.
            Vector2 dodge = Vector2.Zero;
            foreach (var shot in world.Query<ArenaProjectileComponent, PositionComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(shot);
                if (projectile.IsPlayerOwned) continue;
                Vector2 rel = self - world.GetComponent<PositionComponent>(shot).Value;
                float dist = rel.Length();
                if (dist > 150f || Vector2.Dot(rel, projectile.Direction) <= 0f) continue;
                Vector2 side = new Vector2(-projectile.Direction.Y, projectile.Direction.X);
                float sign = Vector2.Dot(rel, side) >= 0f ? 1f : -1f;
                dodge += side * sign * (1f - dist / 150f) * 2f;
            }

            if (time >= _nextStrafeFlip) { _strafeSign = -_strafeSign; _nextStrafeFlip = time + 2.2f; }
            Vector2 move = Vector2.Zero;
            if (enemies > 0)
            {
                Vector2 away = nearestDist > .01f ? (self - nearest) / nearestDist : Vector2.UnitX;
                if (nearestDist < 170f) move += away;
                else if (nearestDist > 320f) move -= away;
                move += new Vector2(-away.Y, away.X) * _strafeSign * .8f;
            }
            if (_reckless) move = nearestDist < float.MaxValue && enemies > 0 ? nearest - self : Vector2.Zero;
            else move += crowd * 2.2f + dodge;

            // Stay off the walls.
            Rectangle bounds = ArenaWorld.NavigationBounds(world);
            const float margin = 90f;
            if (self.X < bounds.Left + margin) move.X += 1.5f;
            if (self.X > bounds.Right - margin) move.X -= 1.5f;
            if (self.Y < bounds.Top + margin) move.Y += 1.5f;
            if (self.Y > bounds.Bottom - margin) move.Y -= 1.5f;

            input.Hold(Keys.A, move.X < -.3f);
            input.Hold(Keys.D, move.X > .3f);
            input.Hold(Keys.W, move.Y < -.3f);
            input.Hold(Keys.S, move.Y > .3f);

            if (enemies > 0) input.MousePosition = WorldToScreen(world, nearest);
            bool fire = enemies > 0 && (!_passive || time % 3f < 1.1f);
            input.Hold(Keys.Space, fire);

            if (time >= _nextReport)
            {
                _nextReport = time + 5f;
                Log(world, time, $"enemies={enemies} nearest={(enemies > 0 ? nearestDist : 0):0} hp={_lastHealth:0.#}");
            }
        }

        private static bool TryGetPlayer(World world, out Entity player, out Vector2 center)
        {
            foreach (var e in world.Query<PlayerComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(e, out var s) && s.IsDead) continue;
                player = e;
                center = ArenaWorld.GetCenter(world, e, world.GetComponent<PositionComponent>(e).Value);
                return true;
            }
            player = null; center = Vector2.Zero;
            return false;
        }

        private static Vector2 WorldToScreen(World world, Vector2 point)
        {
            foreach (var e in world.Query<CameraComponent>())
            {
                var camera = world.GetComponent<CameraComponent>(e);
                return (point - camera.Position) * camera.Zoom;
            }
            return point;
        }

        private static void Log(World world, float time, string message) => Console.WriteLine($"[bot {time,6:0.00}s] {message}");
    }
}
