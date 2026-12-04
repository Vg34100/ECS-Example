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
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.UI.Systems;
using System.Linq;
using ECS_Base.Mechanics.Tutorial.Systems;

namespace ECS_Base.Mechanics.VectorArena.Playtest
{
    /// <summary>
    /// Plays Vector Arcade for footage and smoke tests (not balance: it reacts instantly and never panics).
    /// Bots: "default" fires nonstop; "passive" fires in short bursts so enemies live long enough to show their tells;
    /// "reckless" walks into enemies and never dodges, to film getting hit (hit feedback, i-frames);
    /// "settings" never plays: it opens Settings, then Controls, and rebinds Dash to Space (in the sandboxed save) for footage.
    /// "tutorial" queues the Arcade first-run tutorial and plays through it (every other bot skips it with [TAB]).
    /// "tutorial" queues the Arcade first-run tutorial and plays through it (every other bot skips it with [TAB]).
    /// Dev shortcut: "boss-&lt;kind&gt;" (eye, worm, brain, king, insect) jumps straight to that boss's wave;
    /// "hardboss-&lt;kind&gt;" does the same with Arcade Hard Mode on.
    /// Gameplay input goes through the player's bindings (<see cref="VectorControls"/>), and menu clicks through the UI scale.
    /// </summary>
    public sealed class VectorPlaytestBot : IPlaytestBot
    {
        private readonly bool _passive;
        private readonly bool _reckless;
        private readonly bool _settingsTour;
        private readonly bool _tutorial;
        private bool _tutorialQueued;
        private string _tutorialStep;
        private float _tutorialStepStart;
        private float _nextSkip;
        private bool _pressToggle;
        private int _tourStep;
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
            _settingsTour = string.Equals(name, "settings", StringComparison.OrdinalIgnoreCase);
            _tutorial = string.Equals(name, "tutorial", StringComparison.OrdinalIgnoreCase);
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

        /// <summary>Menu layouts are 1280x720 but may be drawn scaled (UI SCALE below 1.0).</summary>
        private static void ClickMenu(BotInput input, float x, float y) => input.Click(UIScaling.MenuToScreen(new Vector2(x, y)));

        private void SettingsTour(float time, BotInput input)
        {
            // Home SETTINGS row, CONTROLS row, DASH primary slot, then Space (already FIRE's alternate: shows the swap).
            var bounds = new Rectangle(0, 0, 1280, 720);
            if (_tourStep == 0 && time > 1f) { ClickMenu(input, 640, 430); _tourStep++; Console.WriteLine("[bot] open settings"); }
            else if (_tourStep == 1 && time > 4f) { var row = UIMenuGeometry.SettingsRow(bounds, ArenaMetaSystem.SettingsSections, ArenaMetaSystem.SetControls).Center; ClickMenu(input, row.X, row.Y); _tourStep++; Console.WriteLine("[bot] open controls"); }
            else if (_tourStep == 2 && time > 7f)
            {
                int dashRow = VectorControls.Map.Actions.ToList().IndexOf(VectorControls.Dash);
                var slot = UIMenuGeometry.BindingSlot(bounds, dashRow, 0).Center;
                ClickMenu(input, slot.X, slot.Y); _tourStep++; Console.WriteLine("[bot] rebind dash");
            }
            else if (_tourStep == 3 && time > 9.5f) { input.Tap(Keys.Space); _tourStep++; Console.WriteLine("[bot] press space"); }
            // Back to Settings, UI SCALE down to 0.8x (menus shrink), then reopen Controls by clicking through the scale.
            else if (_tourStep == 4 && time > 11f) { input.Tap(Keys.Escape); _tourStep++; }
            else if (_tourStep == 5 && time > 12f) { var row = UIMenuGeometry.SettingsRow(bounds, ArenaMetaSystem.SettingsSections, ArenaMetaSystem.SetUiScale).Center; ClickMenu(input, row.X, row.Y); _tourStep++; }
            else if (_tourStep == 6 && time > 12.5f) { input.MousePosition = new Vector2(5, 715); _tourStep++; }
            else if (_tourStep >= 7 && _tourStep <= 9 && time > 12.5f + (_tourStep - 6) * .5f) { input.Tap(Keys.Left); _tourStep++; }
            else if (_tourStep == 10 && time > 16f) { var row = UIMenuGeometry.SettingsRow(bounds, ArenaMetaSystem.SettingsSections, ArenaMetaSystem.SetControls).Center; ClickMenu(input, row.X, row.Y); _tourStep++; Console.WriteLine($"[bot] ui scale {UIScaling.Scale:0.0}, open controls"); }
            // Then UI SCALE up to 1.3x and start an arcade run to film the HUD.
            // Keyboard only here: a hovering cursor would pick a new row every time the menu rescales.
            else if (_tourStep == 11 && time > 19f) { input.Tap(Keys.Escape); input.MousePosition = new Vector2(5, 715); _tourStep++; }
            else if (_tourStep >= 12 && _tourStep <= 17 && time > 19.2f + (_tourStep - 11) * .25f) { if (_tourStep - 12 < ArenaMetaSystem.SetUiScale) input.Tap(Keys.Down); _tourStep++; }
            else if (_tourStep >= 18 && _tourStep <= 22 && time > 21f + (_tourStep - 17) * .3f) { input.Tap(Keys.Right); _tourStep++; }
            else if (_tourStep == 23 && time > 23f) { input.Tap(Keys.Escape); _tourStep++; Console.WriteLine($"[bot] ui scale {UIScaling.Scale:0.0}"); }
            else if (_tourStep == 24 && time > 23.8f) { ClickMenu(input, 640, 262); _tourStep++; }
            else if (_tourStep == 25 && time > 25f) { ClickMenu(input, 640, 652); _tourStep++; Console.WriteLine("[bot] launch"); }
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
            if ((_tutorial || _scenario.QueueTutorial) && !_tutorialQueued) { ArenaTutorial.RequestReplay(); _tutorialQueued = true; Log(world, time, "tutorial queued"); }

            // The sandboxed saves may or may not have seen the tutorial: only the "tutorial" bot plays it, the rest skip.
            if (state == "playing" && !_tutorial && TutorialSequenceSystem.IsRunning(world))
            {
                if (time >= _nextSkip) { input.Tap(Keys.Tab); _nextSkip = time + .5f; Log(world, time, "skip tutorial"); }
                return;
            }

            if (_settingsTour) { SettingsTour(time, input); return; }

            if (state != "playing")
            {
                input.ReleaseAll();
                if (time < _nextMenuAction) return;
                switch (state)
                {
                    case "home":
                        // Title: ARCADE, then LAUNCH (window pixels at 1280x720).
                        if (_homeClicks++ % 2 == 0) ClickMenu(input, 640, 262); else ClickMenu(input, 640, 652);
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
                        ClickMenu(input, 640, 546);
                        _nextMenuAction = time + 1.5f;
                        break;
                }
                return;
            }

            if (!TryGetPlayer(world, out var player, out Vector2 self)) { input.ReleaseAll(); return; }
            foreach (var line in _scenario.Step(world, player, self, time)) Log(world, time, line);
            if (_tutorial && TutorialSequenceSystem.IsRunning(world)) { PlayTutorial(world, time, input, player, self); return; }
            Fight(world, time, input, player, self);
        }

