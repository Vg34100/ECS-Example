using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Playtest;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Pikmin3D.Playtest
{
    /// <summary>
    /// Footage-only bot for the <c>pikmin</c> playground: plucks two sprouts, throws minions onto the bridge planks
    /// (they carry them to the bridge), walks to the two beasts, locks on and throws a volley, swarm-charges with
    /// the rest, whistles everyone back and heads home. The mouse stays parked on the camera's capture point so the
    /// mouse-look never turns the camera or warps the real cursor. Not a balance or AI test.
    /// </summary>
    public sealed class PikminPlaytestBot : IPlaytestBot
    {
        // Camera3DSystem captures the mouse and re-centres it on (400, 300): parked there, dx = dy = 0.
        private static readonly Vector2 MouseCapturePoint = new Vector2(400, 300);

        private readonly BotKeyPresses _throw = new BotKeyPresses(Keys.J);
        private readonly BotKeyPresses _interact = new BotKeyPresses(Keys.F);
        private readonly BotKeyPresses _lockOn = new BotKeyPresses(Keys.L);
        private readonly BotKeyPresses _jump = new BotKeyPresses(Keys.Space);
        private int _step;
        private float _stepStart, _nextLog;
        private bool _stepActed;

        private enum Act { Wait, Pluck, Throw, LockThrow, Swarm, Whistle, Jump }
        // Walk to (X, Z) (null = stay), then act for Seconds (or Count throws).
        private static readonly (float? X, float? Z, Act Act, float Seconds, int Count)[] Script =
        {
            (null, null, Act.Wait, 1.0f, 0),
            (2f, 2.2f, Act.Pluck, 0.5f, 0),     // sprout at (2, 3)
            (-2.6f, 1.6f, Act.Pluck, 0.5f, 0),  // sprout at (-3, 2)
            (5.0f, 9.6f, Act.Wait, 0.1f, 0),
            (6.2f, 9.6f, Act.Throw, 2.2f, 6),   // facing +X: planks land ~8.5 ahead
            (10.5f, 9.6f, Act.Wait, 2.5f, 0),   // walk up and watch them carry
            (0f, 12.5f, Act.Wait, 0.1f, 0),
            (0f, 14.0f, Act.LockThrow, 2.6f, 7),// facing +Z at the beasts
            (null, null, Act.Swarm, 2.2f, 0),
            (null, null, Act.Jump, 0.6f, 0),
            (null, null, Act.Wait, 1.5f, 0),
            (0f, 16.0f, Act.Whistle, 2.5f, 0),  // call the squad back from the beasts
            (0f, 12.0f, Act.Wait, 0.8f, 0),
            (6f, 9.0f, Act.Wait, 0.1f, 0),
            (12f, 6.5f, Act.Wait, 1.0f, 0),     // look at the bridge
            (12f, 2.0f, Act.Whistle, 1.5f, 0),
            (4f, 0f, Act.Wait, 99f, 0),
        };

        public void Step(World world, float time, float deltaTime, BotInput input)
        {
            input.ReleaseAll();
            input.MousePosition = MouseCapturePoint;

            Entity leader = null;
            foreach (var e in world.Query<SquadLeaderComponent, Transform3DComponent>()) { leader = e; break; }
            if (leader == null) return;
            var pos = world.GetComponent<Transform3DComponent>(leader).Position;

            if (time >= _nextLog)
            {
                _nextLog = time + 1f;
                int following = 0, busy = 0;
                foreach (var m in world.Query<MinionComponent>())
                {
                    var mc = world.GetComponent<MinionComponent>(m);
                    if (mc.State == MinionState.Following) following++; else busy++;
                }
                Console.WriteLine($"[pikmin-bot] t={time:0.0} step={_step} pos=({pos.X:0.0},{pos.Z:0.0}) following={following} other={busy}");
            }

            if (_step < Script.Length)
            {
                var (x, z, act, seconds, count) = Script[_step];
                bool arrived = true;
                if (x.HasValue && z.HasValue && !_stepActed)
                {
                    var to = new Vector2(x.Value - pos.X, z.Value - pos.Z);
                    if (to.Length() > 0.35f) { Steer(to, input); arrived = false; _stepStart = time; }
                }

                if (arrived)
                {
                    if (!_stepActed)
                    {
                        _stepActed = true;
                        _stepStart = time;
                        float gap = count > 0 ? Math.Max(0.25f, seconds / count) : 0f;
                        switch (act)
                        {
                            case Act.Pluck: _interact.Press(time, 0.08f); break;
                            case Act.Throw: for (int i = 0; i < count; i++) _throw.Press(time + i * gap, 0.06f); break;
                            case Act.LockThrow:
                                _lockOn.Press(time, 0.06f);
                                for (int i = 0; i < count; i++) _throw.Press(time + 0.3f + i * gap, 0.06f);
                                break;
                            case Act.Jump: _jump.Press(time, 0.3f); break;
                        }
                    }
                    if (act == Act.Swarm) input.Hold(Keys.C, true);
                    if (act == Act.Whistle) input.Hold(Keys.K, true);
                    if (time - _stepStart >= seconds) { _step++; _stepActed = false; _stepStart = time; }
                }
            }

            _throw.Apply(time, input);
            _interact.Apply(time, input);
            _lockOn.Apply(time, input);
            _jump.Apply(time, input);
        }

        /// <summary>WASD toward a ground-plane offset (camera yaw 0: W = -Z, D = +X).</summary>
        private static void Steer(Vector2 to, BotInput input)
        {
            float ax = Math.Abs(to.X), az = Math.Abs(to.Y);
            float m = Math.Max(ax, az);
            if (ax > m * 0.4f) input.Hold(to.X < 0 ? Keys.A : Keys.D, true);
            if (az > m * 0.4f) input.Hold(to.Y < 0 ? Keys.W : Keys.S, true);
        }
    }
}
