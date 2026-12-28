using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Balance
{
    /// <summary>How the simulated pilot plays. All knobs 0..1 unless noted; presets in <see cref="Preset"/>.</summary>
    public sealed class ArenaSimSkill
    {
        public string Name = "average";
        /// <summary>Aim error: standard deviation in radians, re-rolled every decision.</summary>
        public float AimError = .18f;
        /// <summary>Seconds between decisions, and how long a new enemy shot goes unnoticed.</summary>
        public float Reaction = .22f;
        /// <summary>Chance to react to a shot that will hit (sidestep).</summary>
        public float Dodge = .55f;
        /// <summary>Chance to dash out of a shot about to land.</summary>
        public float DashUse = .5f;
        /// <summary>Chance per decision to use the ability when it would help.</summary>
        public float AbilityUse = .8f;
        /// <summary>Chance per decision to start a REWRITE when a target is close and nothing is incoming.</summary>
        public float RewriteUse = .4f;
        /// <summary>Chance per decision to fire the secondary when it is ready and a target is in range.</summary>
        public float SecondaryUse = .6f;
        /// <summary>How much of the target's motion the aim leads (0 = aim at the body).</summary>
        public float Lead = .5f;

        public static ArenaSimSkill Preset(string name) => (name ?? "average").ToLowerInvariant() switch
        {
            "novice" => new ArenaSimSkill { Name = "novice", AimError = .35f, Reaction = .38f, Dodge = .2f, DashUse = .15f, AbilityUse = .45f, RewriteUse = .1f, SecondaryUse = .3f, Lead = 0f },
            "skilled" => new ArenaSimSkill { Name = "skilled", AimError = .09f, Reaction = .15f, Dodge = .8f, DashUse = .8f, AbilityUse = .95f, RewriteUse = .6f, SecondaryUse = .8f, Lead = .8f },
            "expert" => new ArenaSimSkill { Name = "expert", AimError = .045f, Reaction = .1f, Dodge = .95f, DashUse = .95f, AbilityUse = 1f, RewriteUse = .75f, SecondaryUse = .9f, Lead = 1f },
            _ => new ArenaSimSkill(),
        };

        public override string ToString() => string.Format(CultureInfo.InvariantCulture,
            "{0} aim={1} react={2} dodge={3} dash={4} ability={5} rewrite={6} secondary={7} lead={8}",
            Name, AimError, Reaction, Dodge, DashUse, AbilityUse, RewriteUse, SecondaryUse, Lead);
    }

    /// <summary>Level-up policy of the simulated pilot.</summary>
    public enum ArenaSimPolicy { Random, Greedy, Offense, Defense }

    /// <summary>
    /// A skill-model pilot for the headless simulator. It plays through a virtual controller (sticks, triggers, buttons), so
    /// every input goes down the same path as a real pad: kite and circle the nearest threat, sidestep shots it noticed
    /// (reaction time, dodge chance), dash out of late ones, aim with an error and partial lead, use the ability in a crowd
    /// or when hurt, REWRITE nearby enemies, and pick level-up cards by a policy. Footage/balance comparisons only: it is
    /// not a human, so absolute numbers are calibrated against the user's own run logs.
    /// </summary>
    public sealed class ArenaSimBot : IInputSource
    {
        public readonly ArenaSimSkill Skill;
        public readonly ArenaSimPolicy Policy;
        private readonly Random _random;
        private Vector2 _move, _aim = Vector2.UnitX;
        private bool _fire, _secondary, _rewrite;
        private int _rewriteTargetId = -1;
        private readonly HashSet<Buttons> _tap = new HashSet<Buttons>();
        private readonly HashSet<Buttons> _held = new HashSet<Buttons>();
        private float _decisionTimer, _aimNoise, _time, _rewriteHeld, _choosingFor;
        private readonly Dictionary<int, float> _seen = new Dictionary<int, float>();
        private readonly Dictionary<int, bool> _willDodge = new Dictionary<int, bool>();
        private readonly List<int> _stale = new List<int>();
        private int _strafeSign = 1;
        private bool _readBodies;
        internal static readonly bool Trace = Environment.GetEnvironmentVariable("VECTOR_SIM_TRACE") == "1";
        private static readonly Rectangle Arena = new Rectangle(0, 0, 960, 540);

        public ArenaSimBot(ArenaSimSkill skill, ArenaSimPolicy policy, int seed)
        {
            Skill = skill ?? new ArenaSimSkill();
            Policy = policy;
            _random = new Random(seed);
        }

        // ---- IInputSource: a connected controller ----
        public KeyboardState Keyboard() => default;
        public MouseState Mouse() => new MouseState(640, 360, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        public GamePadState GamePad()
        {
            var buttons = new List<Buttons>(_tap);
            foreach (var b in _held) buttons.Add(b);
            if (_rewrite) buttons.Add(Buttons.X);
            return new GamePadState(new Vector2(_move.X, -_move.Y), new Vector2(_aim.X, -_aim.Y), _secondary ? 1f : 0f, _fire ? 1f : 0f, buttons.ToArray());
        }

        public void EndFrame() => _tap.Clear();

        /// <summary>Reads the world and sets this frame's virtual controller.</summary>
        public void Think(World world, float dt)
        {
            _time += dt;
            if (!ArenaWorld.TryGetPlayer(world, out var player, out var me)) return;
            if (ArenaProgressionSystem.IsUpgradeOpen(world)) { ChooseCard(world, player, dt); return; }
            _choosingFor = 0f;

            // Threats: enemy bodies and enemy shots.
            Entity nearest = null; float nearestDistance = float.MaxValue; Vector2 nearestCenter = me, nearestVelocity = Vector2.Zero;
            Vector2 away = Vector2.Zero; int crowd = 0;
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent, PositionComponent>())
            {
                if (world.GetComponent<StatsComponent>(entity).IsDead || world.HasComponent<ConvertedComponent>(entity)) continue;
                Vector2 center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                float radius = world.TryGetComponent<ColliderComponent>(entity, out var collider) ? Math.Max(collider.Bounds.Width, collider.Bounds.Height) * .5f : 14f;
                float distance = Math.Max(1f, Vector2.Distance(center, me) - radius);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance; nearest = entity; nearestCenter = center;
                    nearestVelocity = world.TryGetComponent<VelocityComponent>(entity, out var v) ? v.Value : Vector2.Zero;
                }
                if (distance < 170f) { crowd++; float push = (170f - distance) / 170f; away += Vector2.Normalize(me - center + new Vector2(.01f, 0f)) * push * push * 2.2f; }
            }

            Vector2 dodge = Vector2.Zero; float soonest = float.MaxValue;
            // Fast bodies (chargers, lunging bosses) are dodged like big shots, if the pilot reads them this decision.
            if (_readBodies)
                foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent, PositionComponent>())
                {
                    if (world.GetComponent<StatsComponent>(entity).IsDead || world.HasComponent<ConvertedComponent>(entity)) continue;
                    if (!world.TryGetComponent<VelocityComponent>(entity, out var bodyVelocity) || bodyVelocity.Value.LengthSquared() < 120f * 120f) continue;
                    Vector2 p = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    float radius = world.TryGetComponent<ColliderComponent>(entity, out var c2) ? Math.Max(c2.Bounds.Width, c2.Bounds.Height) * .5f : 14f;
                    Vector2 v = bodyVelocity.Value;
                    float t = Vector2.Dot(me - p, v) / v.LengthSquared();
                    if (t < 0f || t > .8f) continue;
                    Vector2 closest = p + v * t;
                    float bodyMiss = Vector2.Distance(closest, me);
                    if (bodyMiss > radius + 24f) continue;
                    Vector2 side = me - closest;
                    if (side.LengthSquared() < .01f) side = new Vector2(-v.Y, v.X);
                    dodge += Vector2.Normalize(side) * (2f / (t + .15f));
                    soonest = Math.Min(soonest, ContactTime(t, bodyMiss, radius + 14f, v.Length()));
                }
            // Telegraphed beams (Rayer lines, boss lasers) and Sweeper lanes: step off the line.
            if (_readBodies)
            {
                foreach (var entity in world.Query<Combat.Components.TelegraphedLineHazardComponent, PositionComponent>())
                {
                    var line = world.GetComponent<Combat.Components.TelegraphedLineHazardComponent>(entity);
                    if (line.TargetFaction != AI.Components.Faction.Player) continue;
                    Vector2 origin = world.GetComponent<PositionComponent>(entity).Value;
                    AvoidSegment(origin, origin + line.Direction * line.Range, line.HalfWidth + 22f, me, line.IsActive ? 0f : line.ChargeTime, ref dodge, ref soonest);
                }
                foreach (var entity in world.Query<Combat.Components.LinkedBeamComponent, PositionComponent>())
                {
                    var beam = world.GetComponent<Combat.Components.LinkedBeamComponent>(entity);
                    if (beam.TargetFaction != AI.Components.Faction.Player || !world.TryGetEntity(beam.PartnerId, out var partner) || !world.TryGetComponent<PositionComponent>(partner, out var partnerPosition)) continue;
                    Vector2 a1 = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    Vector2 a2 = ArenaWorld.GetCenter(world, partner, partnerPosition.Value);
                    AvoidSegment(a1, a2, beam.HalfWidth + 20f, me, Math.Max(0f, beam.WarmupTime - beam.Elapsed), ref dodge, ref soonest);
                }
            }
            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent, VelocityComponent>())
            {
                var shot = world.GetComponent<ArenaProjectileComponent>(entity);
                if (shot.IsPlayerOwned) continue;
                if (!_seen.ContainsKey(entity.Id)) { _seen[entity.Id] = _time; _willDodge[entity.Id] = _random.NextDouble() < Skill.Dodge; }
                if (_time - _seen[entity.Id] < Skill.Reaction || !_willDodge[entity.Id]) continue;
                Vector2 p = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                Vector2 v = world.GetComponent<VelocityComponent>(entity).Value;
                float speedSq = v.LengthSquared();
                if (speedSq < 1f) continue;
                float t = Vector2.Dot(me - p, v) / speedSq;
                if (t < 0f || t > .9f) continue;
                Vector2 closest = p + v * t;
                float miss = Vector2.Distance(closest, me);
                if (miss > 30f) continue;
                Vector2 side = me - closest;
                if (side.LengthSquared() < .01f) side = new Vector2(-v.Y, v.X);
                dodge += Vector2.Normalize(side) * (1.6f / (t + .15f));
                soonest = Math.Min(soonest, ContactTime(t, miss, 19f, MathF.Sqrt(speedSq)));
            }
            Prune(world);

            // Decisions at the pilot's reaction cadence.
            _decisionTimer -= dt;
            bool decide = _decisionTimer <= 0f;
            if (decide)
            {
                _decisionTimer = Skill.Reaction;
                _aimNoise = Gaussian() * Skill.AimError;
                _readBodies = _random.NextDouble() < Skill.Dodge;
                if (_random.NextDouble() < .08) _strafeSign = -_strafeSign;
            }

            // Movement: keep a working distance from the nearest threat, circle it, stay off the walls, sidestep shots.
            Vector2 move = away + dodge * 1.4f;
            if (nearest != null)
            {
                Vector2 toward = nearestCenter - me;
                float d = toward.Length();
                if (d > .1f)
                {
                    toward /= d;
                    float preferred = 190f + (world.HasComponent<ArenaBossComponent>(nearest) ? 90f : 0f);
                    move += toward * MathHelper.Clamp((d - preferred) / 120f, -1f, .6f);
                    move += new Vector2(-toward.Y, toward.X) * _strafeSign * .55f;
                }
            }
            Vector2 center2 = new Vector2(Arena.Center.X, Arena.Center.Y);
            float edge = Math.Min(Math.Min(me.X - Arena.Left, Arena.Right - me.X), Math.Min(me.Y - Arena.Top, Arena.Bottom - me.Y));
            if (edge < 120f) move += Vector2.Normalize(center2 - me) * (120f - edge) / 45f;
            _move = move.LengthSquared() > 1f ? Vector2.Normalize(move) : move;

            // Aim (with lead and error) and fire.
            _fire = _secondary = false;
            if (nearest != null)
            {
                float travel = Math.Max(1f, Vector2.Distance(nearestCenter, me)) / 360f;
                Vector2 target = nearestCenter + nearestVelocity * travel * Skill.Lead;
                Vector2 aim = target - me;
                if (aim.LengthSquared() > 1f)
                {
                    float angle = MathF.Atan2(aim.Y, aim.X) + _aimNoise;
                    _aim = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                }
                _fire = true;
                if (decide && world.TryGetComponent<ArenaWeaponComponent>(player, out var weapon) && weapon.SecondaryCooldown <= 0f &&
                    Vector2.Distance(nearestCenter, me) < 330f && _random.NextDouble() < Skill.SecondaryUse)
                { _fire = false; _secondary = true; }
            }

            if (Trace && nearest != null && world.HasComponent<ArenaBossComponent>(nearest) && ((int)(_time * 60f)) % 6 == 0)
            {
                var bv = world.TryGetComponent<VelocityComponent>(nearest, out var bvv) ? bvv.Value : Vector2.Zero;
                var dashState = world.GetComponent<ArenaDashComponent>(player);
                Console.Error.WriteLine(string.Format(CultureInfo.InvariantCulture, "[trace] t={0:0.00} me=({1:0},{2:0}) boss=({3:0},{4:0}) bv={5:0} d={6:0} soon={7:0.00} dodge=({8:0.0},{9:0.0}) move=({10:0.0},{11:0.0}) dashCd={12:0.00} hp={13}",
                    _time, me.X, me.Y, nearestCenter.X, nearestCenter.Y, bv.Length(), nearestDistance, soonest, dodge.X, dodge.Y, _move.X, _move.Y, dashState.Cooldown, world.GetComponent<StatsComponent>(player).Health));
            }
            // Dash out of a shot about to land.
            if (soonest < .22f && _random.NextDouble() < Skill.DashUse * dt * 30f) { _tap.Add(Buttons.LeftShoulder); if (dodge.LengthSquared() > .01f) _move = Vector2.Normalize(dodge); }

            // Ability: in a crowd, or hurt with something close.
            if (decide && world.TryGetComponent<ArenaWeaponComponent>(player, out var w2) && w2.AbilityCooldown <= 0f)
            {
                var stats = world.GetComponent<StatsComponent>(player);
                bool crowded = crowd >= 3 || (stats.Health <= stats.MaxHealth * .4f && nearestDistance < 120f) || (world.HasComponent<ArenaBossComponent>(nearest ?? player) && nearestDistance < 260f);
                if (crowded && _random.NextDouble() < Skill.AbilityUse) _tap.Add(Buttons.RightShoulder);
            }

            // REWRITE: now and then pick a close, light enemy (channel time grows with its health), close in without
            // shooting it, hold X until it turns; give up when shots come, it dies, or it takes too long.
            int allies = 0;
            foreach (var entity in world.Query<ConvertedComponent, StatsComponent>()) if (!world.GetComponent<StatsComponent>(entity).IsDead) allies++;
            Entity rewriteTarget = null;
            if (_rewriteTargetId >= 0 && (!world.TryGetEntity(_rewriteTargetId, out rewriteTarget) || !world.HasComponent<StatsComponent>(rewriteTarget) ||
                world.GetComponent<StatsComponent>(rewriteTarget).IsDead || world.HasComponent<ConvertedComponent>(rewriteTarget)))
            {
                if (rewriteTarget != null && world.HasComponent<ConvertedComponent>(rewriteTarget)) RewritesDone++;
                rewriteTarget = null; _rewriteTargetId = -1; _rewrite = false;
            }
            if (rewriteTarget == null && decide && allies < ArenaRewriteTuning.MaxAllies && soonest > 1f && crowd <= 3 && _random.NextDouble() < Skill.RewriteUse * .15f)
            {
                float best = 240f;
                foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent, PositionComponent>())
                {
                    var stats = world.GetComponent<StatsComponent>(entity);
                    if (stats.IsDead || stats.Health > 8f || world.HasComponent<ConvertedComponent>(entity) || world.HasComponent<ArenaBossComponent>(entity)) continue;
                    float d = Vector2.Distance(ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value), me);
                    if (d < best) { best = d; rewriteTarget = entity; }
                }
                if (rewriteTarget != null) { _rewriteTargetId = rewriteTarget.Id; _rewriteHeld = 0f; }
            }
            if (rewriteTarget != null)
            {
                _rewriteHeld += dt;
                Vector2 targetCenter = ArenaWorld.GetCenter(world, rewriteTarget, world.GetComponent<PositionComponent>(rewriteTarget).Value);
                float d = Vector2.Distance(targetCenter, me);
                if (soonest < .35f || _rewriteHeld > 5f || d > 300f) { _rewriteTargetId = -1; _rewrite = false; }
                else
                {
                    if (d > ArenaRewriteTuning.Range * .7f) _move = Vector2.Normalize(Vector2.Normalize(targetCenter - me) * 1.2f + dodge * 1.4f + away * .3f);
                    else _move = dodge.LengthSquared() > .01f ? Vector2.Normalize(dodge) : _move * .2f;
                    _rewrite = d < ArenaRewriteTuning.Range * .9f;
                    if (nearest == rewriteTarget) { _fire = _secondary = false; } // don't shoot the one being rewritten
                }
            }
        }

        /// <summary>REWRITEs this pilot finished (counted when the target turns).</summary>
        public int RewritesDone { get; private set; }

        /// <summary>Adds a push off a dangerous line segment when the pilot stands within <paramref name="reach"/> of it.</summary>
        private static void AvoidSegment(Vector2 a, Vector2 b, float reach, Vector2 me, float timeLeft, ref Vector2 dodge, ref float soonest)
        {
            Vector2 ab = b - a;
            float lengthSq = ab.LengthSquared();
            if (lengthSq < 1f) return;
            float u = MathHelper.Clamp(Vector2.Dot(me - a, ab) / lengthSq, 0f, 1f);
            Vector2 closest = a + ab * u;
            float distance = Vector2.Distance(me, closest);
            if (distance > reach) return;
            Vector2 side = me - closest;
            if (side.LengthSquared() < .01f) side = new Vector2(-ab.Y, ab.X);
            dodge += Vector2.Normalize(side) * (2.4f / (timeLeft + .2f));
            soonest = Math.Min(soonest, timeLeft);
        }

        /// <summary>Seconds until the edges touch (closest approach at <paramref name="t"/>, centers <paramref name="miss"/> apart then).</summary>
        private static float ContactTime(float t, float miss, float reach, float speed)
        {
            if (miss >= reach || speed < 1f) return t;
            return Math.Max(0f, t - MathF.Sqrt(reach * reach - miss * miss) / speed);
        }

        private void Prune(World world)
        {
            if (_seen.Count < 256) return;
            foreach (var id in _seen.Keys) if (!world.TryGetEntity(id, out _)) _stale.Add(id);
            foreach (var id in _stale) { _seen.Remove(id); _willDodge.Remove(id); }
            _stale.Clear();
        }

        private void ChooseCard(World world, Entity player, float dt)
        {
            _move = Vector2.Zero; _fire = _secondary = _rewrite = false; _rewriteTargetId = -1;
            _choosingFor += dt;
            if (!world.TryGetComponent<ArenaExperienceComponent>(player, out var xp) || xp.InputLockout > 0f || _choosingFor < .25f) return;
            var cards = ArenaProgressionSystem.Cards(world, xp);
            if (cards.Length == 0) return;
            int pick = PickCard(world, player, cards);
            if (world.TryGetComponent<UISelectionCursorComponent>(player, out var cursor)) { cursor.Index = pick; world.AddComponent(player, cursor); }
            xp.SelectedIndex = pick;
            world.AddComponent(player, xp);
            _tap.Add(Buttons.A);
            _choosingFor = -1f; // one press per offer
        }

        internal int PickCard(World world, Entity player, ArenaProgressionSystem.LevelUpCard[] cards)
        {
            if (Policy == ArenaSimPolicy.Random) return _random.Next(cards.Length);
            int best = 0; float bestScore = float.MinValue;
            var stats = world.GetComponent<StatsComponent>(player);
            for (int i = 0; i < cards.Length; i++)
            {
                float score = cards[i].Evolution.HasValue ? 10f : Score(cards[i].Upgrade, stats);
                score += (float)_random.NextDouble() * .5f;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        private float Score(ArenaUpgradeKind upgrade, StatsComponent stats)
        {
            bool hurt = stats.Health <= stats.MaxHealth * .5f;
            if (upgrade == ArenaUpgradeKind.ReinforcedHull) return hurt ? 9f : 3f;
            if (upgrade == ArenaUpgradeKind.Repair) return hurt ? 8f : .5f;
            if (ArenaRoundUpgrades.IsExtra(upgrade)) return upgrade == ArenaUpgradeKind.OverclockDamage || upgrade == ArenaUpgradeKind.OverclockCycle ? 2.5f : 1.5f;
            float offense = upgrade switch
            {
                ArenaUpgradeKind.RapidFire or ArenaUpgradeKind.PowerShot or ArenaUpgradeKind.SpreadShot or ArenaUpgradeKind.CriticalShot or ArenaUpgradeKind.HeavyRounds => 6f,
                ArenaUpgradeKind.GlassCannon => hurt ? 1f : 5f,
                ArenaUpgradeKind.Redline or ArenaUpgradeKind.Surge or ArenaUpgradeKind.Sidearm => 3.5f,
                ArenaUpgradeKind.PiercingRounds or ArenaUpgradeKind.ExplosiveShots or ArenaUpgradeKind.HomingShots or ArenaUpgradeKind.SplittingShots => 5f,
                ArenaUpgradeKind.Execution or ArenaUpgradeKind.LastShot or ArenaUpgradeKind.Momentum or ArenaUpgradeKind.CloseQuarters or ArenaUpgradeKind.PerfectReload => 4f,
                ArenaUpgradeKind.LargerShots or ArenaUpgradeKind.BouncingShots or ArenaUpgradeKind.LongerRange or ArenaUpgradeKind.SwiftBolts or ArenaUpgradeKind.Crossfire => 3f,
                _ => 2f,
            };
            float defense = upgrade switch
            {
                ArenaUpgradeKind.DashDrive or ArenaUpgradeKind.AbilityCapacitor or ArenaUpgradeKind.Deflector => 6f,
                ArenaUpgradeKind.ReflectDash or ArenaUpgradeKind.Uplink or ArenaUpgradeKind.Loyalty => 4f,
                ArenaUpgradeKind.Knockback or ArenaUpgradeKind.BlastRadius or ArenaUpgradeKind.DashShot or ArenaUpgradeKind.Aftershock => 4f,
                _ => 1.5f,
            };
            return Policy switch
            {
                ArenaSimPolicy.Offense => offense * 1.5f + defense * .3f,
                ArenaSimPolicy.Defense => defense * 1.5f + offense * .4f,
                _ => Math.Max(offense, defense * .9f),
            };
        }

        private float Gaussian()
        {
            double u1 = 1.0 - _random.NextDouble(), u2 = _random.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
        }
    }
}
