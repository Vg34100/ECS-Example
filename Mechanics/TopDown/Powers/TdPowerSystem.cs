using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.BodyScale.Components;
using ECS_Base.Mechanics.BodyScale.Data;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Imprint.Components;
using ECS_Base.Mechanics.Imprint.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Gimmicks;
using ECS_Base.Mechanics.TopDown.Systems;
using ECS_Base.Mechanics.WorldPhase.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Powers
{
    /// <summary>
    /// The three world-scale power prototypes on top of the hero (round 3): TWO VALES (flip the area at rift stones),
    /// SHRINK (small at burrows, grow where there is room), IMPRINT (copy a creature's trait, use it on the world).
    /// Runs right after the gimmick (tool) system, before the bodies move.
    /// </summary>
    public class TdPowerSystem
    {
        private readonly TdCombatSystem _combat;

        public TdPowerSystem(TdCombatSystem combat) { _combat = combat; }

        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            var player = TdQuery.Player(world);
            if (session == null || player == null || session.Grid == null) return;
            var pow = session.Pow;
            var input = session.Input;
            if (input.DevPowerPressed && session.Screen == TdScreen.Play) Cycle(world, session);
            if (TdQuery.Frozen(world, session)) return;

            pow.Cooldown = Math.Max(0f, pow.Cooldown - deltaTime);
            pow.FlipFlash = Math.Max(0f, pow.FlipFlash - deltaTime);
            for (int i = pow.Flashes.Count - 1; i >= 0; i--)
            {
                var f = pow.Flashes[i]; f.Age += deltaTime; pow.Flashes[i] = f;
                if (f.Age >= f.Life) pow.Flashes.RemoveAt(i);
            }
            if (pow.Active == TdPower.None) return;

            var pc = world.GetComponent<TdPlayerComponent>(player);
            var velocity = world.GetComponent<VelocityComponent>(player);
            Vector2 center = TdQuery.Center(world, player);

            if (world.TryGetComponent<BodyScaleComponent>(player, out var scale))
            {
                ScaleRules.Tick(ref scale, deltaTime);
                world.AddComponent(player, scale);
                if (scale.Small && (pc.Action == TdPlayerAction.Free)) velocity.Value *= TdPowerInfo.SmallSpeed;
            }
            if (pow.Active == TdPower.Imprint) UpdateImprint(world, session, player, center, deltaTime);

            if (pc.Action == TdPlayerAction.Free && input.PowerPressed && pow.Cooldown <= 0f)
            {
                switch (pow.Active)
                {
                    case TdPower.TwoVales: TryFlip(world, session, player, center); break;
                    case TdPower.Shrink: ToggleSize(world, session, player, center); break;
                    case TdPower.Imprint: TakeOrUse(world, session, player, ref pc, ref velocity, center); break;
                }
            }
            world.AddComponent(player, pc);
            world.AddComponent(player, velocity);
        }

        /// <summary>Dev key F6: none -> TWO VALES -> SHRINK -> IMPRINT -> none.</summary>
        public static void Cycle(World world, TdSession session)
        {
            var next = session.Pow.Active switch { TdPower.None => TdPower.TwoVales, TdPower.TwoVales => TdPower.Shrink, TdPower.Shrink => TdPower.Imprint, _ => TdPower.None };
            Activate(world, session, next);
            session.ShowToast(next == TdPower.None ? "POWER OFF" : $"POWER: {TdPowerInfo.Name(next)}  [{TdControls.Prompt(TdControls.Power)}]", 1.6f);
        }

        public static void Activate(World world, TdSession session, TdPower power)
        {
            var player = TdQuery.Player(world);
            if (player != null && session.HeroSmall) SetSmall(world, session, player, false, force: true);
            if (session.Pow.Withered) TdPowerRules.Flip(session);
            session.Pow.Active = power;
            session.Pow.ShellTime = 0f;
            if (player == null) return;
            if (power == TdPower.Shrink) { if (!world.HasComponent<BodyScaleComponent>(player)) world.AddComponent(player, new BodyScaleComponent()); }
            else world.RemoveComponent<BodyScaleComponent>(player);
            if (power == TdPower.Imprint) { if (!world.HasComponent<ImprintCarrierComponent>(player)) world.AddComponent(player, new ImprintCarrierComponent()); }
            else world.RemoveComponent<ImprintCarrierComponent>(player);
        }

        // ------------------------------------------------------------------ TWO VALES

        private static void TryFlip(World world, TdSession session, Entity player, Vector2 center)
        {
            var pow = session.Pow;
            if (!PhaseFlipRules.NearAnchor(center, pow.Rifts, TdPowerInfo.RiftReach))
            {
                session.ShowToast("ONLY AT A RIFT STONE.", 1.2f);
                TdSounds.Play(TdSounds.Deny);
                return;
            }
            if (!TdPowerRules.HeroFitsAfterFlip(session, TdQuery.Bounds(world, player)))
            {
                session.ShowToast("SOMETHING STANDS HERE IN THE OTHER VALE.", 1.4f);
                TdSounds.Play(TdSounds.Deny);
                return;
            }
            TdPowerRules.Flip(session);
            pow.Cooldown = TdPowerInfo.FlipCooldown;
            if (!session.IsOpen) TdRoomSystem.RespawnEnemies(world, session);
            TdRoomSystem.RefreshNavigation(world, session);
            TdActions.Ring(world, center, pow.Withered ? new Color(200, 160, 110) : new Color(140, 230, 120), 40f, 0.5f);
            TdActions.FloatText(world, center + new Vector2(0, -14), pow.Withered ? "WITHERED" : "WAKING", pow.Withered ? new Color(230, 190, 140) : new Color(170, 240, 150));
            TdSounds.Play(TdSounds.Secret, 0.8f, pow.Withered ? -0.4f : 0.3f);
            CameraShakeSystem.TriggerShake(world, 0.15f);
        }

        // ------------------------------------------------------------------ SHRINK

        private static void ToggleSize(World world, TdSession session, Entity player, Vector2 center)
        {
            if (!session.HeroSmall)
            {
                if (!NearTile(session, center, TdTiles.Burrow, TdPowerInfo.BurrowReach))
                {
                    session.ShowToast("ONLY AT A BURROW.", 1.2f);
                    TdSounds.Play(TdSounds.Deny);
                    return;
                }
                SetSmall(world, session, player, true);
            }
            else if (!SetSmall(world, session, player, false))
            {
                session.ShowToast("NO ROOM TO GROW HERE.", 1.2f);
                TdSounds.Play(TdSounds.Deny);
            }
        }

        /// <summary>Shrinks or grows the hero (box, speed, enemies' notice). False when there is no room to grow.</summary>
        public static bool SetSmall(World world, TdSession session, Entity player, bool small, bool force = false)
        {
            var box = TdQuery.Bounds(world, player);
            Rectangle next;
            if (small) next = ScaleRules.Resize(box, new Point(TdPowerInfo.SmallBox, TdPowerInfo.SmallBox));
            else
            {
                session.HeroSmall = false; // test the big body's rules
                bool ok = ScaleRules.TryGrow(box, new Point(TdTuning.PlayerBox, TdTuning.PlayerBox), r => TdGimmickSystem.BoxFits(session, r, TdBodyKind.Player), out next);
                if (!ok && !force) { session.HeroSmall = true; return false; }
                if (!ok) next = ScaleRules.Resize(box, new Point(TdTuning.PlayerBox, TdTuning.PlayerBox));
            }
            if (world.TryGetComponent<BodyScaleComponent>(player, out var state)) { state.Small = small; state.SinceChange = 0f; state.Cooldown = TdPowerInfo.ShrinkCooldown; world.AddComponent(player, state); }
            session.HeroSmall = small;
            var collider = world.GetComponent<ColliderComponent>(player);
            collider.Bounds = new Rectangle(0, 0, next.Width, next.Height);
            world.AddComponent(player, collider);
            var pos = world.GetComponent<PositionComponent>(player);
            pos.Value = new Vector2(next.X, next.Y);
            world.AddComponent(player, pos);
            var body = world.GetComponent<TdBodyComponent>(player); body.Remainder = Vector2.Zero; world.AddComponent(player, body);
            // Small, nothing notices you: enemies lose you as a target.
            if (small) world.RemoveComponent<TargetableComponent>(player);
            else if (!world.HasComponent<TargetableComponent>(player)) world.AddComponent(player, new TargetableComponent());
            var c = next.Center.ToVector2();
            if (!force)
            {
                TdActions.Burst(world, c, TdFxKind.Leaf, small ? new Color(170, 140, 100) : new Color(230, 240, 200), 8, 40f, 0.4f, 2f);
                TdActions.FloatText(world, c + new Vector2(0, -12), small ? "SMALL" : "GROWN", new Color(240, 230, 190));
                TdSounds.Play(TdSounds.Dash, 0.6f, small ? 0.6f : -0.3f);
            }
            TdRoomSystem.RefreshNavigation(world, session);
            return true;
        }

        private static bool NearTile(TdSession session, Vector2 at, char tile, float reach)
        {
            var c0 = TdSession.TileAt(at);
            for (int y = c0.Y - 1; y <= c0.Y + 1; y++)
                for (int x = c0.X - 1; x <= c0.X + 1; x++)
                    if (session.Tile(x, y) == tile && Vector2.Distance(TdSession.TileCenter(new Point(x, y)), at) <= reach) return true;
            return false;
        }

        // ------------------------------------------------------------------ IMPRINT

        private void UpdateImprint(World world, TdSession session, Entity player, Vector2 center, float dt)
        {
            var pow = session.Pow;
            if (world.TryGetComponent<ImprintCarrierComponent>(player, out var carrier)) { ImprintRules.Tick(ref carrier, dt); world.AddComponent(player, carrier); }
            // Creatures with a trait carry it as a source; a beaten one leaves its trait behind for a few seconds.
            foreach (var e in world.Query<TdEnemyComponent>().ToList())
            {
                var en = world.GetComponent<TdEnemyComponent>(e);
                string trait = TdPowerInfo.TraitOf(en.Kind);
                if (trait == null) continue;
                if (!world.HasComponent<ImprintSourceComponent>(e)) world.AddComponent(e, new ImprintSourceComponent(trait));
                if (en.Dying && pow.Orbed.Add(e.Id))
                {
                    var orb = world.CreateEntity();
                    var at = TdQuery.Center(world, e);
                    world.AddComponent(orb, new PositionComponent(at.X, at.Y));
                    world.AddComponent(orb, new ImprintSourceComponent(trait));
                    world.AddComponent(orb, new TdTraitOrbComponent { Trait = trait, Life = TdPowerInfo.OrbSeconds });
                    world.AddComponent(orb, new TdRoomEntityComponent { Room = session.Room });
                }
            }
            foreach (var orb in world.Query<TdTraitOrbComponent>().ToList())
            {
                var o = world.GetComponent<TdTraitOrbComponent>(orb);
                o.Life -= dt;
                if (o.Life <= 0f) world.RemoveEntity(orb); else world.AddComponent(orb, o);
            }
            // SHELL: a moment of armor; what you walk into is knocked back.
            if (pow.ShellTime > 0f)
            {
                pow.ShellTime -= dt;
                var me = TdQuery.Bounds(world, player); me.Inflate(3, 3);
                foreach (var e in world.Query<TdEnemyComponent, PositionComponent>().ToList())
                {
                    var en = world.GetComponent<TdEnemyComponent>(e);
                    if (en.Dying || en.Boss || world.HasComponent<ActionLockComponent>(e)) continue;
                    if (!me.Intersects(TdQuery.Bounds(world, e))) continue;
                    var dir = TdQuery.Center(world, e) - center;
                    if (dir.LengthSquared() < 0.01f) dir = Vector2.UnitY;
                    dir.Normalize();
                    _combat.HitEnemy(world, session, e, 1f, dir, 220f);
                    world.AddComponent(e, new ActionLockComponent(TdPowerInfo.ShellBashStun));
                    TdActions.FloatText(world, TdQuery.Center(world, e) + new Vector2(0, -10), "BASH", new Color(170, 210, 240));
                }
            }
        }

        private void TakeOrUse(World world, TdSession session, Entity player, ref TdPlayerComponent pc, ref VelocityComponent velocity, Vector2 center)
        {
            if (!world.TryGetComponent<ImprintCarrierComponent>(player, out var carrier)) return;
            // Touch first: a source in reach with a different trait is copied.
            var sources = new List<(Vector2 at, string trait)>();
            var ids = new List<Entity>();
            foreach (var e in world.Query<ImprintSourceComponent, PositionComponent>())
            {
                if (world.TryGetComponent<TdEnemyComponent>(e, out var en) && en.Dying) continue;
                sources.Add((world.HasComponent<TdTraitOrbComponent>(e) ? world.GetComponent<PositionComponent>(e).Value : TdQuery.Center(world, e), world.GetComponent<ImprintSourceComponent>(e).Trait));
                ids.Add(e);
            }
            int i = ImprintRules.Nearest(sources, center, TdPowerInfo.ImprintReach, carrier.Trait);
            if (i >= 0)
            {
                ImprintRules.Take(ref carrier, sources[i].trait);
                world.AddComponent(player, carrier);
                var src = ids[i];
                if (world.HasComponent<TdTraitOrbComponent>(src)) world.RemoveEntity(src);
                else world.AddComponent(src, new ActionLockComponent(TdPowerInfo.TakeDaze));
                session.Pow.Flashes.Add(new TdPowerFlash { A = sources[i].at, B = center, Life = 0.35f, Color = TraitColor(sources[i].trait) });
                TdActions.Burst(world, center, TdFxKind.Sparkle, TraitColor(sources[i].trait), 10, 50f, 0.45f);
                TdActions.FloatText(world, center + new Vector2(0, -14), sources[i].trait, TraitColor(sources[i].trait));
                TdSounds.Play(TdSounds.Secret, 0.6f, 0.5f);
                session.Pow.Cooldown = TdPowerInfo.UseCooldown;
                return;
            }
            if (!carrier.Has) { session.ShowToast("TOUCH A CREATURE TO COPY ITS TRAIT.", 1.4f); TdSounds.Play(TdSounds.Deny); return; }
            float cooldown = carrier.Trait == TdPowerInfo.Shell ? TdPowerInfo.ShellCooldown : TdPowerInfo.UseCooldown;
            if (!ImprintRules.TryUse(ref carrier, cooldown)) return;
            world.AddComponent(player, carrier);
            switch (carrier.Trait)
            {
                case TdPowerInfo.Hop: Hop(world, session, player, ref pc, ref velocity, center); break;
                case TdPowerInfo.Spark: Spark(world, session, player, pc, center); break;
                case TdPowerInfo.Shell:
                    session.Pow.ShellTime = TdPowerInfo.ShellSeconds;
                    InvulnerabilitySystem.Grant(world, player, TdPowerInfo.ShellSeconds);
                    TdActions.Ring(world, center, new Color(150, 190, 230), 16f, 0.3f);
                    TdSounds.Play(TdSounds.Clink, 0.8f, -0.3f);
                    break;
            }
        }

        public static Color TraitColor(string trait) => trait switch
        {
            TdPowerInfo.Hop => new Color(130, 220, 90),
            TdPowerInfo.Spark => new Color(255, 230, 120),
            TdPowerInfo.Shell => new Color(150, 190, 230),
            _ => Color.White,
        };

        /// <summary>HOP: a jump along the facing. FEATHER goes four tiles, STONE two (and lands hard: enemies around are stunned).</summary>
        private void Hop(World world, TdSession session, Entity player, ref TdPlayerComponent pc, ref VelocityComponent velocity, Vector2 center)
        {
            bool stone = TdGimmickSystem.IsStone(world);
            bool feather = world.HasComponent<BodyWeight.Components.WeightStateComponent>(player) && !stone;
            int tiles = stone ? TdPowerInfo.HopTilesStone : feather ? TdPowerInfo.HopTilesFeather : TdPowerInfo.HopTiles;
            var step = TdQuery.FacingStep(pc.Facing);
            var from = TdSession.TileAt(center);
            var land = TdPowerRules.HopLanding(session, from, step, tiles);
            if (land == null) { session.ShowToast("TOO FAR TO HOP.", 1.2f); TdSounds.Play(TdSounds.Deny); return; }
            var pos = world.GetComponent<PositionComponent>(player).Value;
            var box = TdQuery.Bounds(world, player);
            pc.Action = TdPlayerAction.Hop;
            pc.ActionTime = 0f;
            pc.HopFrom = pos;
            pc.HopTo = TdSession.TileCenter(land.Value) - new Vector2(box.Width / 2f, box.Height / 2f);
            velocity.Value = Vector2.Zero;
            TdSounds.Play(TdSounds.Dash, 0.7f, 0.3f);
            if (stone) _stoneLanding = (land.Value, TdTuning.HopSeconds);
        }

        private (Point tile, float timer)? _stoneLanding;

        /// <summary>STONE hop landing (checked each frame after the hop ends).</summary>
        public void LateUpdate(World world, TdSession session, float dt)
        {
            if (_stoneLanding == null) return;
            var (tile, timer) = _stoneLanding.Value;
            timer -= dt;
            if (timer > 0f) { _stoneLanding = (tile, timer); return; }
            _stoneLanding = null;
            var at = TdSession.TileCenter(tile);
            CameraShakeSystem.TriggerShake(world, 0.35f);
            TdSounds.Play(TdSounds.Smash, 0.9f, -0.2f);
            TdActions.Ring(world, at, new Color(190, 190, 200), TdPowerInfo.StoneLandRadius, 0.35f);
            TdActions.Burst(world, at, TdFxKind.Dust, new Color(160, 150, 140), 10, 60f, 0.4f, 3f);
            foreach (var e in world.Query<TdEnemyComponent, PositionComponent>().ToList())
            {
                var en = world.GetComponent<TdEnemyComponent>(e);
                if (en.Dying || Vector2.Distance(TdQuery.Center(world, e), at) > TdPowerInfo.StoneLandRadius) continue;
                var dir = TdQuery.Center(world, e) - at;
                if (dir.LengthSquared() < 0.01f) dir = Vector2.UnitX;
                _combat.HitEnemy(world, session, e, 1f, Vector2.Normalize(dir), 160f);
                if (!en.Boss) world.AddComponent(e, new ActionLockComponent(TdPowerInfo.StoneLandStun));
            }
        }

        /// <summary>SPARK: a bolt along the facing: lights the first brazier, burns the first creature.</summary>
        private void Spark(World world, TdSession session, Entity player, TdPlayerComponent pc, Vector2 center)
        {
            var dir = pc.Facing.LengthSquared() > 0.01f ? Vector2.Normalize(pc.Facing) : Vector2.UnitY;
            Vector2 end = center + dir * TdPowerInfo.SparkRange;
            for (float t = 6f; t <= TdPowerInfo.SparkRange; t += 3f)
            {
                var p = center + dir * t;
                var tile = TdSession.TileAt(p);
                char c = session.Tile(tile);
                Entity hit = null;
                foreach (var e in world.Query<TdEnemyComponent, PositionComponent>())
                {
                    if (world.GetComponent<TdEnemyComponent>(e).Dying) continue;
                    var b = TdQuery.Bounds(world, e); b.Inflate(2, 2);
                    if (b.Contains(p)) { hit = e; break; }
                }
                if (hit != null)
                {
                    end = p;
                    _combat.HitEnemy(world, session, hit, TdPowerInfo.SparkDamage, dir, 120f);
                    break;
                }
                if (c == TdTiles.Brazier)
                {
                    end = p;
                    TdPowerRules.LightBrazier(session, tile, out bool all);
                    TdActions.Burst(world, TdSession.TileCenter(tile), TdFxKind.Spark, new Color(255, 200, 90), 10, 50f, 0.5f);
                    TdSounds.Play(TdSounds.Secret, 0.6f, 0.6f);
                    if (all) { session.ShowToast("THE SHUTTERS OPEN.", 1.4f); TdSounds.Play(TdSounds.Shutter, 0.8f); TdRoomSystem.RefreshNavigation(world, session); }
                    break;
                }
                if (TdTiles.StopsHook(c)) { end = p; break; }
            }
            session.Pow.Flashes.Add(new TdPowerFlash { A = center, B = end, Life = 0.25f, Color = new Color(255, 230, 120) });
            TdActions.Burst(world, end, TdFxKind.Spark, new Color(255, 240, 160), 5, 40f, 0.3f);
            TdSounds.Play(TdSounds.Hook, 0.6f, 0.6f);
        }
    }

    /// <summary>Runs the power system's late step (after bodies move): STONE hop landings.</summary>
    public class TdPowerLateSystem
    {
        private readonly TdPowerSystem _powers;
        public TdPowerLateSystem(TdPowerSystem powers) { _powers = powers; }
        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            if (session == null || TdQuery.Frozen(world, session)) return;
            _powers.LateUpdate(world, session, deltaTime);
        }
    }
}
