using System;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.GameConfigs.Prototypes.Playtest
{
    /// <summary>
    /// Footage-only bot for the <c>platform</c> prototype: grabs the mushroom, runs back through the coin arc
    /// and up onto the one-way ledge, hops the goomba and the spikes, waits for the moving platforms, then
    /// runs back and chains air jumps up to the star and the parkour steps (the player has 1 air jump, but
    /// PlatformerPhysicsSystem never spends it, so the chain is unlimited). Jumps over enemies and spikes in its way.
    /// Not a balance or AI test.
    /// </summary>
    public sealed class PlatformerPlaytestBot : IPlaytestBot
    {
        private readonly BotKeyPresses _jump = new BotKeyPresses(Keys.Space);
        private int _step;
        private float _stepStart;
        private bool _stepJumped;
        private float _nextLog;

        // Route: target x (player's left edge), then what to do there.
        private enum Act { Walk, Jump, DoubleJump, Wait, Tower }
        private static readonly (float X, Act Act, float Arg)[] Route =
        {
            (200f, Act.Wait, 0.6f),
            (452f, Act.Tower, 1f),      // hop in place into the mushroom under the ledge
            (225f, Act.Walk, 0f),
            (240f, Act.Jump, 0f),       // coin arc
            (320f, Act.Jump, 0f),       // (lands up on the one-way ledge)
            (560f, Act.Wait, 0.5f),
            (770f, Act.DoubleJump, 0f), // over the spikes
            (1000f, Act.Wait, 1.2f),
            (1060f, Act.Jump, 0f),
            (1000f, Act.Wait, 0.6f),
            (560f, Act.Walk, 0f),
            (585f, Act.Tower, 8f),      // air-jump chain up to the star
            (360f, Act.Jump, 0f),       // last coin
            (160f, Act.Wait, 0.4f),
            (150f, Act.Tower, 6f),      // up to the parkour steps
            (255f, Act.Jump, 0f),
            (355f, Act.Jump, 0f),
            (400f, Act.Wait, 0.6f),
            (700f, Act.Walk, 0f),
            (770f, Act.DoubleJump, 0f),
            (980f, Act.Wait, 1.0f),
            (600f, Act.Walk, 0f),
            (300f, Act.Wait, 99f),
        };

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            input.ReleaseAll();
            Entity player = null;
            foreach (var e in world.Query<PlatformDemoPlayerComponent, PositionComponent>()) { player = e; break; }
            if (player == null) return;

            var pos = world.GetComponent<PositionComponent>(player).Value;
            bool grounded = world.TryGetComponent<GroundedComponent>(player, out var g) && g.IsGrounded;
            bool dead = world.TryGetComponent<StatsComponent>(player, out var stats) && stats.IsDead;

            if (time >= _nextLog)
            {
                _nextLog = time + 1f;
                Console.WriteLine($"[platform-bot] t={time:0.0} step={_step} pos=({pos.X:0},{pos.Y:0}) grounded={grounded} hp={stats.Health}");
            }

            if (_step >= Route.Length || dead) { _jump.Apply(time, input); return; }
            var (targetX, act, arg) = Route[_step];
            float dx = targetX - pos.X;
            int dir = Math.Abs(dx) < 6f ? 0 : Math.Sign(dx);

            bool arrived = dir == 0;
            if (!arrived)
            {
                input.Hold(dir < 0 ? Keys.A : Keys.D, true);
                JumpHazards(world, pos, dir, grounded, time);
            }
            else
            {
                switch (act)
                {
                    case Act.Walk: Next(time); break;
                    case Act.Wait:
                        if (time - _stepStart >= arg) Next(time);
                        break;
                    case Act.Jump:
                    case Act.DoubleJump:
                        if (!_stepJumped && grounded && !_jump.Busy(time))
                        {
                            if (act == Act.Jump) _jump.Press(time, 0.3f); else _jump.Chain(time, 2, 0.26f, 0.04f);
                            _stepJumped = true;
                        }
                        if (_stepJumped) Next(time);
                        break;
                    case Act.Tower:
                        if (!_stepJumped && grounded && !_jump.Busy(time)) { _jump.Chain(time, (int)arg, 0.26f, 0.04f); _stepJumped = true; }
                        if (_stepJumped && !_jump.Busy(time) && grounded) Next(time);
                        break;
                }
                // A jump step hands over at take-off: keep running toward the next target so the arc carries forward.
                if ((act == Act.Jump || act == Act.DoubleJump) && _step < Route.Length)
                {
                    int nextDir = Math.Sign(Route[_step].X - pos.X);
                    if (nextDir != 0) input.Hold(nextDir < 0 ? Keys.A : Keys.D, true);
                }
            }

            _jump.Apply(time, input);
        }

        private void Next(float time)
        {
            _step++;
            _stepStart = time;
            _stepJumped = false;
        }

        /// <summary>Double-jumps over a goomba or spike block just ahead.</summary>
        private void JumpHazards(World world, Vector2 pos, int dir, bool grounded, float time)
        {
            if (!grounded || _jump.Busy(time)) return;
            foreach (var e in world.Query<ContactDamageComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(e, out var s) && s.IsDead) continue;
                var p = world.GetComponent<PositionComponent>(e).Value;
                float ahead = (p.X - pos.X) * dir;
                bool moving = world.HasComponent<PatrolComponent>(e);
                if (ahead > -4f && ahead < (moving ? 70f : 48f) && Math.Abs(p.Y - pos.Y) < 50f)
                {
                    _jump.Chain(time, 2, 0.26f, 0.04f);
                    return;
                }
            }
        }
    }
}
