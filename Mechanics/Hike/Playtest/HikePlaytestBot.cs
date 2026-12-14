using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dialogue.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Hike.Playtest
{
    /// <summary>
    /// Footage-only bot for the <c>hike</c> test mountain: confirms the main menu, walks up the hill to Ranger
    /// Barnaby and reads his lines, surfs down the slope, triple-jumps onto the climbing ledge, climbs the wall and
    /// vaults the top, glides off the far side, air-dashes, and ground-pounds the crates. Steps time out so a missed
    /// beat never stalls the clip. Not a balance or AI test.
    /// </summary>
    public sealed class HikePlaytestBot : IPlaytestBot
    {
        private readonly BotKeyPresses _jump = new BotKeyPresses(Keys.Space);
        private readonly BotKeyPresses _talk = new BotKeyPresses(Keys.E);
        private readonly BotKeyPresses _dash = new BotKeyPresses(Keys.J);
        private readonly BotKeyPresses _pound = new BotKeyPresses(Keys.S);
        private readonly BotKeyPresses _enter = new BotKeyPresses(Keys.Enter);
        private readonly List<(string Name, float Timeout, Func<Ctx, bool> Run)> _steps;
        private int _step;
        private float _stepStart, _nextLog, _stuck;
        private Vector2 _lastPos;
        private bool _acted;

        private struct Ctx
        {
            public World World;
            public float Time, StepTime;
            public Vector2 Pos, Vel;
            public bool Grounded, Climbing, Gliding;
            public float Stamina;
            public BotInput Input;
        }

        public HikePlaytestBot()
        {
            _steps = new List<(string, float, Func<Ctx, bool>)>
            {
                ("menu", 3f, c =>
                {
                    if (HikeGameState.CurrentMode != HikeGameMode.MainMenu) return true;
                    if (!_acted && c.StepTime > 0.5f) { _enter.Press(c.Time, 0.15f); _acted = true; }
                    return false;
                }),
                ("settle", 0.5f, c => false),
                // The avatar spawns under the hill: hop onto the low ledge at the slope's foot, then walk up it.
                ("to-foot", 3f, c => WalkTo(c, 190f)),
                ("hop-foot", 1.5f, c =>
                {
                    if (!_acted && c.Grounded) { _jump.Press(c.Time, 0.3f); _acted = true; }
                    if (_acted) c.Input.Hold(Keys.D, c.Pos.X < 330f);
                    return _acted && c.StepTime > 0.3f && c.Grounded;
                }),
                ("up-hill", 6f, c => WalkTo(c, -405f)),
                ("talk", 4.2f, c =>
                {
                    if (!_acted) { _talk.Press(c.Time, 0.08f); _talk.Press(c.Time + 1.4f, 0.08f); _talk.Press(c.Time + 2.8f, 0.08f); _acted = true; }
                    return false;
                }),
                ("surf", 4f, c =>
                {
                    c.Input.Hold(Keys.D, true);
                    if (c.StepTime > 0.3f) c.Input.Hold(Keys.S, true);
                    return c.Pos.X > 330f && c.Grounded;
                }),
                ("brake", 3f, c => c.Grounded && Math.Abs(c.Vel.X) < 30f && c.StepTime > 0.3f),
                ("to-ledge", 3f, c => WalkTo(c, 545f)),
                ("triple-jump", 2.5f, c =>
                {
                    if (!_acted && c.Grounded) { _jump.Chain(c.Time, 3, 0.22f, 0.06f); _acted = true; }
                    // Drift onto the ledge only once the feet are above it.
                    if (_acted && c.Pos.Y + 32f < 515f && c.Pos.X < 640f) c.Input.Hold(Keys.D, true);
                    return _acted && c.StepTime > 0.4f && c.Grounded;
                }),
                ("climb", 6f, c =>
                {
                    if (c.Pos.X > 760f) return c.Grounded; // over the top (or overshot): just land
                    c.Input.Hold(Keys.D, true);
                    if (c.Pos.X > 690f || c.Climbing) c.Input.Hold(Keys.W, true);
                    if (c.Grounded && c.Pos.X > 690f && !c.Climbing && !_jump.Busy(c.Time) && c.Pos.Y > 400f) _jump.Press(c.Time, 0.15f);
                    return c.Pos.Y < 215f && c.Grounded;
                }),
                ("rest", 1.0f, c => false),
                ("run-top", 2.5f, c => WalkTo(c, 935f)),
                ("dash-glide", 6f, c =>
                {
                    // Jump off the top, air-dash, then hold jump to glide down toward the crates.
                    c.Input.Hold(Keys.D, c.Pos.X < 1560f);
                    if (!_acted && c.Grounded) { _jump.Press(c.Time, 0.2f); _dash.Press(c.Time + 0.3f, 0.06f); _acted = true; }
                    if (_acted && c.StepTime > 0.65f) c.Input.Hold(Keys.Space, true);
                    return _acted && c.StepTime > 0.8f && c.Grounded;
                }),
                ("to-crates", 4f, c => (c.Grounded && c.Pos.Y < 500f) || WalkTo(c, 1640f)), // landed on the crate ledge already?
                ("crate-ledge", 2.5f, c =>
                {
                    if (!_acted && c.Grounded && c.Pos.Y < 500f) return true;
                    if (!_acted && c.Grounded) { _jump.Chain(c.Time, 3, 0.22f, 0.06f); _acted = true; }
                    if (_acted && c.Pos.Y + 32f < 515f && c.Pos.X < 1730f) c.Input.Hold(Keys.D, true);
                    return _acted && c.StepTime > 0.4f && c.Grounded;
                }),
                ("pound", 2.5f, c => Pound(c, 1760f, 1832f)),
                ("pound-2", 2.5f, c => Pound(c, 1760f, 1880f)),
                ("to-edge", 3f, c => WalkTo(c, 2010f)),
                ("leap-glide", 5f, c =>
                {
                    c.Input.Hold(Keys.D, true);
                    if (!_acted && c.Grounded) { _jump.Chain(c.Time, 3, 0.22f, 0.06f); _acted = true; }
                    if (_acted && c.StepTime > 0.9f) c.Input.Hold(Keys.Space, true);
                    return _acted && c.StepTime > 1.0f && c.Grounded;
                }),
                ("end", 99f, c => false),
            };
        }

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            input.ReleaseAll();
            var c = new Ctx { World = world, Time = time, StepTime = time - _stepStart, Input = input };

            Entity player = null;
            foreach (var e in world.Query<PlayerComponent, InputComponent, PositionComponent>()) { player = e; break; }
            if (player != null)
            {
                c.Pos = world.GetComponent<PositionComponent>(player).Value;
                c.Vel = world.TryGetComponent<VelocityComponent>(player, out var v) ? v.Value : Vector2.Zero;
                c.Grounded = world.TryGetComponent<GroundedComponent>(player, out var g) && g.IsGrounded;
                c.Climbing = world.TryGetComponent<WallClimbComponent>(player, out var wc) && wc.IsClimbing;
                c.Gliding = world.TryGetComponent<GlidingComponent>(player, out var gl) && gl.IsGliding;
                c.Stamina = world.TryGetComponent<StaminaComponent>(player, out var st) ? st.CurrentStamina : 0f;
            }

            if (time >= _nextLog)
            {
                _nextLog = time + 0.5f;
                bool talking = false;
                foreach (var d in world.Query<DialogueComponent>()) talking |= world.GetComponent<DialogueComponent>(d).IsActive;
                Console.WriteLine($"[hike-bot] t={time:0.0} step={(_step < _steps.Count ? _steps[_step].Name : "done")} pos=({c.Pos.X:0},{c.Pos.Y:0}) vel=({c.Vel.X:0},{c.Vel.Y:0}) ground={c.Grounded} climb={c.Climbing} glide={c.Gliding} stam={c.Stamina:0.0} talk={talking}");
            }

            if (_step < _steps.Count && (player != null || _step == 0))
            {
                var (name, timeout, run) = _steps[_step];
                if (run(c) || c.StepTime >= timeout)
                {
                    if (c.StepTime >= timeout && timeout < 90f) Console.WriteLine($"[hike-bot] step {name} timed out at t={time:0.0}");
                    _step++;
                    _stepStart = time;
                    _acted = false;
                    _stuck = 0f;
                }
            }
            _lastPos = c.Pos;

            _jump.Apply(time, input);
            _talk.Apply(time, input);
            _dash.Apply(time, input);
            _pound.Apply(time, input);
            _enter.Apply(time, input);
        }

        /// <summary>From <paramref name="fromX"/>, jumps toward <paramref name="crateX"/> and slams down on it.</summary>
        private bool Pound(Ctx c, float fromX, float crateX)
        {
            if (!_acted)
            {
                if (Math.Abs(c.Pos.X - fromX) > 8f) { c.Input.Hold(c.Pos.X < fromX ? Keys.D : Keys.A, true); return false; }
                if (!c.Grounded) return false;
                _jump.Press(c.Time, 0.3f);
                _acted = true;
            }
            if (c.StepTime < 0.5f && c.Pos.X < crateX) c.Input.Hold(Keys.D, true);
            if (c.StepTime >= 0.5f && !_pound.Busy(c.Time) && !c.Grounded && c.StepTime < 0.6f) _pound.Press(c.Time, 0.08f);
            return c.StepTime > 1.0f && c.Grounded;
        }

        /// <summary>Walks toward <paramref name="x"/>; hops (with air jumps) when it stops making progress.</summary>
        private bool WalkTo(Ctx c, float x)
        {
            float dx = x - c.Pos.X;
            if (Math.Abs(dx) < 10f) return true;
            c.Input.Hold(dx < 0 ? Keys.A : Keys.D, true);
            if (Math.Abs(c.Pos.X - _lastPos.X) < 0.3f) _stuck += 1f / 60f; else _stuck = 0f;
            if (_stuck > 0.3f && c.Grounded && !_jump.Busy(c.Time)) { _jump.Chain(c.Time, 2, 0.22f, 0.06f); _stuck = 0f; }
            return false;
        }
    }
}
