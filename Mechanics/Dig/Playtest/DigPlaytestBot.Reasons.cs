using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.PixelTerrain.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// Bot <c>reasons</c> (footage of a level played like a person): leaves the route for the nearest visible ore
    /// pocket, digs to it, mines its ore (fighting whatever lives there: the shift bot swings at anything in reach),
    /// steps out from under cracking rock, heads for the lift when the tremors start (or the satchel is heavy, or two
    /// pockets are done), refills and patches up at a station, then hovers CLOCK OUT before deciding: heavy or hurt =
    /// clock out, else go deeper (<c>deeper:N</c> times at most).
    /// </summary>
    public sealed partial class DigPlaytestBot
    {
        private Vector2 _planGoal;
        private int _pocketId;
        private float _pocketSince, _atPocketSince;
        private readonly HashSet<int> _pocketsDone = new HashSet<int>();
        private Vector2 _pocketCenter;
        private int _pocketRadius;
        private const float PocketTimeout = 26f, MineTimeout = 14f;

        private void ResetReasons()
        {
            _pocketId = 0;
            _pocketsDone.Clear();
            _atPocketSince = -1f;
            _planGoal = new Vector2(-999f, -999f);
        }

        /// <summary>The pocket to go to (false = go to the lift). <paramref name="atPocket"/>: close enough to mine.</summary>
        private bool ReasonsGoal(World world, DigWorldComponent map, Vector2 pos, DigPlayerComponent dig, float time, float onLevel, out Vector2 goal, out bool atPocket)
        {
            goal = pos;
            atPocket = false;
            if (DigTremorPressure.WristText(world) != null && !Lingering(world)) return false; // the rock is coming down: go
            if (DigReasonsRules.Load(dig) >= 0.85f || _pocketsDone.Count >= 2) return false;

            // Current pocket still worth it?
            if (_pocketId != 0)
            {
                bool alive = false;
                foreach (var e in world.Query<DigOrePocketComponent>())
                {
                    if (e.Id != _pocketId) continue;
                    var p = world.GetComponent<DigOrePocketComponent>(e);
                    alive = !p.MinedOut;
                    break;
                }
                bool timedOut = time - _pocketSince > PocketTimeout || (_atPocketSince >= 0f && time - _atPocketSince > MineTimeout);
                if (!alive || timedOut)
                {
                    _pocketsDone.Add(_pocketId);
                    Console.WriteLine($"[dig-bot] pocket done at {onLevel:0.0}s (mined out: {!alive}) gold={dig.Gold}");
                    _pocketId = 0;
                    _atPocketSince = -1f;
                }
            }
            if (_pocketId == 0)
            {
                // The pocket that costs the least detour: near the bot, not far off the way to the lift.
                Vector2 lift = pos;
                foreach (var e in world.Query<DigLiftComponent, PositionComponent>()) lift = world.GetComponent<PositionComponent>(e).Value;
                float best = float.MaxValue;
                foreach (var e in world.Query<DigOrePocketComponent>())
                {
                    if (_pocketsDone.Contains(e.Id)) continue;
                    var p = world.GetComponent<DigOrePocketComponent>(e);
                    if (p.MinedOut) continue;
                    float d = Vector2.Distance(p.Center, pos) + 0.5f * Vector2.Distance(p.Center, lift);
                    if (d >= best) continue;
                    best = d;
                    _pocketId = e.Id;
                    _pocketCenter = p.Center;
                    _pocketRadius = p.Radius;
                }
                if (_pocketId == 0) return false;
                _pocketSince = time;
                Console.WriteLine($"[dig-bot] detour to a pocket {Vector2.Distance(_pocketCenter, pos):0} px away at {onLevel:0.0}s");
            }
            goal = _pocketCenter;
            atPocket = Vector2.Distance(pos, _pocketCenter) < _pocketRadius + 10f;
            if (atPocket && _atPocketSince < 0f) _atPocketSince = time;
            return true;
        }

        /// <summary>Footage (linger:N): still detouring for N s after the tremors start, to film the pressure.</summary>
        private bool Lingering(World world)
        {
            if (_scenario.Linger <= 0f) return false;
            foreach (var e in world.Query<DigTremorComponent>())
                return world.GetComponent<DigTremorComponent>(e).SinceStart < _scenario.Linger;
            return false;
        }

        /// <summary>Nearest gem (else gold) cell of the current pocket.</summary>
        private Vector2? PocketOre(DigWorldComponent map, Vector2 pos)
        {
            Vector2? best = null;
            float bestScore = float.MaxValue;
            int r = _pocketRadius + 6;
            for (int y = (int)_pocketCenter.Y - r; y <= _pocketCenter.Y + r; y++)
                for (int x = (int)_pocketCenter.X - r; x <= _pocketCenter.X + r; x++)
                {
                    var cell = DigWorldUtils.GetCell(map, x, y);
                    if (cell != DigCellType.Gem && DigOres.GoldValue(cell, DigBiomes.Topsoil) <= 0) continue;
                    float score = Vector2.DistanceSquared(pos, new Vector2(x, y)) * (cell == DigCellType.Gem ? 0.6f : 1f);
                    if (score < bestScore) { bestScore = score; best = new Vector2(x, y); }
                }
            return best;
        }

        /// <summary>Rock about to fall over the bot (a tremor drop cracking, or a falling body above): step aside.</summary>
        private static Vector2 DodgeRockfall(World world, Vector2 pos, Vector2 target)
        {
            foreach (var e in world.Query<DigTremorComponent>())
            {
                var t = world.GetComponent<DigTremorComponent>(e);
                if (t.PendingCells != null && MathF.Abs(t.PendingAt.X - pos.X) < 12f && t.PendingAt.Y < pos.Y && pos.Y - t.PendingAt.Y < 60f)
                    return pos + new Vector2(pos.X >= t.PendingAt.X ? 24f : -24f, 0f);
                if (t.Queue != null)
                    foreach (var drop in t.Queue)
                        if (drop.Timer < 0.9f && MathF.Abs(drop.At.X - pos.X) < 12f && drop.At.Y < pos.Y && pos.Y - drop.At.Y < 60f)
                            return pos + new Vector2(pos.X >= drop.At.X ? 24f : -24f, 0f);
            }
            foreach (var e in world.Query<DetachedPixelBodyComponent>())
            {
                var body = world.GetComponent<DetachedPixelBodyComponent>(e);
                float cx = body.TopLeft.X + body.Width / 2f;
                if (MathF.Abs(cx - pos.X) < body.Width / 2f + 8f && body.TopLeft.Y < pos.Y && pos.Y - body.TopLeft.Y < 70f)
                    return pos + new Vector2(pos.X >= cx ? 24f : -24f, 0f);
            }
            return target;
        }

        private void StepReasonsPanel(float time, DigLevelComponent level, BotInput input)
        {
            if (_panelSince < 0f) { _panelSince = time; _nextPanelAct = time + (_name == "clarity" ? 3.2f : 1.8f); Beat("panel-L" + (level.Level + 1), time); }
            var rows = DigLiftPanel.Choices(level);
            var world = _shiftWorld;
            int gold = 0, hp = 5, maxHp = 5;
            float load = 0f;
            foreach (var e in world.Query<DigPlayerComponent, StatsComponent>())
            {
                var d = world.GetComponent<DigPlayerComponent>(e);
                var s = world.GetComponent<StatsComponent>(e);
                gold = d.Gold; load = DigReasonsRules.Load(d); hp = (int)s.Health; maxHp = (int)s.MaxHealth;
                break;
            }
            DigLiftChoice want;
            if (level.Station && !_refilled) want = DigLiftChoice.RefillFuel;
            else if (level.Station && !_healed && hp < maxHp && gold >= DigShiftRules.HealCost) want = DigLiftChoice.Heal;
            else if (level.Last || load > 0.6f || hp <= 2 || _deepersTaken >= _scenario.Deeper) want = DigLiftChoice.ClockOut;
            else want = DigLiftChoice.GoDeeper;
            // First look at CLOCK OUT (what the haul is worth), then make the call.
            bool weighing = time < _panelSince + (_name == "clarity" ? 2.2f : 1.2f) && !level.Station;
            int index = Math.Max(0, rows.IndexOf(weighing ? DigLiftChoice.ClockOut : want));
            var row = DigLiftPanel.Row(level, index).Center.ToVector2();
            input.MousePosition = Vector2.Lerp(input.MousePosition, row, 0.15f);
            if (time < _nextPanelAct || weighing) return;
            input.Click(row);
            _nextPanelAct = time + 1.4f;
            Console.WriteLine($"[dig-bot] lift: {want} (gold {gold}, load {load:0.00}, hp {hp})");
            Beat("choice-" + want + "-L" + (level.Level + 1), time, $"gold={gold}");
            if (want == DigLiftChoice.RefillFuel) _refilled = true;
            else if (want == DigLiftChoice.Heal) _healed = true;
            else if (want == DigLiftChoice.GoDeeper) _deepersTaken++;
            else if (level.Station && !_healed) _healed = true;
        }
    }
}