        /// <summary>Does what each tutorial step asks, after a short pause so the prompt is readable in the footage.</summary>
        private void PlayTutorial(World world, float time, BotInput input, Entity player, Vector2 self)
        {
            string step = TutorialSequenceSystem.CurrentStepId(world);
            if (step != _tutorialStep) { _tutorialStep = step; _tutorialStepStart = time; Log(world, time, $"tutorial step: {step}"); }
            float onStep = time - _tutorialStepStart;
            var controls = VectorControls.Map;
            _pressToggle = !_pressToggle;
            switch (step)
            {
                case ArenaTutorial.Move:
                    // Loops around the arena centre.
                    float angle = time * 1.7f;
                    input.Hold(controls, VectorControls.MoveRight, onStep > .6f && MathF.Cos(angle) > .3f);
                    input.Hold(controls, VectorControls.MoveLeft, onStep > .6f && MathF.Cos(angle) < -.3f);
                    input.Hold(controls, VectorControls.MoveDown, onStep > .6f && MathF.Sin(angle) > .3f);
                    input.Hold(controls, VectorControls.MoveUp, onStep > .6f && MathF.Sin(angle) < -.3f);
                    break;
                case ArenaTutorial.Secondary:
                    Fight(world, time, input, player, self);
                    input.Hold(controls, VectorControls.Fire, false);
                    input.Hold(controls, VectorControls.Secondary, onStep > 1.2f);
                    break;
                case ArenaTutorial.Dash:
                    Fight(world, time, input, player, self);
                    input.Hold(controls, VectorControls.Fire, false);
                    if (onStep > 1.6f) input.Hold(controls, VectorControls.MoveRight, true);
                    input.Hold(controls, VectorControls.Dash, onStep > 1.6f && _pressToggle);
                    break;
                case ArenaTutorial.Ability:
                    Fight(world, time, input, player, self);
                    input.Hold(controls, VectorControls.Fire, false);
                    input.Hold(controls, VectorControls.Ability, onStep > 1.8f && _pressToggle);
                    break;
                default: // fire, good luck
                    Fight(world, time, input, player, self);
                    if (onStep < .8f) input.Hold(controls, VectorControls.Fire, false);
                    break;
            }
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

            // Press whatever the (possibly customised) bindings say, not hardcoded WASD/Space.
            var controls = VectorControls.Map;
            input.Hold(controls, VectorControls.MoveLeft, move.X < -.3f);
            input.Hold(controls, VectorControls.MoveRight, move.X > .3f);
            input.Hold(controls, VectorControls.MoveUp, move.Y < -.3f);
            input.Hold(controls, VectorControls.MoveDown, move.Y > .3f);

            if (enemies > 0) input.MousePosition = WorldToScreen(world, nearest);
            bool fire = enemies > 0 && (!_passive || time % 3f < 1.1f);
            input.Hold(controls, VectorControls.Fire, fire);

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
