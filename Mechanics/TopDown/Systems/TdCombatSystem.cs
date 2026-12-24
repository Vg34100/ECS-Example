using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>
    /// Hits: the sword arc (enemies, grass and bushes, switches, enemy shots), contact damage, enemy shots, blast
    /// reactions (cracked stone, knockback, stuns) and the hook's touches. Damage goes through the shared
    /// StatsSystem (i-frames via InvulnerabilitySystem); shields use the shared FrontGuard rule.
    /// </summary>
    public class TdCombatSystem
    {
        private readonly StatsSystem _stats;

        public TdCombatSystem(StatsSystem stats) { _stats = stats; }

        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            var player = TdQuery.Player(world);
            if (session == null || player == null) return;
            if (TdQuery.Frozen(world, session)) return;
            var pc = world.GetComponent<TdPlayerComponent>(player);
            Vector2 center = TdQuery.Center(world, player);

            if (pc.Action == TdPlayerAction.Sword && pc.ActionTime >= 0.02f && pc.ActionTime <= TdTuning.SwordSeconds - 0.04f)
                SwordHits(world, session, player, pc, center);

            Blasts(world, session);
            Shots(world, session, player, deltaTime);
            Contact(world, session, player, pc);
        }

        // ------------------------------------------------------------------ sword

        /// <summary>Is <paramref name="point"/> inside the swing arc around <paramref name="center"/>?</summary>
        public static bool InArc(Vector2 center, Vector2 facing, Vector2 point, float reach, float halfArc)
        {
            Vector2 d = point - center;
            float length = d.Length();
            if (length > reach) return false;
            if (length < 6f) return true;
            float dot = Vector2.Dot(d / length, Vector2.Normalize(facing));
            return dot >= MathF.Cos(halfArc);
        }

        private static Vector2 ClosestPoint(Rectangle r, Vector2 p) => new Vector2(Math.Clamp(p.X, r.Left, r.Right), Math.Clamp(p.Y, r.Top, r.Bottom));

        private void SwordHits(World world, TdSession session, Entity player, TdPlayerComponent pc, Vector2 center)
        {
            // Enemies
            foreach (var e in world.Query<TdEnemyComponent, StatsComponent>().ToList())
            {
                if (session.SwordHits.Contains(e.Id)) continue;
                var enemy = world.GetComponent<TdEnemyComponent>(e);
                if (enemy.Dying) continue;
                if (world.TryGetComponent<SurfaceCycleComponent>(e, out var cycle) && !cycle.CanBeHit) continue;
                var bounds = TdQuery.Bounds(world, e);
                if (!InArc(center, pc.Facing, ClosestPoint(bounds, center), TdTuning.SwordReach, TdTuning.SwordHalfArc)) continue;
                session.SwordHits.Add(e.Id);
                Vector2 enemyCenter = bounds.Center.ToVector2();
                Vector2 hitDir = enemyCenter - center;
                if (hitDir.LengthSquared() < 0.01f) hitDir = pc.Facing;
                hitDir.Normalize();
                if (IsSwordProof(world, e, enemy, hitDir, out string reason))
                {
                    Clink(world, session, player, enemyCenter, hitDir, reason);
                    continue;
                }
                HitEnemy(world, session, e, TdTuning.SwordDamage, hitDir, TdTuning.SwordKnockback);
            }

            // Tiles: grass, bushes, switches along the arc.
            for (float a = -TdTuning.SwordHalfArc; a <= TdTuning.SwordHalfArc + 0.01f; a += TdTuning.SwordHalfArc / 3f)
            {
                float baseAngle = MathF.Atan2(pc.Facing.Y, pc.Facing.X) + a;
                foreach (float r in new[] { 9f, 17f })
                {
                    var p = center + new Vector2(MathF.Cos(baseAngle), MathF.Sin(baseAngle)) * r;
                    var tile = TdSession.TileAt(p);
                    if (!session.SwordTiles.Add(tile)) continue;
                    char c = session.Tile(tile);
                    if (TdTiles.IsCuttable(c))
                    {
                        TdRules.Cut(session, tile);
                        session.Cuts++;
                        var tc = TdSession.TileCenter(tile);
                        TdSounds.Play(TdSounds.Cut, 0.7f);
                        TdActions.Burst(world, tc, TdFxKind.Leaf, c == TdTiles.Grass ? new Color(120, 200, 90) : new Color(70, 150, 60), 6, 55f, 0.45f, 2f);
                        if (c == TdTiles.BushStairs) { TdSounds.Play(TdSounds.Secret); session.ShowToast("A HIDDEN STAIRWAY!"); TdSaveStore.Save(session.Save); }
                        else TdPickupSystem.RollDrop(world, session, tc, TdTuning.GrassGlint, 0.02f, TdTuning.GrassHeart, session.Save.HasSeeds ? 0.05f : 0f);
                        TdRoomSystem.RefreshNavigation(world, session);
                    }
                    else if (c == TdTiles.Switch && TdRules.HitSwitch(session, tile)) OnSwitch(world, session, tile);
                }
            }

            // Enemy shots in reach are knocked out of the air.
            foreach (var s in world.Query<TdShotComponent, PositionComponent>().ToList())
            {
                var p = world.GetComponent<PositionComponent>(s).Value;
                if (!InArc(center, pc.Facing, p, TdTuning.SwordReach + 3f, TdTuning.SwordHalfArc)) continue;
                TdActions.Burst(world, p, TdFxKind.Spark, new Color(255, 250, 200), 5, 60f);
                TdSounds.Play(TdSounds.Clink, 0.5f);
                world.RemoveEntity(s);
            }
        }

        private static bool IsSwordProof(World world, Entity e, TdEnemyComponent enemy, Vector2 hitDir, out string reason)
        {
            reason = null;
            if (Pitches.TdWarden.SwordProof(world, e, out reason)) return true;
            if (enemy.BombOnly) { reason = "bomb"; return true; }
            if (enemy.Kind == TdEnemyKind.MireMoth && world.TryGetComponent<TdBossComponent>(e, out var moth) && moth.State != TdBossState.Grounded) { reason = "high"; return true; }
            if (enemy.Kind == TdEnemyKind.BrambleBeetle && world.TryGetComponent<TdBossComponent>(e, out var beetle) && beetle.State == TdBossState.Stunned) return false;
            if (enemy.Kind == TdEnemyKind.Grindback && world.TryGetComponent<TdBossComponent>(e, out var grind))
            {
                // A millstone: no sword (and no stone swing) gets through until it is flipped on its back.
                if (grind.State == TdBossState.Stunned) return false;
                reason = "millstone";
                return true;
            }
            if (world.TryGetComponent<FrontGuardComponent>(e, out var guard) && !world.HasComponent<ActionLockComponent>(e) && FrontGuard.Blocks(guard, hitDir))
            {
                if (Gimmicks.TdGimmickSystem.IsStone(world))
                {
                    // HEFT prototype: a stone swing breaks through the shield and staggers it.
                    world.AddComponent(e, new ActionLockComponent(Gimmicks.TdGimmickInfo.StoneGuardBreakStun));
                    TdActions.FloatText(world, TdQuery.Center(world, e) + new Vector2(0, -10), "GUARD BROKEN", new Color(220, 220, 230));
                    return false;
                }
                reason = "shield";
                return true;
            }
            return false;
        }

        private static void Clink(World world, TdSession session, Entity player, Vector2 at, Vector2 hitDir, string reason)
        {
            TdSounds.Play(TdSounds.Clink);
            TdActions.Burst(world, at - hitDir * 6f, TdFxKind.Spark, new Color(255, 255, 230), 5, 70f, 0.25f);
            world.AddComponent(player, new KnockbackComponent(-hitDir * 110f, decay: 12f));
            if (session.ToastTime <= 0f)
            {
                if (reason == "bomb") session.ShowToast("THE SWORD PASSES THROUGH. TRY A BLAST.", 1.6f);
                else if (reason == "high") session.ShowToast("OUT OF REACH. PULL IT DOWN.", 1.6f);
                else if (reason == "millstone") session.ShowToast("SOLID STONE. STAND YOUR GROUND WHEN IT RAMS.", 1.8f);
                else if (reason != null && reason.StartsWith("!")) session.ShowToast(reason.Substring(1), 1.8f);
            }
        }

        /// <summary>Damages an enemy with the full hit feedback. Returns true if it took damage.</summary>
        public bool HitEnemy(World world, TdSession session, Entity e, float damage, Vector2 hitDir, float knockback)
        {
            float dealt = _stats.ApplyDamage(world, e, damage);
            if (dealt <= 0f) return false;
            var enemy = world.GetComponent<TdEnemyComponent>(e);
            InvulnerabilitySystem.Grant(world, e, enemy.Boss ? TdTuning.BossHurtInvulnerable : TdTuning.EnemyHurtInvulnerable);
            enemy.Flash = 0.14f;
            world.AddComponent(e, enemy);
            bool boss = enemy.Boss;
            if (!boss)
            {
                world.AddComponent(e, new KnockbackComponent(hitDir * knockback, decay: 9f));
                world.AddComponent(e, new ActionLockComponent(TdTuning.EnemyStunAfterHit));
            }
            var stats = world.GetComponent<StatsComponent>(e);
            Vector2 at = TdQuery.Center(world, e);
            TdActions.Burst(world, at, TdFxKind.Spark, new Color(255, 245, 210), 5, 80f, 0.25f);
            TdSounds.Play(stats.Health <= 0 ? TdSounds.Kill : TdSounds.Hit, 0.9f, stats.Health <= 0 ? 0f : 0.1f);
            HitStop.Trigger(world, stats.Health <= 0 ? TdTuning.HitStopKill : TdTuning.HitStopSword, 0.03f);
            if (boss || stats.Health <= 0) CameraShakeSystem.TriggerShake(world, boss ? 0.3f : 0.2f);
            return true;
        }

        public static void OnSwitch(World world, TdSession session, Point tile)
        {
            TdSounds.Play(TdSounds.Shutter);
            TdSounds.Play(TdSounds.Secret, 0.7f);
            TdActions.Burst(world, TdSession.TileCenter(tile), TdFxKind.Spark, new Color(120, 200, 255), 8, 70f);
            CameraShakeSystem.TriggerShake(world, 0.2f);
            session.ShowToast("A SHUTTER OPENED.");
            TdRoomSystem.RefreshNavigation(world, session);
            TdSaveStore.Save(session.Save);
        }

        // ------------------------------------------------------------------ blasts

        private void Blasts(World world, TdSession session)
        {
            foreach (var e in world.Query<BombBlastComponent>().ToList())
            {
                var blast = world.GetComponent<BombBlastComponent>(e);
                if (!blast.Fresh) continue;
                TdSounds.Play(TdSounds.Blast);
                CameraShakeSystem.TriggerShake(world, 0.45f);
                HitStop.Trigger(world, 0.05f, 0.1f);
                TdActions.Ring(world, blast.Center, new Color(255, 200, 120), blast.Radius, 0.35f);
                TdActions.Burst(world, blast.Center, TdFxKind.Puff, new Color(120, 110, 100), 12, 90f, 0.6f, 4f);
                TdActions.Burst(world, blast.Center, TdFxKind.Spark, new Color(255, 190, 90), 10, 120f, 0.35f);
                var opened = TdRules.Blast(session, blast.Center, blast.Radius);
                // Round 2: a blast also flips switches in its reach (switches the sword cannot get to).
                foreach (var sw in TdRules.SwitchesInReach(session, blast.Center, blast.Radius))
                    if (TdRules.HitSwitch(session, sw)) OnSwitch(world, session, sw);
                if (opened.Count > 0)
                {
                    foreach (var p in opened) TdActions.Burst(world, TdSession.TileCenter(p), TdFxKind.Puff, new Color(150, 140, 130), 6, 60f, 0.5f, 4f);
                    TdSounds.Play(TdSounds.Secret);
                    TdRoomSystem.RefreshNavigation(world, session);
                    TdSaveStore.Save(session.Save);
                }
                // The shared BombSystem already dealt the damage: add the push and the stuns.
                foreach (var target in world.Query<TdEnemyComponent, PositionComponent>().ToList())
                {
                    Vector2 c = TdQuery.Center(world, target);
                    Vector2 d = c - blast.Center;
                    if (d.Length() > blast.Radius + 6f) continue;
                    if (d.LengthSquared() < 0.01f) d = Vector2.UnitY;
                    d.Normalize();
                    var enemy = world.GetComponent<TdEnemyComponent>(target);
                    enemy.Flash = 0.16f;
                    world.AddComponent(target, enemy);
                    if (!enemy.Boss) world.AddComponent(target, new KnockbackComponent(d * 200f, decay: 8f));
                    TdBossSystem.OnBlast(world, target);
                }
            }
        }

        /// <summary>BombSystem filter: the moth in flight and burrowers underground ignore blasts.</summary>
        public static bool BlastCanDamage(World world, Entity bomb, Entity target)
        {
            if (world.TryGetComponent<TdBossComponent>(target, out var boss) && world.TryGetComponent<TdEnemyComponent>(target, out var enemy)
                && enemy.Kind == TdEnemyKind.MireMoth && boss.State != TdBossState.Grounded) return false;
            if (world.TryGetComponent<TdEnemyComponent>(target, out var e) && e.Dying) return false;
            return true;
        }

        // ------------------------------------------------------------------ shots and contact

        private static void Shots(World world, TdSession session, Entity player, float deltaTime)
        {
            var playerBounds = TdQuery.Bounds(world, player);
            playerBounds.Inflate(-1, -1);
            foreach (var s in world.Query<TdShotComponent, PositionComponent, VelocityComponent>().ToList())
            {
                var pos = world.GetComponent<PositionComponent>(s);
                var vel = world.GetComponent<VelocityComponent>(s);
                var proj = world.GetComponent<ProjectileComponent>(s);
                var look = world.GetComponent<TdShotComponent>(s);
                pos.Value += vel.Value * deltaTime;
                proj.TimeAlive += deltaTime;
                char c = session.Tile(TdSession.TileAt(pos.Value));
                bool gone = proj.TimeAlive >= proj.Lifetime || TdTiles.BlocksFlyer(c) || !session.ActiveRect.Contains(pos.Value);
                if (!gone && proj.Owner == ProjectileComponent.ProjectileOwner.Enemy && Overlaps(playerBounds, pos.Value, look.Radius))
                {
                    TdActions.HurtPlayer(world, session, (int)MathF.Max(1f, proj.Damage), pos.Value - vel.Value * 0.05f);
                    gone = true;
                }
                if (gone)
                {
                    TdActions.Burst(world, pos.Value, TdFxKind.Spark, look.Color, 3, 40f, 0.2f);
                    world.RemoveEntity(s);
                    continue;
                }
                world.AddComponent(s, pos);
                world.AddComponent(s, proj);
            }
        }

        private static bool Overlaps(Rectangle r, Vector2 p, float radius)
        {
            var closest = ClosestPoint(r, p);
            return Vector2.DistanceSquared(closest, p) <= radius * radius;
        }

        private static void Contact(World world, TdSession session, Entity player, TdPlayerComponent pc)
        {
            if (pc.Action == TdPlayerAction.HookPull || pc.Action == TdPlayerAction.Falling) return;
            var pb = TdQuery.Bounds(world, player);
            pb.Inflate(-1, -1);
            foreach (var e in world.Query<TdEnemyComponent, PositionComponent>().ToList())
            {
                var enemy = world.GetComponent<TdEnemyComponent>(e);
                if (enemy.Dying || enemy.ContactDamage <= 0) continue;
                if (world.TryGetComponent<SurfaceCycleComponent>(e, out var cycle) && cycle.Phase != SurfacePhase.Exposed) continue;
                if (world.HasComponent<ActionLockComponent>(e) && !enemy.Boss) continue; // stunned enemies are harmless
                if (enemy.Boss && world.TryGetComponent<TdBossComponent>(e, out var boss) && (boss.State == TdBossState.Stunned || boss.State == TdBossState.Grounded || boss.State == TdBossState.Dead || boss.State == TdBossState.Intro)) continue;
                var eb = TdQuery.Bounds(world, e);
                eb.Inflate(-1, -1);
                if (!eb.Intersects(pb)) continue;
                TdActions.HurtPlayer(world, session, enemy.ContactDamage, eb.Center.ToVector2());
                break;
            }
        }

        // ------------------------------------------------------------------ hook

        /// <summary>The hook head touches an enemy (stun / pull the moth down) or a pickup (carry it back). True if it hit something.</summary>
        public static bool HookTouch(World world, TdSession session, ref TdPlayerComponent pc)
        {
            var head = pc.HookHead;
            foreach (var e in world.Query<TdEnemyComponent, PositionComponent>().ToList())
            {
                var enemy = world.GetComponent<TdEnemyComponent>(e);
                if (enemy.Dying) continue;
                if (world.TryGetComponent<SurfaceCycleComponent>(e, out var cycle) && !cycle.CanBeHit) continue;
                var b = TdQuery.Bounds(world, e);
                b.Inflate(3, 3);
                if (!b.Contains(head)) continue;
                TdSounds.Play(TdSounds.HookHit);
                TdActions.Burst(world, head, TdFxKind.Spark, new Color(200, 255, 160), 6, 60f);
                if (!TdBossSystem.OnHook(world, e))
                {
                    world.AddComponent(e, new ActionLockComponent(TdTuning.HookStun));
                    enemy.Flash = 0.15f;
                    world.AddComponent(e, enemy);
                    TdActions.FloatText(world, b.Center.ToVector2() + new Vector2(0, -8), "STUNNED", new Color(200, 255, 160));
                }
                pc.HookedEnemyId = e.Id;
                return true;
            }
            foreach (var p in world.Query<TdPickupComponent, PositionComponent>().ToList())
            {
                var pos = world.GetComponent<PositionComponent>(p).Value;
                if (Vector2.DistanceSquared(pos, head) > 64f) continue;
                var pickup = world.GetComponent<TdPickupComponent>(p);
                pickup.Hooked = true;
                world.AddComponent(p, pickup);
                pc.HookedPickupId = p.Id;
                return true;
            }
            return false;
        }
    }
}
