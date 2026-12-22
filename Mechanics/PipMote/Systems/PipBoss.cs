using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.SideScroller.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>
    /// THORNBACK, chapter 1 boss. Spiked shell: only a stomp while it is dazed hurts it (6 hits). Pattern by phase:
    /// 1 wind-up + charge into a wall (dazed); 2 adds a leap that sends shockwaves along the floor; 3 adds arcing seed
    /// volleys. A thrown Mote during the wind-up interrupts the charge and dazes it.
    /// </summary>
    public sealed class PipBoss
    {
        private readonly PipContext _ctx;
        public PipBoss(PipContext ctx) { _ctx = ctx; }

        public static Entity Spawn(World world, PipLevelState level, Point tile)
        {
            var info = PipEnemies.Info(PipEnemyKind.Boss);
            var pixel = new Point(tile.X * 16 + 8 - info.Size.X / 2, (tile.Y + 1) * 16 - info.Size.Y);
            var e = world.CreateEntity();
            world.AddComponent(e, new SideScrollerBodyComponent(pixel, new PixelHitbox(info.Size.X, info.Size.Y, 3, 0)) { Facing = -1 });
            world.AddComponent(e, new PositionComponent { Value = new Vector2(pixel.X, pixel.Y) });
            world.AddComponent(e, new PipEnemyComponent { Kind = PipEnemyKind.Boss, Health = PipTuning.BossHealth });
            // Arena = the open floor run the boss stands on.
            int floorY = tile.Y + 1, left = tile.X, right = tile.X;
            while (left > 0 && level.Layout.At(left - 1, tile.Y) != PipTile.Stone && level.Layout.At(left - 1, tile.Y) != PipTile.Ground) left--;
            while (right < level.Layout.Width - 1 && level.Layout.At(right + 1, tile.Y) != PipTile.Stone && level.Layout.At(right + 1, tile.Y) != PipTile.Ground) right++;
            world.AddComponent(e, new PipBossComponent { Phase = 1, State = PipBossState.Idle, Direction = -1, ArenaLeft = left * 16, ArenaRight = (right + 1) * 16, FloorY = floorY * 16 });
            return e;
        }

        public static bool TryBoss(World world, out Entity e, out PipBossComponent boss)
        {
            foreach (var b in world.Query<PipBossComponent>()) { e = b; boss = world.GetComponent<PipBossComponent>(b); return true; }
            e = null; boss = default; return false;
        }

        public void Update(World world, float deltaTime)
        {
            var level = _ctx.Level;
            if (level == null || !TryBoss(world, out var e, out var boss)) return;
            var enemy = world.GetComponent<PipEnemyComponent>(e);
            var body = world.GetComponent<SideScrollerBodyComponent>(e);
            UpdateShockwaves(world, deltaTime);
            if (_ctx.Suspended(world) || deltaTime <= 0f) return;
            enemy.HurtFlash = Math.Max(0f, enemy.HurtFlash - deltaTime);
            enemy.Anim += deltaTime;
            boss.Timer -= deltaTime;
            bool haveHero = PipWorld.TryHero(world, out var hero, out var heroBody);
            var h = haveHero ? world.GetComponent<PipHeroComponent>(hero) : default;
            float heroX = haveHero ? heroBody.Center.X : body.Center.X;

            switch (boss.State)
            {
                case PipBossState.Idle:
                    body.Velocity.X = 0f;
                    if (haveHero && Math.Abs(heroX - body.Center.X) < 220f) { boss.State = PipBossState.Intro; boss.Timer = 1.2f; _ctx.Audio.Play(PipSound.BossRoar); PipWorld.Shake(world, 0.4f); }
                    break;
                case PipBossState.Intro:
                    if (boss.Timer <= 0f) { boss.Started = true; Next(ref boss, body, heroX); }
                    break;
                case PipBossState.WindUp:
                    body.Velocity.X = 0f;
                    body.Facing = boss.Direction;
                    if (boss.Timer <= 0f) { boss.State = PipBossState.Charge; boss.Timer = 4f; _ctx.Audio.Play(PipSound.BossRoar, 0.6f); }
                    break;
                case PipBossState.Charge:
                    {
                        float speed = 150f + boss.Phase * 35f;
                        body.Velocity.X = boss.Direction * speed;
                        if ((int)(enemy.Anim * 20) % 2 == 0) PipWorld.Dust(world, new Vector2(body.Center.X - boss.Direction * 18, body.Bottom), 1, 30f);
                        break;
                    }
                case PipBossState.Dazed:
                    body.Velocity.X = SideScrollerMotion.Approach(body.Velocity.X, 0f, 600f * deltaTime);
                    if (boss.Timer <= 0f) Next(ref boss, body, heroX);
                    break;
                case PipBossState.Leap:
                    if (body.Grounded && boss.Timer > 1.3f)
                    {
                        body.Velocity.Y = -390f;
                        body.Velocity.X = Math.Clamp((heroX - body.Center.X) / 0.95f, -210f, 210f);
                        body.Grounded = false;
                        body.Facing = Math.Sign(body.Velocity.X) == 0 ? body.Facing : Math.Sign(body.Velocity.X);
                    }
                    else if (body.Grounded && body.Velocity.Y >= 0f && boss.Timer < 0.9f)
                    {
                        boss.State = PipBossState.Land;
                        boss.Timer = 1.1f;
                        body.Velocity.X = 0f;
                        PipWorld.Shake(world, 0.6f);
                        _ctx.Audio.Play(PipSound.BossHit, 0.8f);
                        PipWorld.Dust(world, new Vector2(body.Center.X, body.Bottom), 14, 120f);
                        foreach (int dir in new[] { -1, 1 })
                        {
                            var s = world.CreateEntity();
                            world.AddComponent(s, new PipShockwaveComponent { Position = new Vector2(body.Center.X + dir * 22, body.Bottom), Direction = dir, Speed = 150f + boss.Phase * 15f, Life = 2.2f });
                        }
                    }
                    break;
                case PipBossState.Land:
                    if (boss.Timer <= 0f) { boss.State = PipBossState.Dazed; boss.Timer = 1.1f; }
                    break;
                case PipBossState.Spit:
                    body.Velocity.X = 0f;
                    if (boss.ShotsLeft > 0 && boss.Timer <= 0f)
                    {
                        boss.ShotsLeft--;
                        boss.Timer = 0.55f;
                        for (int k = -1; k <= 1; k++)
                        {
                            var s = world.CreateEntity();
                            float vx = (heroX - body.Center.X) / 1.1f + k * 45f;
                            world.AddComponent(s, new PipShotComponent { Position = new Vector2(body.Center.X, body.Pixel.Y + 4), Velocity = new Vector2(vx, -230f), Life = 3f, FromBoss = true });
                        }
                        _ctx.Audio.Play(PipSound.Shot);
                    }
                    else if (boss.ShotsLeft <= 0 && boss.Timer <= 0f) Next(ref boss, body, heroX);
                    break;
                case PipBossState.Hurt:
                    body.Velocity.X = 0f;
                    if (boss.Timer <= 0f)
                    {
                        if (enemy.Health <= 0) { boss.State = PipBossState.Defeated; boss.Timer = 2.2f; }
                        else Next(ref boss, body, heroX);
                    }
                    break;
                case PipBossState.Defeated:
                    body.Velocity.X = 0f;
                    if ((int)(boss.Timer * 10) % 2 == 0) PipWorld.Burst(world, body.Center + new Vector2(PipWorld.Rand(world, -20, 20), PipWorld.Rand(world, -12, 12)), new Color(255, 200, 90), 6, 120f, 0.5f);
                    if (boss.Timer <= 0f && !boss.Defeated)
                    {
                        boss.Defeated = true;
                        level.BossDefeated = true;
                        PipWorld.Burst(world, body.Center, new Color(255, 230, 140), 40, 200f, 1f, 100f, 3f);
                        PipWorld.Shake(world, 0.8f);
                        _ctx.Audio.Play(PipSound.Clear);
                        Console.WriteLine($"[pip] boss defeated at {level.Time:0.0}s");
                        world.AddComponent(e, boss);
                        world.RemoveEntity(e);
                        for (int i = 0; i < 3; i++)
                        {
                            var se = PipLevelBuilder.Pickup(world, PipPickupKind.Seed, body.Center, 0);
                            var p = world.GetComponent<PipPickupComponent>(se);
                            p.Velocity = new Vector2((i - 1) * 50f, -200f);
                            world.AddComponent(se, p);
                        }
                        level.Phase = PipLevelPhase.Clearing;
                        level.PhaseTime = -1.2f;
                        return;
                    }
                    break;
            }

            // Move (gravity + whole-pixel move on the map).
            body.Velocity.Y = Math.Min(body.Velocity.Y + 1100f * deltaTime, 400f);
            var grid = new SideScrollerGrid(level.Map, int.MaxValue, true);
            bool wasGrounded = body.Grounded;
            var result = PixelMover.Move(grid, ref body.Pixel, ref body.Remainder, ref body.Velocity, body.Box, PixelMoveSettings.Default, wasGrounded, deltaTime);
            body.Grounded = result.Grounded;
            if (boss.State == PipBossState.Charge && (result.HitWall || body.Pixel.X <= boss.ArenaLeft + 2 || body.Pixel.X + body.Box.Width >= boss.ArenaRight - 2))
            {
                boss.State = PipBossState.Dazed;
                boss.Timer = 2.4f - boss.Phase * 0.3f;
                body.Velocity = new Vector2(-boss.Direction * 90f, -150f);
                PipWorld.Shake(world, 0.5f);
                _ctx.Audio.Play(PipSound.BossHit, 0.7f);
                PipWorld.Burst(world, new Vector2(boss.Direction > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X, body.Center.Y), new Color(200, 190, 170), 12, 120f, 0.5f, 400f, 3f);
            }
            world.AddComponent(e, body);
            world.AddComponent(e, new PositionComponent { Value = new Vector2(body.Pixel.X, body.Pixel.Y) });

            // Contact with Pip
            if (haveHero && !h.Dead && boss.State != PipBossState.Defeated && boss.State != PipBossState.Idle && heroBody.Bounds.Intersects(body.Bounds))
            {
                bool stomp = StompRules.IsStomp(heroBody.Bounds, heroBody.Velocity.Y, h.PreviousBottom, body.Bounds, 9);
                if (stomp && boss.State == PipBossState.Dazed)
                {
                    enemy.Health--;
                    enemy.HurtFlash = 0.4f;
                    boss.State = PipBossState.Hurt;
                    boss.Timer = 0.7f;
                    boss.Phase = enemy.Health > 4 ? 1 : enemy.Health > 2 ? 2 : 3;
                    heroBody.Velocity.Y = -PipTuning.StompBounceHeld;
                    heroBody.Velocity.X = heroBody.Center.X < body.Center.X ? -120f : 120f;
                    heroBody.Grounded = false;
                    world.AddComponent(hero, heroBody);
                    HitStop.Trigger(world, 0.1f);
                    PipWorld.Shake(world, 0.5f);
                    _ctx.Audio.Play(PipSound.BossHit);
                    PipWorld.Burst(world, body.Center, new Color(255, 200, 120), 16, 150f);
                    Console.WriteLine($"[pip] boss hit, health {enemy.Health}");
                }
                else if (stomp && boss.State == PipBossState.Hurt)
                {
                    heroBody.Velocity.Y = -PipTuning.StompBounce;
                    world.AddComponent(hero, heroBody);
                }
                else if (boss.State != PipBossState.Hurt)
                {
                    PipHeroSystem.Hurt(world, _ctx, hero, body.Center.X);
                }
            }

            // Shockwaves hurt Pip on the ground.
            if (haveHero && !h.Dead)
                foreach (var s in world.Query<PipShockwaveComponent>().ToList())
                {
                    var wave = world.GetComponent<PipShockwaveComponent>(s);
                    var r = new Rectangle((int)wave.Position.X - 6, (int)wave.Position.Y - 10, 12, 10);
                    if (r.Intersects(heroBody.Bounds)) PipHeroSystem.Hurt(world, _ctx, hero, wave.Position.X);
                }

            world.AddComponent(e, enemy);
            world.AddComponent(e, boss);
        }

        private void Next(ref PipBossComponent boss, in SideScrollerBodyComponent body, float heroX)
        {
            boss.Direction = heroX < body.Center.X ? -1 : 1;
            int roll = (int)(_ctx.Level.Time * 7f) % 3;
            if (boss.Phase >= 3 && roll == 0) { boss.State = PipBossState.Spit; boss.ShotsLeft = 3; boss.Timer = 0.6f; return; }
            if (boss.Phase >= 2 && roll == 1)
            {
                boss.State = PipBossState.Leap;
                boss.Timer = 1.4f;
                _ctx.Audio.Play(PipSound.BossRoar, 0.5f);
                return;
            }
            boss.State = PipBossState.WindUp;
            boss.Timer = 0.85f - boss.Phase * 0.1f;
        }

        public static void MoteHit(World world, PipContext ctx, Entity e)
        {
            var boss = world.GetComponent<PipBossComponent>(e);
            ctx.Audio.Play(PipSound.MoteHit);
            if (boss.State == PipBossState.WindUp)
            {
                boss.State = PipBossState.Dazed;
                boss.Timer = 1.6f;
                world.AddComponent(e, boss);
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                PipWorld.Burst(world, body.Center - new Vector2(0, 12), new Color(255, 250, 160), 12, 100f, 0.5f, 0f);
                PipWorld.Popup(world, body.Center - new Vector2(0, 24), "DAZED", new Color(255, 250, 160));
            }
        }

        private void UpdateShockwaves(World world, float dt)
        {
            if (_ctx.Suspended(world) || dt <= 0f) return;
            var grid = _ctx.Level.Map.Grid();
            foreach (var s in world.Query<PipShockwaveComponent>().ToList())
            {
                var w = world.GetComponent<PipShockwaveComponent>(s);
                w.Position.X += w.Direction * w.Speed * dt;
                w.Life -= dt;
                bool blocked = grid.IsSolid((int)w.Position.X + w.Direction * 6, (int)w.Position.Y - 4);
                if (w.Life <= 0f || blocked) { world.RemoveEntity(s); continue; }
                if ((int)(w.Life * 30) % 2 == 0) PipWorld.Dust(world, w.Position, 1, 20f);
                world.AddComponent(s, w);
            }
        }
    }
}
