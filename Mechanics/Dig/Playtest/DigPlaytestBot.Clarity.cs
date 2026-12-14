using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// Bot <c>clarity</c> (the explainer footage, with scenario key <c>showcase</c>): plays one level the way the
    /// clarity pass wants it read. Guarded pocket first (it walks into the "vein", the mimic wakes, it fights it until
    /// it is dead, then mines the vein), then the gem core (cuts through the hard shell, mines the gems), and when the
    /// tremors start it runs for the lift, looks at CLOCK OUT, then banks or goes deeper. It never gives up on a guard
    /// while the guard lives and gives a hard shell 30 s. Every beat is logged as <c>[dig-beat] name t=seconds</c>
    /// (playtest clock = video time) for the captions.
    /// </summary>
    public sealed partial class DigPlaytestBot
    {
        private readonly List<DigPocketKind> _clarityOrder = new List<DigPocketKind> { DigPocketKind.Guarded, DigPocketKind.HardShell };
        private readonly HashSet<string> _beats = new HashSet<string>();
        private const float ShellTimeout = 30f, GuardedMineTime = 9f;

        private void Beat(string name, float time, string detail = "")
        {
            if (!_beats.Add(name)) return;
            Console.WriteLine($"[dig-beat] {name} t={time:0.00}{(detail.Length > 0 ? " " + detail : "")}");
        }

        /// <summary>The clarity bot's goal: a guard to fight, a pocket to mine, or (false) the lift.</summary>
        private bool ClarityGoal(World world, Vector2 pos, DigPlayerComponent dig, float time, float onLevel, out Vector2 goal, out bool atPocket, out bool fightingGuard)
        {
            goal = pos;
            atPocket = false;
            fightingGuard = false;
            if (DigTremorPressure.Countdown(world).HasValue) Beat("countdown", time);
            if (DigTremorPressure.WristText(world) != null)
            {
                Beat("tremor", time);
                return false;
            }

            if (_pocketId != 0)
            {
                bool alive = false;
                DigOrePocketComponent pocket = default;
                foreach (var e in world.Query<DigOrePocketComponent>())
                    if (e.Id == _pocketId) { pocket = world.GetComponent<DigOrePocketComponent>(e); alive = !pocket.MinedOut; break; }
                bool guards = GuardNear(world, _pocketCenter, _pocketRadius + 46f, pos, out var guardAt, out bool awake);
                float limit = pocket.Kind == DigPocketKind.HardShell ? ShellTimeout : GuardedMineTime;
                bool timedOut = !guards && _atPocketSince >= 0f && time - _atPocketSince > limit;
                if (!alive || timedOut)
                {
                    _pocketsDone.Add(_pocketId);
                    Beat("done-" + pocket.Kind, time, $"gold={dig.Gold} mined out={!alive}");
                    _pocketId = 0;
                    _atPocketSince = -1f;
                }
                else if (guards && Vector2.Distance(pos, _pocketCenter) < _pocketRadius + 60f)
                {
                    // Something lives on this vein: deal with it first (walking into a sleeping mimic wakes it).
                    goal = guardAt;
                    fightingGuard = true;
                    if (awake) Beat("guard-awake", time);
                    return true;
                }
                else if (_pocketKindNow == DigPocketKind.Guarded && _beats.Contains("guard-awake")) Beat("guard-dead", time);
            }
            if (_pocketId == 0)
            {
                while (_clarityOrder.Count > 0)
                {
                    var want = _clarityOrder[0];
                    if (PickPocket(world, pos, want)) break;
                    _clarityOrder.RemoveAt(0);
                }
                if (_pocketId == 0) return false;
                _clarityOrder.RemoveAt(0);
                _pocketSince = time;
                Beat("detour-" + _pocketKindNow, time, $"{Vector2.Distance(_pocketCenter, pos):0} px");
            }
            goal = _pocketCenter;
            atPocket = Vector2.Distance(pos, _pocketCenter) < _pocketRadius + 10f;
            if (atPocket && _atPocketSince < 0f) { _atPocketSince = time; Beat("mine-" + _pocketKindNow, time); }
            return true;
        }

        private DigPocketKind _pocketKindNow;
        private Vector2? _levelStartPos;

        /// <summary>Bot <c>critters</c> (biome footage with key <c>critters</c>): paces 64 px either side of where the
        /// level started, so the enemies spawned there come to it and do their jobs on camera; it swings at anything in
        /// reach (the shared fight rule) and never heads for the lift.</summary>
        private Vector2 CrittersGoal(Vector2 pos, float onLevel)
        {
            _levelStartPos ??= pos;
            return _levelStartPos.Value + new Vector2(MathF.Sin(onLevel * 0.45f) * 64f, 0f);
        }

        private bool PickPocket(World world, Vector2 pos, DigPocketKind kind)
        {
            float best = float.MaxValue;
            foreach (var e in world.Query<DigOrePocketComponent>())
            {
                if (_pocketsDone.Contains(e.Id)) continue;
                var p = world.GetComponent<DigOrePocketComponent>(e);
                if (p.MinedOut || p.Kind != kind) continue;
                float d = Vector2.Distance(p.Center, pos);
                if (d >= best) continue;
                best = d;
                _pocketId = e.Id;
                _pocketCenter = p.Center;
                _pocketRadius = p.Radius;
                _pocketKindNow = p.Kind;
            }
            return _pocketId != 0;
        }

        /// <summary>The nearest living guard (anything but bats, crawlers and burrowers) on a pocket.</summary>
        private static bool GuardNear(World world, Vector2 center, float radius, Vector2 from, out Vector2 at, out bool awake)
        {
            at = center;
            awake = false;
            float best = float.MaxValue;
            bool found = false;
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent, ColliderComponent>())
            {
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                if (enemy.Health <= 0f || !DigClarityRules.IsCritter(enemy.Kind) || enemy.Kind == DigEnemyKind.Mole || enemy.Kind == DigEnemyKind.Worm) continue;
                var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                var c = new Vector2(b.Center.X, b.Center.Y);
                if (Vector2.Distance(c, center) > radius) continue;
                float d = Vector2.Distance(c, from);
                if (d >= best) continue;
                best = d;
                at = c;
                found = true;
                awake = enemy.Kind != DigEnemyKind.Mimic || (world.TryGetComponent<DigMimicComponent>(e, out var m) && m.Awake);
            }
            return found;
        }
    }
}
