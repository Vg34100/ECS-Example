using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>What the pocket hint points at: the nearest pocket with ore left, where, what kind and roughly its value.</summary>
    public struct DigPocketHint
    {
        public int PocketId;
        public Vector2 Center;
        public DigPocketKind Kind;
        public int Value;
        public float Distance;
        public string Label => DigClarityRules.PocketShort(Kind) + " " + DigClarityRules.Estimate(Value);
    }

    /// <summary>
    /// The clarity pass (2026-12-13): first-sighting callouts (each enemy / pocket type names its job the first time
    /// it comes on screen in a run, once), pickup popups, the haul plate's ticking BANK number, the lift panel's
    /// count-up clock and the enemies' attack tells. Presentation state only: nothing here changes the rules.
    /// </summary>
    public sealed class DigClaritySystem
    {
        public void Update(World world, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            Step(world, deltaTime, p => OnScreen(world, p));
        }

        /// <summary>One frame (tests pass their own "is it on screen" rule).</summary>
        public static void Step(World world, float dt, Func<Vector2, bool> visible)
        {
            if (!DigWorldUtils.TryGetRun(world, out _, out var run) || run.Ended) return;
            var e = Ensure(world);
            var c = world.GetComponent<DigClarityComponent>(e);
            bool blocked = DigFlowSystem.BlocksGameplay(world);
            bool shift = DigShiftSystem.TryGetLevel(world, out _, out var level);

            if (!blocked)
            {
                ScanCallouts(world, ref c, visible);
                AgeCallouts(world, ref c, dt);
                AgePopups(world, dt);
            }

            // BANK ticker (shift only).
            var target = DigCritterSystem.FindTarget(world);
            if (shift && target.Exists)
            {
                int bank = DigReasonsRules.BankValue(world.GetComponent<DigPlayerComponent>(target.Entity).Gold, level.Level);
                if (float.IsNaN(c.ShownBank)) { c.ShownBank = bank; c.LastBank = bank; }
                if (bank > c.LastBank) c.BankGlow = 0.7f;
                c.LastBank = bank;
                c.ShownBank = DigClarityRules.TickToward(c.ShownBank, bank, dt);
                c.BankGlow = Math.Max(0f, c.BankGlow - dt);
            }
            // Lift panel count-up.
            if (shift && level.PanelOpen)
            {
                if (!c.PanelWasOpen) c.PanelOpenFor = 0f;
                c.PanelOpenFor += dt;
                c.PanelWasOpen = true;
            }
            else c.PanelWasOpen = false;
            world.AddComponent(e, c);
        }

        /// <summary>The run's clarity entity (made on first use; in a shift it shares the shift's seen-callout set).</summary>
        public static Entity Ensure(World world)
        {
            foreach (var e in world.Query<DigClarityComponent>()) return e;
            var seen = DigShiftSystem.TryGetLevel(world, out _, out var level) && level.Shift != null
                ? (level.Shift.SeenCallouts ??= new HashSet<string>())
                : DigDive.TryGet(world, out _, out var dive) && dive.State != null // DIVE: once per dive, not per segment
                    ? (dive.State.SeenCallouts ??= new HashSet<string>())
                    : new HashSet<string>();
            var entity = world.CreateEntity();
            world.AddComponent(entity, new DigClarityComponent { Seen = seen, Queue = new List<DigCalloutEntry>(), ShownBank = float.NaN });
            return entity;
        }

        public static bool TryGet(World world, out DigClarityComponent clarity)
        {
            foreach (var e in world.Query<DigClarityComponent>()) { clarity = world.GetComponent<DigClarityComponent>(e); return true; }
            clarity = default;
            return false;
        }

        /// <summary>The callout on screen now (the head of the queue), if any.</summary>
        public static bool TryActiveCallout(World world, out DigCalloutEntry entry)
        {
            entry = default;
            if (!TryGet(world, out var c) || c.Queue == null || c.Queue.Count == 0) return false;
            entry = c.Queue[0];
            return true;
        }

        /// <summary>Inside the 1280x720 frame with a margin (no camera = world and frame are the same).</summary>
        public static bool OnScreen(World world, Vector2 worldPoint)
        {
            var s = CameraSystem.WorldToScreen(world, worldPoint);
            return s.X >= 40f && s.X <= 1240f && s.Y >= 60f && s.Y <= 660f;
        }

        // ---------------- callouts ----------------

        private static void ScanCallouts(World world, ref DigClarityComponent c, Func<Vector2, bool> visible)
        {
            // Close enough to make out in the dark too: enemies near the lamp, pockets (they glint) a bit farther.
            var player = DigCritterSystem.FindTarget(world);
            bool Near(Vector2 at, float range) => !player.Exists || Vector2.Distance(at, player.Center) <= range;
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent, ColliderComponent>())
            {
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                if (enemy.Health <= 0f || !(DigClarityRules.IsCritter(enemy.Kind) || enemy.Kind == DigEnemyKind.NestHeart)) continue;
                // A sleeping mimic is a gold vein as far as anyone can tell: it is named when it shows its teeth.
                if (enemy.Kind == DigEnemyKind.Mimic && !(world.TryGetComponent<DigMimicComponent>(e, out var m) && m.Awake)) continue;
                // A mole resting in the rock cannot be seen; digging, its churned dirt can.
                if (world.TryGetComponent<DigMoleComponent>(e, out var mole) && mole.State == DigMoleState.Buried) continue;
                var at = Center(world, e);
                if (!visible(at) || !Near(at, DigClarityRules.CalloutEnemyRange)) continue;
                Offer(ref c, DigClarityRules.Key(enemy.Kind), e.Id, at, 0);
            }
            foreach (var e in world.Query<DigOrePocketComponent>())
            {
                var p = world.GetComponent<DigOrePocketComponent>(e);
                if (p.MinedOut || !visible(p.Center) || !Near(p.Center, DigClarityRules.CalloutPocketRange)) continue;
                Offer(ref c, DigClarityRules.Key(p.Kind), e.Id, p.Center, DigClarityRules.ValueLeft(p));
            }
        }

        private static void Offer(ref DigClarityComponent c, string key, int targetId, Vector2 at, int value)
        {
            if (c.Seen.Contains(key) || !DigClarityRules.TryGet(key, out var callout)) return;
            foreach (var q in c.Queue) if (q.Key == key) return;
            if (c.Queue.Count >= DigClarityRules.CalloutQueue) return; // crowded: it is offered again next time it is on screen
            c.Seen.Add(key);
            c.Queue.Add(new DigCalloutEntry { Key = key, TargetId = targetId, At = at, Name = callout.Name, Job = callout.JobFor(value), Color = callout.Color });
            Console.WriteLine($"[dig-clarity] callout {callout.Name}: {callout.JobFor(value)}");
        }

        private static void AgeCallouts(World world, ref DigClarityComponent c, float dt)
        {
            // A waiting callout whose enemy died or left before its turn is dropped and un-seen (named next time).
            for (int i = c.Queue.Count - 1; i >= 1; i--)
            {
                if (TargetAlive(world, c.Queue[i].TargetId)) continue;
                c.Seen.Remove(c.Queue[i].Key);
                c.Queue.RemoveAt(i);
            }
            if (c.Queue.Count == 0) return;
            // The one showing: if its enemy is gone, wind it down (half a second left).
            if (!TargetAlive(world, c.Queue[0].TargetId))
            {
                var dead = c.Queue[0];
                dead.Age = Math.Max(dead.Age, DigClarityRules.CalloutTime - 0.5f);
                c.Queue[0] = dead;
            }
            var head = c.Queue[0];
            head.Age += dt;
            // Follow the thing it names while it lives.
            foreach (var e in world.Query<PositionComponent>())
            {
                if (e.Id != head.TargetId) continue;
                if (world.TryGetComponent<DigOrePocketComponent>(e, out var p))
                {
                    head.At = p.Center;
                    if (DigClarityRules.TryGet(head.Key, out var callout)) head.Job = callout.JobFor(DigClarityRules.ValueLeft(p)); // the recount, live
                }
                else if (world.HasComponent<ColliderComponent>(e)) head.At = Center(world, e);
                break;
            }
            if (head.Age >= DigClarityRules.CalloutTime) c.Queue.RemoveAt(0);
            else c.Queue[0] = head;
        }

        private static bool TargetAlive(World world, int id)
        {
            foreach (var e in world.Query<PositionComponent>())
            {
                if (e.Id != id) continue;
                return !world.TryGetComponent<DigEnemyComponent>(e, out var enemy) || enemy.Health > 0f;
            }
            foreach (var e in world.Query<DigOrePocketComponent>()) if (e.Id == id) return true;
            return false;
        }

        private static Vector2 Center(World world, Entity e)
        {
            var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
            return new Vector2(b.Center.X, b.Center.Y);
        }

        // ---------------- popups ----------------

        /// <summary>A "+N" over a pickup (merged into a fresh one of the same ore close by). Amount 0 = nothing.</summary>
        public static void Popup(World world, Vector2 at, int amount, DigPopupKind kind)
        {
            if (amount == 0) return;
            foreach (var e in world.Query<DigPopupComponent>())
            {
                var p = world.GetComponent<DigPopupComponent>(e);
                if (p.Kind != kind || p.Age > DigClarityRules.PopupMergeTime || Vector2.Distance(p.At, at) > DigClarityRules.PopupMergeRange) continue;
                p.Amount += amount;
                p.Age = Math.Min(p.Age, 0.1f);
                world.AddComponent(e, p);
                return;
            }
            var popup = world.CreateEntity();
            world.AddComponent(popup, new DigPopupComponent { At = at, Amount = amount, Kind = kind });
        }

        public static DigPopupKind PopupKind(DigImpactMaterial material) => material switch
        {
            DigImpactMaterial.Gem => DigPopupKind.Gem,
            DigImpactMaterial.Crystal => DigPopupKind.Crystal,
            DigImpactMaterial.Iron => DigPopupKind.Iron,
            _ => DigPopupKind.Gold,
        };

        private static void AgePopups(World world, float dt)
        {
            List<Entity> done = null;
            foreach (var e in world.Query<DigPopupComponent>().ToList())
            {
                var p = world.GetComponent<DigPopupComponent>(e);
                p.Age += dt;
                if (p.Age >= DigClarityRules.PopupLife) (done ??= new List<Entity>()).Add(e);
                else world.AddComponent(e, p);
            }
            if (done != null) foreach (var e in done) world.RemoveEntity(e);
        }

        // ---------------- pocket hint ----------------

        /// <summary>The nearest pocket with ore left within <see cref="DigClarityRules.HintRange"/> of <paramref name="from"/>.</summary>
        public static bool TryPocketHint(World world, Vector2 from, out DigPocketHint hint)
        {
            hint = default;
            float best = DigClarityRules.HintRange;
            bool found = false;
            foreach (var e in world.Query<DigOrePocketComponent>())
            {
                var p = world.GetComponent<DigOrePocketComponent>(e);
                if (!DigClarityRules.WorthHinting(p)) continue;
                float d = Vector2.Distance(from, p.Center);
                if (d > best) continue;
                best = d;
                found = true;
                hint = new DigPocketHint { PocketId = e.Id, Center = p.Center, Kind = p.Kind, Value = DigClarityRules.ValueLeft(p), Distance = d };
            }
            return found;
        }

        /// <summary>Every pocket worth hinting within <paramref name="range"/> px of <paramref name="from"/>, nearest first
        /// (the scanner ping shows them all).</summary>
        public static List<DigPocketHint> PocketHints(World world, Vector2 from, float range)
        {
            var hints = new List<DigPocketHint>();
            if (range <= 0f) return hints;
            foreach (var e in world.Query<DigOrePocketComponent>())
            {
                var p = world.GetComponent<DigOrePocketComponent>(e);
                if (!DigClarityRules.WorthHinting(p)) continue;
                float d = Vector2.Distance(from, p.Center);
                if (d > range) continue;
                hints.Add(new DigPocketHint { PocketId = e.Id, Center = p.Center, Kind = p.Kind, Value = DigClarityRules.ValueLeft(p), Distance = d });
            }
            hints.Sort((x, y) => x.Distance.CompareTo(y.Distance));
            return hints;
        }

        // ---------------- tells ----------------

        /// <summary>
        /// 0..1: how close an enemy is to attacking (its rim heats up and a "!" shows at 1): a grub, tick or mimic about
        /// to hop at you, a spitter rearing, a fire bat flaring, a pilferer that has spotted your gold, a mole hollowing
        /// the ceiling, a worm that heard you, a clinging tick with you under it.
        /// </summary>
        public static float Telegraph(World world, Entity e, DigEnemyComponent enemy)
        {
            const float hopTell = 0.35f;
            float Hop(float timer, bool grounded) => grounded && timer < hopTell ? 1f - Math.Max(0f, timer) / hopTell : 0f;
            switch (enemy.Kind)
            {
                case DigEnemyKind.Grub when world.TryGetComponent<DigGrubComponent>(e, out var g):
                    return g.Awake ? Math.Max(0.25f, Hop(g.HopTimer, g.Grounded)) : 0f;
                case DigEnemyKind.Tick when world.TryGetComponent<DigTickComponent>(e, out var t):
                {
                    if (t.Dropped) return Hop(t.HopTimer, t.Grounded);
                    var target = DigCritterSystem.FindTarget(world);
                    if (!target.Exists) return 0f;
                    var c = Center(world, e);
                    float dx = MathF.Abs(target.Center.X - c.X), dy = target.Center.Y - c.Y;
                    return dy > 0f && dy < DigReasonsRules.TickDropDepth && dx < 34f ? Math.Clamp(1f - (dx - DigReasonsRules.TickDropRange) / 24f, 0.3f, 1f) : 0f;
                }
                case DigEnemyKind.Mimic when world.TryGetComponent<DigMimicComponent>(e, out var m):
                    return m.Awake ? Math.Max(0.3f, Hop(m.HopTimer, m.Grounded)) : 0f;
                case DigEnemyKind.Spitter when world.TryGetComponent<DigSpitterComponent>(e, out var s):
                    return s.Windup > 0f ? 1f : s.ShotTimer < 0.5f ? 0.3f : 0f;
                case DigEnemyKind.FireBat when world.TryGetComponent<DigFireBatComponent>(e, out var b):
                    return b.State == DigFireBatState.Windup ? 1f : b.State == DigFireBatState.Dive ? 0.8f : b.State == DigFireBatState.Stalk ? 0.25f : 0f;
                case DigEnemyKind.Thief when world.TryGetComponent<DigThiefComponent>(e, out var th):
                    return th.State == DigThiefState.Chase ? 1f : 0f;
                case DigEnemyKind.Mole when world.TryGetComponent<DigMoleComponent>(e, out var mo):
                    return mo.State == DigMoleState.Hollowing ? Math.Clamp(0.4f + mo.DigTimer * 0.4f, 0.4f, 1f)
                        : mo.State == DigMoleState.Exposed && mo.Grounded ? 0.3f : 0f;
                case DigEnemyKind.Worm when world.TryGetComponent<DigWormComponent>(e, out var w):
                    return w.Interest > 0f ? Math.Clamp(w.Interest / 3f, 0.3f, 1f) : 0f;
                default:
                    return 0f;
            }
        }
    }
}
