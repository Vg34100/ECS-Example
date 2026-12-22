using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.AI.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>
    /// The two dungeon bosses.
    /// BRAMBLE BEETLE (Rootcellar): its horned front blocks the sword; it rears up (tell), charges in a line and stuns
    /// itself on the wall, open from every side. A blast seed under it flips it too. Two charges in a row below half health.
    /// MIRE MOTH (Mire Temple): flies out of reach, scatters spores and calls flitters; the VINE HOOK pulls it to the
    /// ground for a few seconds. Numbers in <see cref="TdBossTuning"/>.
    /// </summary>
    public class TdBossSystem
    {
        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            if (session == null) return;
            session.BossAlive = false;
            var player = TdQuery.Player(world);
            if (player == null) return;
            bool frozen = TdQuery.Frozen(world, session);
            foreach (var e in world.Query<TdBossComponent, TdEnemyComponent>().ToList())
            {
                var boss = world.GetComponent<TdBossComponent>(e);
                var enemy = world.GetComponent<TdEnemyComponent>(e);
                var stats = world.GetComponent<StatsComponent>(e);
                var recipe = TdEnemyRecipes.Get(enemy.Kind);
                session.BossAlive = boss.State != TdBossState.Dead;
                session.BossName = recipe.Name;
                session.BossHealthFraction = stats.MaxHealth > 0 ? Math.Max(0f, stats.Health / stats.MaxHealth) : 0f;
                if (frozen) continue;

                var velocity = world.GetComponent<VelocityComponent>(e);
                Vector2 center = TdQuery.Center(world, e);
                Vector2 target = TdQuery.Center(world, player);
                Vector2 toPlayer = target - center;
                if (toPlayer.LengthSquared() > 0.01f) toPlayer.Normalize(); else toPlayer = Vector2.UnitY;
                bool angry = stats.Health <= stats.MaxHealth / 2f;
                boss.Timer -= deltaTime;

                if (stats.IsDead && boss.State != TdBossState.Dead)
                {
                    boss.State = TdBossState.Dead;
                    boss.Timer = TdBossTuning.DeathSeconds;
                    velocity.Value = Vector2.Zero;
                    TdSounds.Play(TdSounds.Roar, 1f, -0.3f);
                    CameraShakeSystem.TriggerShake(world, 0.7f);
                    HitStop.Trigger(world, 0.2f, 0.5f);
                    foreach (var minion in world.Query<TdEnemyComponent>().ToList())
                        if (!world.GetComponent<TdEnemyComponent>(minion).Boss) world.RemoveEntity(minion);
                    foreach (var shot in world.Query<TdShotComponent>().ToList()) world.RemoveEntity(shot);
                }

                if (enemy.Kind == TdEnemyKind.BrambleBeetle) Beetle(world, session, e, ref boss, ref enemy, ref velocity, center, toPlayer, angry, deltaTime);
                else Moth(world, session, e, ref boss, ref enemy, ref velocity, center, target, toPlayer, angry, deltaTime);

                if (boss.State == TdBossState.Dead)
                {
                    velocity.Value = Vector2.Zero;
                    enemy.ContactDamage = 0;
                    if ((int)(boss.Timer * 10) != (int)((boss.Timer + deltaTime) * 10))
                    {
                        var r = WorldRandom.Get(world);
                        var at = center + new Vector2((float)r.NextDouble() * 24f - 12f, (float)r.NextDouble() * 20f - 10f);
                        TdActions.Burst(world, at, TdFxKind.Puff, new Color(240, 230, 210), 6, 60f, 0.4f, 3f);
                        TdSounds.Play(TdSounds.Blast, 0.4f, 0.3f);
                    }
                    if (boss.Timer <= 0f) { Defeat(world, session, e, center); continue; }
                }

                world.AddComponent(e, boss);
                world.AddComponent(e, enemy);
                world.AddComponent(e, velocity);
            }
        }

        // ------------------------------------------------------------------ BRAMBLE BEETLE

        private static void Beetle(World world, TdSession session, Entity e, ref TdBossComponent boss, ref TdEnemyComponent enemy, ref VelocityComponent velocity,
            Vector2 center, Vector2 toPlayer, bool angry, float dt)
        {
            var guard = world.GetComponent<FrontGuardComponent>(e);
            var body = world.GetComponent<TdBodyComponent>(e);
            enemy.ContactDamage = 2;
            switch (boss.State)
            {
                case TdBossState.Intro:
                    velocity.Value = Vector2.Zero;
                    guard.Facing = toPlayer;
                    enemy.ContactDamage = 0;
                    if (boss.Timer <= 0f) { boss.State = TdBossState.Roam; boss.Timer = TdBossTuning.BeetleRoam; TdSounds.Play(TdSounds.Roar); CameraShakeSystem.TriggerShake(world, 0.4f); }
                    break;
                case TdBossState.Roam:
                    guard.Facing = FrontGuardSystem.RotateToward(guard.Facing, toPlayer, 2.4f * dt);
                    velocity.Value = guard.Facing * (angry ? 34f : 26f);
                    if (boss.Timer <= 0f)
                    {
                        boss.State = TdBossState.Windup;
                        boss.Timer = angry ? TdBossTuning.BeetleWindupAngry : TdBossTuning.BeetleWindup;
                        boss.ChargesLeft = angry ? 2 : 1;
                    }
                    break;
                case TdBossState.Windup:
                    velocity.Value = Vector2.Zero;
                    guard.Facing = FrontGuardSystem.RotateToward(guard.Facing, toPlayer, 6f * dt);
                    if ((int)(boss.Timer * 12) % 2 == 0) TdActions.Burst(world, center + new Vector2(0, 9), TdFxKind.Dust, new Color(180, 160, 120), 1, 25f, 0.3f, 3f);
                    if (boss.Timer <= 0f)
                    {
                        boss.State = TdBossState.Charge;
                        boss.Direction = TdPlayerSystem.Snap8(guard.Facing);
                        guard.Facing = boss.Direction;
                        boss.Timer = 2.5f;
                        TdSounds.Play(TdSounds.Roar, 0.7f, 0.2f);
                    }
                    break;
                case TdBossState.Charge:
                    velocity.Value = boss.Direction * (angry ? TdBossTuning.BeetleChargeAngry : TdBossTuning.BeetleCharge);
                    if ((int)(boss.Timer * 30) % 2 == 0) TdActions.Burst(world, center + new Vector2(0, 9), TdFxKind.Dust, new Color(190, 170, 130), 1, 20f, 0.35f, 3f);
                    if (body.HitWallThisFrame || boss.Timer <= 0f)
                    {
                        CameraShakeSystem.TriggerShake(world, 0.55f);
                        TdSounds.Play(TdSounds.Smash);
                        TdActions.Burst(world, center + boss.Direction * 12f, TdFxKind.Puff, new Color(170, 150, 120), 10, 70f, 0.5f, 4f);
                        boss.ChargesLeft--;
                        if (boss.ChargesLeft > 0)
                        {
                            boss.State = TdBossState.Windup;
                            boss.Timer = 0.45f;
                        }
                        else
                        {
                            boss.State = TdBossState.Stunned;
                            boss.Timer = TdBossTuning.BeetleStun;
                        }
                        velocity.Value = Vector2.Zero;
                    }
                    break;
                case TdBossState.Stunned:
                    velocity.Value = Vector2.Zero;
                    enemy.ContactDamage = 0;
                    if (boss.Timer <= 0f) { boss.State = TdBossState.Roam; boss.Timer = TdBossTuning.BeetleRoam; }
                    break;
            }
            body.BounceOnWalls = false;
            world.AddComponent(e, guard);
            world.AddComponent(e, body);
        }

        // ------------------------------------------------------------------ MIRE MOTH

        private static void Moth(World world, TdSession session, Entity e, ref TdBossComponent boss, ref TdEnemyComponent enemy, ref VelocityComponent velocity,
            Vector2 center, Vector2 target, Vector2 toPlayer, bool angry, float dt)
        {
            var room = TdSession.RoomRect(session.Room);
            Vector2 roomCenter = room.Center.ToVector2();
            enemy.ContactDamage = 0;
            switch (boss.State)
            {
                case TdBossState.Intro:
                    velocity.Value = Vector2.Zero;
                    boss.Height = MathHelper.Lerp(boss.Height, TdBossTuning.MothHeight, 3f * dt);
                    if (boss.Timer <= 0f) { boss.State = TdBossState.Fly; boss.Timer = 99f; TdSounds.Play(TdSounds.Roar, 0.8f, 0.4f); }
                    break;
                case TdBossState.Fly:
                {
                    boss.Angle += dt * (angry ? 0.9f : 0.65f);
                    var goal = roomCenter + new Vector2(MathF.Cos(boss.Angle) * 90f, MathF.Sin(boss.Angle * 2f) * 34f) - new Vector2(0, 6);
                    Vector2 to = goal - center;
                    velocity.Value = to * 2.2f;
                    if (velocity.Value.Length() > 90f) velocity.Value = Vector2.Normalize(velocity.Value) * 90f;
                    boss.Height = MathHelper.Lerp(boss.Height, TdBossTuning.MothHeight, 4f * dt);
                    boss.ShotTimer -= dt;
                    boss.SummonTimer -= dt;
                    if (boss.ShotTimer <= 0f)
                    {
                        boss.State = TdBossState.Shoot;
                        boss.Timer = TdBossTuning.MothShootTell;
                        boss.ShotTimer = angry ? TdBossTuning.MothShotEveryAngry : TdBossTuning.MothShotEvery;
                    }
                    else if (boss.SummonTimer <= 0f)
                    {
                        boss.SummonTimer = TdBossTuning.MothSummonEvery;
                        int live = world.Query<TdEnemyComponent>().Count(x => !world.GetComponent<TdEnemyComponent>(x).Boss);
                        if (live < TdBossTuning.MothMaxFlitters)
                        {
                            for (int i = 0; i < 2 && live + i < TdBossTuning.MothMaxFlitters; i++)
                            {
                                var spot = center + new Vector2(i == 0 ? -16f : 16f, 6f);
                                TdEnemyRecipes.Spawn(world, TdEnemyRecipes.Get(TdEnemyKind.Flitter), spot, TdSession.TileAt(spot), session.Room, i + 3);
                                TdActions.Burst(world, spot, TdFxKind.Sparkle, new Color(200, 170, 255), 6, 40f);
                            }
                            TdSounds.Play(TdSounds.Secret, 0.5f, -0.4f);
                        }
                    }
                    break;
                }
                case TdBossState.Shoot:
                    velocity.Value *= MathF.Pow(0.02f, dt);
                    if (boss.Timer <= 0f)
                    {
                        int count = angry ? 5 : 3;
                        float spread = 0.32f;
                        float baseAngle = MathF.Atan2(toPlayer.Y, toPlayer.X);
                        for (int i = 0; i < count; i++)
                        {
                            float a = baseAngle + (i - (count - 1) / 2f) * spread;
                            TdEnemySystem.SpawnShot(world, session, center + new Vector2(0, 4), new Vector2(MathF.Cos(a), MathF.Sin(a)) * TdBossTuning.MothShotSpeed, 1, new Color(200, 230, 140), 3.5f);
                        }
                        TdSounds.Play(TdSounds.Spit, 0.9f, -0.2f);
                        boss.State = TdBossState.Fly;
                    }
                    break;
                case TdBossState.Grounded:
                    velocity.Value = Vector2.Zero;
                    boss.Height = MathHelper.Lerp(boss.Height, 0f, 10f * dt);
                    if (boss.Timer <= 0f)
                    {
                        boss.State = TdBossState.Fly;
                        boss.ShotTimer = 0.9f;
                        TdSounds.Play(TdSounds.Dash, 0.8f, 0.3f);
                    }
                    break;
            }
            var body = world.GetComponent<TdBodyComponent>(e);
            body.NoClip = boss.State == TdBossState.Fly || boss.State == TdBossState.Shoot;
            world.AddComponent(e, body);
            // Flying: out of sword reach (TdCombatSystem checks the state) and blasts pass under it (BlastCanDamage).
        }

        // ------------------------------------------------------------------ hooks from other systems

        /// <summary>The hook touched <paramref name="e"/>. True if a boss handled it (no plain stun).</summary>
        public static bool OnHook(World world, Entity e)
        {
            if (!world.TryGetComponent<TdBossComponent>(e, out var boss)) return false;
            var enemy = world.GetComponent<TdEnemyComponent>(e);
            if (enemy.Kind == TdEnemyKind.MireMoth && (boss.State == TdBossState.Fly || boss.State == TdBossState.Shoot))
            {
                boss.State = TdBossState.Grounded;
                boss.Timer = TdBossTuning.MothGrounded;
                world.AddComponent(e, boss);
                TdSounds.Play(TdSounds.Smash, 0.8f);
                CameraShakeSystem.TriggerShake(world, 0.45f);
                var c = TdQuery.Center(world, e);
                TdActions.Burst(world, c + new Vector2(0, 8), TdFxKind.Dust, new Color(170, 190, 140), 10, 60f, 0.5f, 3f);
                TdActions.FloatText(world, c + new Vector2(0, -14), "PULLED DOWN", new Color(200, 255, 160));
            }
            return true;
        }

        /// <summary>A blast went off next to <paramref name="e"/>: a seed under the beetle flips it over.</summary>
        public static void OnBlast(World world, Entity e)
        {
            if (!world.TryGetComponent<TdBossComponent>(e, out var boss)) return;
            var enemy = world.GetComponent<TdEnemyComponent>(e);
            if (enemy.Kind == TdEnemyKind.BrambleBeetle && (boss.State == TdBossState.Roam || boss.State == TdBossState.Windup))
            {
                boss.State = TdBossState.Stunned;
                boss.Timer = TdBossTuning.BeetleBlastStun;
                world.AddComponent(e, boss);
                TdActions.FloatText(world, TdQuery.Center(world, e) + new Vector2(0, -16), "FLIPPED", new Color(255, 220, 140));
            }
        }

        private static void Defeat(World world, TdSession session, Entity e, Vector2 center)
        {
            world.RemoveEntity(e);
            session.BossAlive = false;
            session.SetFlag(session.RoomKey("boss", session.Room));
            TdActions.Burst(world, center, TdFxKind.Sparkle, new Color(255, 240, 180), 24, 90f, 0.9f, 2f);
            TdActions.Ring(world, center, new Color(255, 240, 200), 60f, 0.6f);
            var spot = TdRoomSystem.NearestFloor(session, TdSession.RoomRect(session.Room).Center.ToVector2() + new Vector2(0, 8));
            TdPickupSystem.Spawn(world, session, spot + new Vector2(-14, 0), TdPickupKind.HeartContainer, 0f, session.RoomKey("container", session.Room));
            TdPickupSystem.Spawn(world, session, spot + new Vector2(14, 0), TdPickupKind.Wardstone, 0f, session.RoomKey("stone", session.Room));
            var def = session.RoomDef;
            if (def?.BossExitTile != null)
            {
                var origin = new Point(session.Room.X * TdTiles.RoomW, session.Room.Y * TdTiles.RoomH);
                var p = new Point(origin.X + def.BossExitTile.Value.X, origin.Y + def.BossExitTile.Value.Y);
                session.SetTile(p, TdTiles.Stairs);
                session.Warps[p] = def.BossExit;
            }
            if (TdRules.RoomHasEdgeShutters(session, session.Room)) TdRules.SetEdgeShutters(session, session.Room, closed: false);
            session.ShuttersClosed = false;
            session.RoomHadEnemies = false;
            session.Cleared.Add(session.Room);
            TdRoomSystem.RefreshNavigation(world, session);
            session.ShowBanner("GUARDIAN DEFEATED", "TAKE THE WARDSTONE");
            TdSounds.Play(TdSounds.Item);
            TdSaveStore.Save(session.Save);
        }
    }

    public static class TdBossTuning
    {
        public const float DeathSeconds = 1.6f;
        public const float BeetleRoam = 2.0f, BeetleWindup = 0.75f, BeetleWindupAngry = 0.55f;
        public const float BeetleCharge = 175f, BeetleChargeAngry = 215f, BeetleStun = 2.4f, BeetleBlastStun = 1.8f;
        public const float MothHeight = 14f, MothShootTell = 0.6f, MothShotEvery = 2.6f, MothShotEveryAngry = 1.8f, MothShotSpeed = 78f;
        public const float MothSummonEvery = 7f, MothGrounded = 2.6f;
        public const int MothMaxFlitters = 3;
    }
}
