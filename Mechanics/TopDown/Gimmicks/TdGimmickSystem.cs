using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Binding.Components;
using ECS_Base.Mechanics.Binding.Data;
using ECS_Base.Mechanics.BodyWeight.Components;
using ECS_Base.Mechanics.BodyWeight.Data;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PositionSwap.Components;
using ECS_Base.Mechanics.PositionSwap.Data;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Gimmicks
{
    /// <summary>A vine bolt in flight (BIND): same flight as a swap bolt, ties to what it reaches.</summary>
    public struct TdVineBoltComponent
    {
        public Vector2 Position, Direction;
        public float Traveled, Range, Speed;
    }

    /// <summary>An enemy being dragged along a vine (stunned, no clipping), optionally slamming into a partner.</summary>
    public struct TdPullComponent
    {
        public Vector2 TargetCenter;
        public Vector2 Anchor;
        public float Speed;
        public int SlamPartner;
    }

    /// <summary>
    /// The three gimmick prototypes on top of the hero: SWAP (swap bolts, trading places), HEFT (FEATHER / STONE),
    /// BIND (vine bolts, pulls, bridges), plus what all of them share: props, plates and gates, pushing crates.
    /// Runs right after the hero's own system (it adjusts the hero's velocity before the bodies move).
    /// </summary>
    public class TdGimmickSystem
    {
        private readonly TdCombatSystem _combat;

        public TdGimmickSystem(TdCombatSystem combat) { _combat = combat; }

        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            var player = TdQuery.Player(world);
            if (session == null || player == null || session.Grid == null) return;
            var gim = session.Gim;
            var input = session.Input;
            if (input.DevGimmickPressed && session.Screen == TdScreen.Play) { Cycle(world, session); gim.DevOverride = true; }
            if (input.NextToolPressed && session.Screen == TdScreen.Play && TdRules.NextTool(session.Save))
            {
                gim.DevOverride = false;
                session.ShowToast($"TOOL: {TdGimmickInfo.ToolName(TdGimmickInfo.FromTool(session.Save.EquippedTool))}", 1.4f);
                TdSounds.Play(TdSounds.Text);
            }
            SyncTool(world, session);
            if (TdQuery.Frozen(world, session)) return;

            gim.Cooldown = Math.Max(0f, gim.Cooldown - deltaTime);
            for (int i = gim.Flashes.Count - 1; i >= 0; i--)
            {
                var f = gim.Flashes[i]; f.Age += deltaTime; gim.Flashes[i] = f;
                if (f.Age >= f.Life) gim.Flashes.RemoveAt(i);
            }
            TdProps.Update(world, session, deltaTime);

            var pc = world.GetComponent<TdPlayerComponent>(player);
            var velocity = world.GetComponent<VelocityComponent>(player);
            Vector2 center = TdQuery.Center(world, player);

            UpdateHeft(world, session, player, ref pc, ref velocity, center, deltaTime);
            Push(world, session, player, pc, center, deltaTime);
            if (pc.Action == TdPlayerAction.Free && input.GimmickPressed && gim.Cooldown <= 0f)
            {
                switch (gim.Active)
                {
                    case TdGimmick.Swap: FireSwap(world, session, player, pc, center); break;
                    case TdGimmick.Heft: ToggleHeft(world, session, player, center); break;
                    case TdGimmick.Bind: FireVine(world, session, player, pc, center); break;
                }
            }
            UpdateSwapBolts(world, session, player, deltaTime);
            UpdateVineBolts(world, session, player, deltaTime);
            UpdatePulls(world, session, deltaTime);
            if (gim.Pending.IsSet)
            {
                gim.PendingTime += deltaTime;
                if (gim.PendingTime > TdGimmickInfo.BindPendingSeconds || !EndExists(world, gim.Pending)) gim.Pending = default;
            }
            TdPlates.Update(world, session);

            world.AddComponent(player, velocity);
        }

        /// <summary>
        /// Outside the gimmick labs, the TOOL button uses the equipped dungeon tool from the save (round 3). The labs keep
        /// whatever the scenario turned on, and F5 (dev) overrides until NEXT TOOL is pressed.
        /// </summary>
        public static void SyncTool(World world, TdSession session)
        {
            if (session.Area == null || session.Area.Prototype || session.Gim.DevOverride) return;
            var want = TdGimmickInfo.FromTool(session.Save.EquippedTool);
            if (want != session.Gimmick) Activate(world, session, want);
        }

        /// <summary>Dev key F5: none -> SWAP -> HEFT -> BIND -> none.</summary>
        public static void Cycle(World world, TdSession session)
        {
            var next = session.Gimmick switch { TdGimmick.None => TdGimmick.Swap, TdGimmick.Swap => TdGimmick.Heft, TdGimmick.Heft => TdGimmick.Bind, _ => TdGimmick.None };
            Activate(world, session, next);
            session.ShowToast(next == TdGimmick.None ? "GIMMICK OFF" : $"GIMMICK: {TdGimmickInfo.Name(next)}  [{TdControls.Prompt(TdControls.Gimmick)}]", 1.6f);
        }

        public static void Activate(World world, TdSession session, TdGimmick gimmick)
        {
            session.Gimmick = gimmick;
            session.Gim.Pending = default;
            var player = TdQuery.Player(world);
            if (player == null) return;
            if (gimmick == TdGimmick.Heft) { if (!world.HasComponent<WeightStateComponent>(player)) world.AddComponent(player, new WeightStateComponent()); }
            else world.RemoveComponent<WeightStateComponent>(player);
            session.HeroWadesWater = false;
        }

        // ------------------------------------------------------------------ SWAP

        private static void FireSwap(World world, TdSession session, Entity player, TdPlayerComponent pc, Vector2 center)
        {
            if (world.Query<SwapBoltComponent>().Any()) return;
            var e = world.CreateEntity();
            world.AddComponent(e, new SwapBoltComponent(player.Id, center, Vector2.Normalize(pc.Facing), TdGimmickInfo.SwapSpeed, TdGimmickInfo.SwapRange));
            world.AddComponent(e, new TdRoomEntityComponent { Room = session.Room });
            session.Gim.Cooldown = TdGimmickInfo.SwapCooldown;
            TdSounds.Play(TdSounds.Hook, 0.7f, 0.3f);
        }

        private void UpdateSwapBolts(World world, TdSession session, Entity player, float deltaTime)
        {
            foreach (var e in world.Query<SwapBoltComponent>().ToList())
            {
                var bolt = world.GetComponent<SwapBoltComponent>(e);
                float step = bolt.Speed * deltaTime;
                int sub = PositionSwapRules.SubSteps(step);
                bool done = false;
                for (int i = 0; i < sub && !done; i++)
                {
                    bolt.Position += bolt.Direction * (step / sub);
                    bolt.Traveled += step / sub;
                    var hit = Probe(world, session, bolt.Position, player);
                    switch (hit.Kind)
                    {
                        case TdBindEnd.Kinds.Enemy:
                        case TdBindEnd.Kinds.Prop:
                            done = true;
                            if (!SwapWith(world, session, player, hit)) Fizzle(world, bolt.Position, "IT WON'T BUDGE.", session);
                            break;
                        case TdBindEnd.Kinds.Post:
                            done = true;
                            Fizzle(world, bolt.Position, null, session);
                            break;
                        case TdBindEnd.Kinds.Hero: // used here for "solid"
                            done = true;
                            Fizzle(world, bolt.Position, null, session);
                            break;
                    }
                    if (bolt.Traveled >= bolt.Range) { done = true; Fizzle(world, bolt.Position, null, session); }
                }
                if (done) world.RemoveEntity(e);
                else world.AddComponent(e, bolt);
            }
        }

        /// <summary>Trades the hero's place with an enemy or a prop. False when the swap does not fit.</summary>
        public static bool SwapWith(World world, TdSession session, Entity player, TdBindEnd target)
        {
            var heroBox = TdQuery.Bounds(world, player);
            Vector2 heroCenter = heroBox.Center.ToVector2();
            if (target.Kind == TdBindEnd.Kinds.Prop)
            {
                var prop = EntityLookup.Find(world, target.EntityId);
                if (prop == null) return false;
                var heroTile = TdSession.TileAt(heroCenter);
                char under = session.Tile(heroTile);
                if (!TdProps.CanHold(under) || under == TdTiles.Pit) return false;
                var propTile = world.GetComponent<TdPropComponent>(prop).Tile;
                char landing = TdProps.Under(session, propTile);
                if (TdTiles.BlocksPlayer(landing) || landing == TdTiles.Pit) return false;
                TdProps.MoveTo(world, session, prop, heroTile, 0f);
                PlaceHero(world, player, TdSession.TileCenter(propTile));
            }
            else
            {
                var enemy = EntityLookup.Find(world, target.EntityId);
                if (enemy == null || !world.HasComponent<SwappableComponent>(enemy)) return false;
                var enemyBox = TdQuery.Bounds(world, enemy);
                var kind = world.GetComponent<TdBodyComponent>(enemy).Kind;
                bool ok = PositionSwapRules.TrySwap(heroBox, enemyBox,
                    r => BoxFits(session, r, TdBodyKind.Player), r => BoxFits(session, r, kind), out var heroAt, out var enemyAt);
                if (!ok) return false;
                var pos = world.GetComponent<PositionComponent>(enemy); pos.Value = enemyAt.ToVector2(); world.AddComponent(enemy, pos);
                world.AddComponent(enemy, new ActionLockComponent(world.GetComponent<SwappableComponent>(enemy).DazeSeconds));
                var en = world.GetComponent<TdEnemyComponent>(enemy); en.Flash = 0.15f; world.AddComponent(enemy, en);
                TdActions.FloatText(world, enemyAt.ToVector2() + new Vector2(4, -8), "DAZED", new Color(220, 200, 255));
                PlaceHero(world, player, heroAt.ToVector2() + new Vector2(TdTuning.PlayerBox / 2f));
            }
            var newCenter = TdQuery.Center(world, player);
            TdActions.Burst(world, heroCenter, TdFxKind.Sparkle, new Color(200, 170, 255), 10, 50f, 0.45f);
            TdActions.Burst(world, newCenter, TdFxKind.Sparkle, new Color(200, 170, 255), 10, 50f, 0.45f);
            session.Gim.Flashes.Add(new TdVineFlash { A = heroCenter, B = newCenter, Life = 0.25f });
            TdSounds.Play(TdSounds.Secret, 0.6f, 0.4f);
            TdRoomSystem.RefreshNavigation(world, session);
            return true;
        }

        private static void PlaceHero(World world, Entity player, Vector2 center)
        {
            var pos = world.GetComponent<PositionComponent>(player);
            pos.Value = new Vector2(MathF.Round(center.X - TdTuning.PlayerBox / 2f), MathF.Round(center.Y - TdTuning.PlayerBox / 2f));
            world.AddComponent(player, pos);
            var body = world.GetComponent<TdBodyComponent>(player); body.Remainder = Vector2.Zero; world.AddComponent(player, body);
        }

        /// <summary>A box fits when none of its corners is solid for that body kind (walkers and the hero also refuse pits).</summary>
        public static bool BoxFits(TdSession session, Rectangle r, TdBodyKind kind)
        {
            var grid = new TdSolidGrid(session, kind);
            foreach (var p in new[] { new Point(r.Left, r.Top), new Point(r.Right - 1, r.Top), new Point(r.Left, r.Bottom - 1), new Point(r.Right - 1, r.Bottom - 1) })
            {
                if (grid.IsSolid(p.X, p.Y)) return false;
                if (kind != TdBodyKind.Flyer && session.Tile(p.X / TdTiles.Size, p.Y / TdTiles.Size) == TdTiles.Pit) return false;
            }
            return true;
        }

        private static void Fizzle(World world, Vector2 at, string toast, TdSession session)
        {
            TdActions.Burst(world, at, TdFxKind.Spark, new Color(200, 180, 255), 4, 40f, 0.25f);
            TdSounds.Play(TdSounds.Clink, 0.4f);
            if (toast != null) session.ShowToast(toast, 1.2f);
        }

        /// <summary>
        /// What a bolt touches at <paramref name="point"/>: an enemy, a prop, a post, or something solid (returned as
        /// Kind = Hero, meaning "stop here"); None when it flies on (floor, water, pits).
        /// </summary>
        public static TdBindEnd Probe(World world, TdSession session, Vector2 point, Entity player)
        {
            foreach (var e in world.Query<TdEnemyComponent, PositionComponent>())
            {
                var en = world.GetComponent<TdEnemyComponent>(e);
                if (en.Dying) continue;
                if (world.TryGetComponent<SurfaceCycleComponent>(e, out var cycle) && !cycle.CanBeHit) continue;
                var b = TdQuery.Bounds(world, e);
                b.Inflate(2, 2);
                if (b.Contains(point)) return new TdBindEnd { Kind = TdBindEnd.Kinds.Enemy, EntityId = e.Id };
            }
            var tile = TdSession.TileAt(point);
            char c = session.Tile(tile);
            if (TdTiles.IsProp(c))
            {
                var prop = TdProps.At(world, tile);
                if (prop != null) return new TdBindEnd { Kind = TdBindEnd.Kinds.Prop, EntityId = prop.Id, Tile = tile };
            }
            if (c == TdTiles.Post) return new TdBindEnd { Kind = TdBindEnd.Kinds.Post, Tile = tile };
            if (TdTiles.StopsHook(c)) return new TdBindEnd { Kind = TdBindEnd.Kinds.Hero, Tile = tile };
            return default;
        }

        // ------------------------------------------------------------------ HEFT

        public static bool IsStone(World world)
        {
            var p = TdQuery.Player(world);
            return p != null && world.TryGetComponent<WeightStateComponent>(p, out var w) && w.Heavy;
        }

        private static void ToggleHeft(World world, TdSession session, Entity player, Vector2 center)
        {
            if (!world.TryGetComponent<WeightStateComponent>(player, out var state)) return;
            if (state.Heavy && InWater(world, session, player))
            {
                session.ShowToast("TOO DEEP TO FLOAT UP HERE.", 1.2f);
                TdSounds.Play(TdSounds.Deny);
                return;
            }
            if (!WeightRules.TryToggle(ref state, TdGimmickInfo.HeftCooldown)) return;
            world.AddComponent(player, state);
            session.HeroWadesWater = state.Heavy;
            TdActions.Ring(world, center, state.Heavy ? new Color(170, 170, 180) : new Color(230, 250, 255), 14f, 0.3f);
            TdActions.Burst(world, center, state.Heavy ? TdFxKind.Dust : TdFxKind.Leaf, state.Heavy ? new Color(150, 145, 140) : new Color(240, 250, 255), 6, 40f, 0.4f);
            TdSounds.Play(state.Heavy ? TdSounds.Smash : TdSounds.Dash, 0.6f, state.Heavy ? -0.3f : 0.4f);
            if (state.Heavy) CameraShakeSystem.TriggerShake(world, 0.12f);
            TdActions.FloatText(world, center + new Vector2(0, -14), state.Heavy ? "STONE" : "FEATHER", state.Heavy ? new Color(200, 200, 210) : new Color(230, 250, 255));
        }

        private static bool InWater(World world, TdSession session, Entity player)
        {
            var box = TdQuery.Bounds(world, player);
            foreach (var p in new[] { new Point(box.Left, box.Top), new Point(box.Right - 1, box.Top), new Point(box.Left, box.Bottom - 1), new Point(box.Right - 1, box.Bottom - 1) })
                if (session.Tile(p.X / TdTiles.Size, p.Y / TdTiles.Size) == TdTiles.Water) return true;
            return false;
        }

        private static void UpdateHeft(World world, TdSession session, Entity player, ref TdPlayerComponent pc, ref VelocityComponent velocity, Vector2 center, float deltaTime)
        {
            var gim = session.Gim;
            if (!world.TryGetComponent<WeightStateComponent>(player, out var state))
            {
                session.HeroWadesWater = false;
                gim.Wind = Vector2.Zero;
                return;
            }
            WeightRules.Tick(ref state, deltaTime);
            world.AddComponent(player, state);
            var profile = WeightRules.Profile(state, TdGimmickInfo.Feather, TdGimmickInfo.Stone);
            session.HeroWadesWater = state.Heavy;
            gim.Wind = WeightRules.WindAt(session.Winds, center);
            if (pc.Action == TdPlayerAction.Free || pc.Action == TdPlayerAction.Sword)
            {
                velocity.Value *= profile.SpeedMultiplier;
                velocity.Value += WeightRules.Push(gim.Wind, profile);
            }
            if (state.Heavy) world.RemoveComponent<KnockbackComponent>(player);

            // Crumbling floor gives way under STONE.
            var tile = TdSession.TileAt(center);
            if (state.Heavy && session.Tile(tile) == TdTiles.Crumble && pc.Action == TdPlayerAction.Free)
            {
                gim.CrumbleTime += deltaTime;
                if ((int)(gim.CrumbleTime * 20) % 3 == 0) TdActions.Burst(world, TdSession.TileCenter(tile), TdFxKind.Dust, new Color(150, 130, 110), 1, 20f, 0.3f, 2f);
                if (gim.CrumbleTime >= TdGimmickInfo.CrumbleSeconds)
                {
                    session.SetTile(tile, TdTiles.Pit);
                    TdSounds.Play(TdSounds.Smash, 0.7f);
                    gim.CrumbleTime = 0f;
                    TdRoomSystem.RefreshNavigation(world, session);
                }
            }
            else gim.CrumbleTime = 0f;
        }

        /// <summary>FEATHER rides strong wind over pits (no fall while the wind holds you up).</summary>
        public static bool HeldUpByWind(World world, TdSession session)
        {
            var player = TdQuery.Player(world);
            if (player == null || !world.TryGetComponent<WeightStateComponent>(player, out var state) || state.Heavy) return false;
            return WeightRules.WindAt(session.Winds, TdQuery.Center(world, player)).Length() >= TdGimmickInfo.WindLiftForce;
        }

        // ------------------------------------------------------------------ pushing (crates: anyone; boulders: STONE)

        private static void Push(World world, TdSession session, Entity player, TdPlayerComponent pc, Vector2 center, float deltaTime)
        {
            var gim = session.Gim;
            var move = session.Input.Move;
            if (pc.Action != TdPlayerAction.Free || move.LengthSquared() < 0.5f) { gim.PushTime = 0f; return; }
            var dir = TdQuery.FacingStep(move);
            if (MathF.Abs(move.X) > 0.3f && MathF.Abs(move.Y) > 0.3f) { gim.PushTime = 0f; return; } // straight pushes only
            var tile = TdSession.TileAt(center + dir.ToVector2() * 9f);
            char c = session.Tile(tile);
            if (!TdTiles.IsProp(c)) { gim.PushTime = 0f; return; }
            var prop = TdProps.At(world, tile);
            if (prop == null) return;
            var kind = world.GetComponent<TdPropComponent>(prop).Kind;
            if (kind == TdPropKind.Totem) return;
            if (kind == TdPropKind.Boulder && !IsStone(world))
            {
                if (gim.PushTime == 0f && session.ToastTime <= 0f && session.Gimmick == TdGimmick.Heft) session.ShowToast("TOO HEAVY. TRY STONE.", 1.2f);
                gim.PushTime = 0.0001f;
                return;
            }
            if (gim.PushTile != tile) { gim.PushTile = tile; gim.PushTime = 0f; }
            gim.PushTime += deltaTime;
            if (gim.PushTime < TdGimmickInfo.PushSeconds) return;
            gim.PushTime = 0f;
            if (TdProps.Slide(world, session, prop, dir, 1) > 0) TdSounds.Play(TdSounds.Smash, 0.35f, 0.3f);
        }

        // ------------------------------------------------------------------ BIND

        private static void FireVine(World world, TdSession session, Entity player, TdPlayerComponent pc, Vector2 center)
        {
            if (world.Query<TdVineBoltComponent>().Any()) return;
            var e = world.CreateEntity();
            world.AddComponent(e, new TdVineBoltComponent { Position = center, Direction = Vector2.Normalize(pc.Facing), Range = TdGimmickInfo.BindRange, Speed = TdGimmickInfo.BindSpeed });
            world.AddComponent(e, new TdRoomEntityComponent { Room = session.Room });
            session.Gim.Cooldown = TdGimmickInfo.BindCooldown;
            TdSounds.Play(TdSounds.Hook, 0.8f, -0.1f);
        }

        private void UpdateVineBolts(World world, TdSession session, Entity player, float deltaTime)
        {
            foreach (var e in world.Query<TdVineBoltComponent>().ToList())
            {
                var bolt = world.GetComponent<TdVineBoltComponent>(e);
                float step = bolt.Speed * deltaTime;
                int sub = PositionSwapRules.SubSteps(step);
                bool done = false;
                for (int i = 0; i < sub && !done; i++)
                {
                    bolt.Position += bolt.Direction * (step / sub);
                    bolt.Traveled += step / sub;
                    var hit = Probe(world, session, bolt.Position, player);
                    if (hit.IsSet && session.Gim.Pending.IsSet && Same(hit, session.Gim.Pending)) hit = default; // flies past its own first end
                    if (hit.Kind == TdBindEnd.Kinds.Hero) { done = true; Tie(world, session, player, default, bolt.Position); }
                    else if (hit.IsSet) { done = true; Tie(world, session, player, hit, bolt.Position); }
                    else if (bolt.Traveled >= bolt.Range) { done = true; Tie(world, session, player, default, bolt.Position); }
                }
                if (done) world.RemoveEntity(e);
                else world.AddComponent(e, bolt);
            }
        }

        /// <summary>A vine bolt landed: first end, second end (tie), or nothing (ties the pending end to the hero).</summary>
        private void Tie(World world, TdSession session, Entity player, TdBindEnd hit, Vector2 at)
        {
            var gim = session.Gim;
            if (!hit.IsSet)
            {
                if (!gim.Pending.IsSet) { Fizzle(world, at, null, session); return; }
                // A miss ties the first end to the hero only when that end outweighs the hero (a post, a boulder): you are
                // pulled to it. A light first end (an enemy, a crate) would be yanked into your face: the vine just drops.
                if (!MissTiesHero(MassOf(world, gim.Pending)))
                {
                    gim.Pending = default;
                    Fizzle(world, at, null, session);
                    return;
                }
                hit = new TdBindEnd { Kind = TdBindEnd.Kinds.Hero, EntityId = player.Id };
            }
            TdSounds.Play(TdSounds.HookHit, 0.8f);
            TdActions.Burst(world, at, TdFxKind.Leaf, new Color(110, 200, 90), 5, 40f, 0.35f);
            if (!gim.Pending.IsSet)
            {
                gim.Pending = hit;
                gim.PendingTime = 0f;
                return;
            }
            var a = gim.Pending;
            gim.Pending = default;
            if (Same(a, hit)) return;
            Resolve(world, session, player, a, hit);
        }

        /// <summary>Does a missed second throw tie the hero to this first end? Only when it is heavier than the hero.</summary>
        public static bool MissTiesHero(BindMass firstEnd) => BindRules.Resolve(BindMass.Medium, firstEnd) == BindOutcome.PullA;

        private static bool Same(TdBindEnd a, TdBindEnd b) => a.Kind == b.Kind && (a.Kind == TdBindEnd.Kinds.Post ? a.Tile == b.Tile : a.EntityId == b.EntityId);

        public static Vector2 EndPosition(World world, TdBindEnd end)
        {
            switch (end.Kind)
            {
                case TdBindEnd.Kinds.Post: return TdSession.TileCenter(end.Tile);
                case TdBindEnd.Kinds.Prop:
                {
                    var e = EntityLookup.Find(world, end.EntityId);
                    return e != null ? TdSession.TileCenter(world.GetComponent<TdPropComponent>(e).Tile) : Vector2.Zero;
                }
                default:
                {
                    var e = EntityLookup.Find(world, end.EntityId);
                    return e != null ? TdQuery.Center(world, e) : Vector2.Zero;
                }
            }
        }

        private static bool EndExists(World world, TdBindEnd end) => end.Kind == TdBindEnd.Kinds.Post || EntityLookup.Find(world, end.EntityId) != null;

        public static BindMass MassOf(World world, TdBindEnd end)
        {
            switch (end.Kind)
            {
                case TdBindEnd.Kinds.Post: return BindMass.Anchored;
                case TdBindEnd.Kinds.Hero: return BindMass.Medium;
                case TdBindEnd.Kinds.Prop:
                {
                    var e = EntityLookup.Find(world, end.EntityId);
                    return e != null ? world.GetComponent<BindableComponent>(e).Mass : BindMass.Light;
                }
                default:
                {
                    var e = EntityLookup.Find(world, end.EntityId);
                    return e != null && world.TryGetComponent<TdEnemyComponent>(e, out var en) && en.Boss ? BindMass.Anchored : BindMass.Light;
                }
            }
        }

        /// <summary>Ties two ends: the lighter one is pulled to the heavier, equals meet, two posts make a bridge.</summary>
        public void Resolve(World world, TdSession session, Entity player, TdBindEnd a, TdBindEnd b)
        {
            Vector2 pa = EndPosition(world, a), pb = EndPosition(world, b);
            var outcome = BindRules.Resolve(MassOf(world, a), MassOf(world, b));
            session.Gim.Flashes.Add(new TdVineFlash { A = pa, B = pb, Life = 0.45f });
            if (!LineClear(session, pa, pb, outcome == BindOutcome.Bridge))
            {
                session.ShowToast("SOMETHING IS IN THE WAY.", 1.2f);
                TdSounds.Play(TdSounds.Deny);
                return;
            }
            switch (outcome)
            {
                case BindOutcome.Bridge: LayBridge(world, session, a, b, pa, pb); break;
                case BindOutcome.PullA: Pull(world, session, player, a, pa, pb, 0); break;
                case BindOutcome.PullB: Pull(world, session, player, b, pb, pa, 0); break;
                case BindOutcome.Meet:
                {
                    var mid = (pa + pb) / 2f;
                    bool slam = a.Kind == TdBindEnd.Kinds.Enemy && b.Kind == TdBindEnd.Kinds.Enemy;
                    Pull(world, session, player, a, pa, mid, slam ? b.EntityId : 0, gap: 6f);
                    Pull(world, session, player, b, pb, mid, slam ? a.EntityId : 0, gap: 6f);
                    break;
                }
            }
        }

        /// <summary>Nothing solid between the two ends (pits and water are fine; a bridge needs a straight line).</summary>
        private static bool LineClear(TdSession session, Vector2 a, Vector2 b, bool bridge)
        {
            var ta = TdSession.TileAt(a); var tb = TdSession.TileAt(b);
            if (bridge && ta.X != tb.X && ta.Y != tb.Y) return false;
            float length = Vector2.Distance(a, b);
            int steps = Math.Max(1, (int)(length / 4f));
            for (int i = 1; i < steps; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)steps);
                var t = TdSession.TileAt(p);
                if (t == ta || t == tb) continue;
                char c = session.Tile(t);
                if (TdTiles.StopsHook(c) && !TdTiles.IsProp(c)) return false;
            }
            return true;
        }

        private static void LayBridge(World world, TdSession session, TdBindEnd a, TdBindEnd b, Vector2 pa, Vector2 pb)
        {
            ClearBridge(session);
            var bridge = new TdVineBridge { A = pa, B = pb };
            var ta = TdSession.TileAt(pa); var tb = TdSession.TileAt(pb);
            var step = new Point(Math.Sign(tb.X - ta.X), Math.Sign(tb.Y - ta.Y));
            // Two tiles wide (the line and the row below / column right), so you can step on beside the posts.
            var side = step.X != 0 ? new Point(0, 1) : new Point(1, 0);
            for (var t = new Point(ta.X + step.X, ta.Y + step.Y); t != tb; t = new Point(t.X + step.X, t.Y + step.Y))
                foreach (var u in new[] { t, new Point(t.X + side.X, t.Y + side.Y) })
                {
                    char c = session.Tile(u);
                    if (c != TdTiles.Pit && c != TdTiles.Water) continue;
                    bridge.Under[u] = c;
                    session.SetTile(u, TdTiles.VineBridge);
                }
            session.Gim.Bridge = bridge;
            TdSounds.Play(TdSounds.Secret, 0.6f, 0.2f);
            session.ShowToast("A VINE BRIDGE.", 1.2f);
            TdRoomSystem.RefreshNavigation(world, session);
        }

        public static void ClearBridge(TdSession session)
        {
            var old = session.Gim.Bridge;
            if (old == null) return;
            foreach (var kv in old.Under) if (session.Tile(kv.Key) == TdTiles.VineBridge) session.SetTile(kv.Key, kv.Value);
            session.Gim.Bridge = null;
        }

        /// <summary>Moves one end toward <paramref name="to"/>, stopping <paramref name="gap"/> short.</summary>
        private void Pull(World world, TdSession session, Entity player, TdBindEnd mover, Vector2 from, Vector2 to, int slamPartner, float gap = 15f)
        {
            var d = to - from;
            if (d.LengthSquared() < 1f) return;
            var dir = Vector2.Normalize(d);
            var dest = to - dir * gap;
            switch (mover.Kind)
            {
                case TdBindEnd.Kinds.Hero:
                {
                    var pc = world.GetComponent<TdPlayerComponent>(player);
                    pc.Action = TdPlayerAction.HookPull;
                    pc.ActionTime = 0f;
                    pc.HookDirection = dir;
                    pc.HookPullTarget = dest;
                    pc.HookHead = to;
                    world.AddComponent(player, pc);
                    break;
                }
                case TdBindEnd.Kinds.Enemy:
                {
                    var e = EntityLookup.Find(world, mover.EntityId);
                    if (e == null) return;
                    world.AddComponent(e, new TdPullComponent { TargetCenter = dest, Anchor = to, Speed = TdGimmickInfo.PullSpeed, SlamPartner = slamPartner });
                    world.AddComponent(e, new ActionLockComponent(TdGimmickInfo.YankStun));
                    if (world.TryGetComponent<FrontGuardComponent>(e, out var guard))
                    {
                        guard.Facing = dir; // yanked from behind: its shield now faces away from where it came from
                        world.AddComponent(e, guard);
                    }
                    TdActions.FloatText(world, from + new Vector2(0, -10), "TIED", new Color(160, 230, 120));
                    break;
                }
                case TdBindEnd.Kinds.Prop:
                {
                    var e = EntityLookup.Find(world, mover.EntityId);
                    if (e == null) return;
                    var tile = world.GetComponent<TdPropComponent>(e).Tile;
                    var axis = MathF.Abs(d.X) >= MathF.Abs(d.Y) ? new Point(Math.Sign(d.X), 0) : new Point(0, Math.Sign(d.Y));
                    var anchorTile = TdSession.TileAt(to);
                    int span = Math.Abs(axis.X != 0 ? anchorTile.X - tile.X : anchorTile.Y - tile.Y) - 1;
                    if (span > 0) TdProps.Slide(world, session, e, axis, span);
                    break;
                }
            }
        }

        private void UpdatePulls(World world, TdSession session, float deltaTime)
        {
            foreach (var e in world.Query<TdPullComponent, PositionComponent>().ToList())
            {
                var pull = world.GetComponent<TdPullComponent>(e);
                var center = TdQuery.Center(world, e);
                var to = pull.TargetCenter - center;
                float dist = to.Length();
                float step = pull.Speed * deltaTime;
                var pos = world.GetComponent<PositionComponent>(e);
                if (dist > step)
                {
                    pos.Value += to / dist * step;
                    world.AddComponent(e, pos);
                    world.AddComponent(e, new ActionLockComponent(0.3f));
                    continue;
                }
                pos.Value += to;
                world.AddComponent(e, pos);
                world.RemoveComponent<TdPullComponent>(e);
                if (!world.TryGetComponent<TdEnemyComponent>(e, out var enemy) || enemy.Dying) continue;
                var body = world.GetComponent<TdBodyComponent>(e);
                if (body.Kind == TdBodyKind.Walker && session.Tile(TdSession.TileAt(pull.TargetCenter)) == TdTiles.Pit && !enemy.Boss)
                {
                    // Dragged over a pit: it falls.
                    TdActions.FloatText(world, pull.TargetCenter + new Vector2(0, -10), "FELL", new Color(200, 200, 200));
                    var stats = world.GetComponent<StatsComponent>(e);
                    _combat.HitEnemy(world, session, e, stats.Health + 1f, Vector2.UnitY, 0f);
                    continue;
                }
                if (pull.SlamPartner != 0)
                {
                    CameraShakeSystem.TriggerShake(world, 0.25f);
                    _combat.HitEnemy(world, session, e, TdGimmickInfo.SlamDamage, Vector2.Normalize(pull.TargetCenter - pull.Anchor + new Vector2(0.01f, 0f)), 60f);
                    world.AddComponent(e, new ActionLockComponent(TdGimmickInfo.SlamStun));
                    TdActions.FloatText(world, pull.Anchor + new Vector2(0, -12), "SLAM", new Color(255, 220, 140));
                }
            }
        }
    }
}
