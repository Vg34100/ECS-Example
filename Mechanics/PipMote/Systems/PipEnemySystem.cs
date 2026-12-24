using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>
    /// Enemies against Pip: stomp from above (bounce higher with jump held), any other touch hurts; spiked enemies hurt
    /// a stomp unless Mote dazed them. Spitters shoot seeds after a wind-up. Defeated enemies tumble away.
    /// </summary>
    public sealed class PipEnemySystem
    {
        private readonly PipContext _ctx;
        public PipEnemySystem(PipContext ctx) { _ctx = ctx; }

        public void Update(World world, float deltaTime)
        {
            if (_ctx.Level == null) return;
            UpdateDefeated(world, deltaTime);
            if (_ctx.Suspended(world) || deltaTime <= 0f) return;
            bool haveHero = PipWorld.TryHero(world, out var hero, out var heroBody);
            var h = haveHero ? world.GetComponent<PipHeroComponent>(hero) : default;
            bool heroLive = haveHero && !h.Dead;

            foreach (var e in world.Query<PipEnemyComponent, SideScrollerBodyComponent>().ToList())
            {
                var enemy = world.GetComponent<PipEnemyComponent>(e);
                if (enemy.Kind == PipEnemyKind.Boss) continue; // PipBoss owns the boss
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                enemy.Anim += deltaTime;
                enemy.HurtFlash = Math.Max(0f, enemy.HurtFlash - deltaTime);
                enemy.Flipped = Math.Max(0f, enemy.Flipped - deltaTime);

                // Fell into a pit
                if (body.Pixel.Y > _ctx.Level.Map.PixelHeight + 40) { world.RemoveEntity(e); continue; }

                if (enemy.Kind == PipEnemyKind.Spitter && heroLive && enemy.Flipped <= 0f) Spit(world, ref enemy, body, heroBody.Center, deltaTime);
                world.AddComponent(e, enemy);

                if (!heroLive) continue;
                var info = PipEnemies.Info(enemy.Kind);
                if (!heroBody.Bounds.Intersects(Shrink(body.Bounds, 1))) continue;
                bool dazed = enemy.Flipped > 0f;
                bool stomp = StompRules.IsStomp(heroBody.Bounds, heroBody.Velocity.Y, h.PreviousBottom, body.Bounds, 7);
                var mv = world.TryGetComponent<SideMoveStateComponent>(hero, out var m0) ? m0 : default;
                if (stomp && mv.IsSlamming && (!info.Spiked || dazed))
                {
                    // A pound flattens it and keeps going a little: bounce, the pound ends.
                    SideMoves.Cancel(ref mv);
                    world.AddComponent(hero, mv);
                    Stomp(world, hero, ref heroBody, e, enemy, body);
                    heroBody.Velocity.Y = -PipTuning.PoundStompBounce;
                    world.AddComponent(hero, heroBody);
                }
                else if (mv.IsLunging && (!info.Spiked || dazed))
                {
                    // Diving or sliding into it knocks it away (dive and slide keep going).
                    Defeat(world, _ctx, e, enemy, body, squashed: false, fromX: heroBody.Center.X);
                    PipWorld.Popup(world, body.Center - new Vector2(0, 10), "+5", new Color(255, 230, 120));
                    _ctx.Level.Seeds += 5;
                    _ctx.StatStomps++;
                    _ctx.Audio.Play(PipSound.Stomp);
                    HitStop.Trigger(world, PipTuning.HitStopStomp, 0.05f);
                }
                else if (stomp && (!info.Spiked || dazed))
                {
                    Stomp(world, hero, ref heroBody, e, enemy, body);
                }
                else if (!dazed)
                {
                    PipHeroSystem.Hurt(world, _ctx, hero, body.Center.X);
                    if (PipWorld.TryHero(world, out _, out var after)) heroBody = after;
                }
            }

            UpdateShots(world, deltaTime, heroLive ? hero : null, heroBody);
        }

        private static Rectangle Shrink(Rectangle r, int by) => new Rectangle(r.X + by, r.Y + by, Math.Max(1, r.Width - by * 2), Math.Max(1, r.Height - by * 2));

        private void Stomp(World world, Entity hero, ref SideScrollerBodyComponent heroBody, Entity e, PipEnemyComponent enemy, SideScrollerBodyComponent body)
        {
            heroBody.Velocity.Y = -(_ctx.Input.JumpHeld ? PipTuning.StompBounceHeld : PipTuning.StompBounce);
            heroBody.Rising = _ctx.Input.JumpHeld;
            heroBody.Grounded = false;
            heroBody.AirJumpsUsed = 0;
            world.AddComponent(hero, heroBody);
            if (world.TryGetComponent<SideMoveStateComponent>(hero, out var mv)) { mv.AirDashUsed = false; world.AddComponent(hero, mv); } // a stomp gives the dive back
            Defeat(world, _ctx, e, enemy, body, squashed: true, fromX: heroBody.Center.X);
            PipWorld.Popup(world, body.Center - new Vector2(0, 10), "+5", new Color(255, 230, 120));
            _ctx.Level.Seeds += 5;
            _ctx.StatStomps++;
            _ctx.Audio.Play(PipSound.Stomp);
            HitStop.Trigger(world, PipJuice.StompHitStop, 0.05f);
            PipWorld.Shake(world, PipJuice.StompShake);
        }

        /// <summary>Removes an enemy and leaves a tumbling (or squashed) copy behind.</summary>
        public static void Defeat(World world, PipContext ctx, Entity e, PipEnemyComponent enemy, SideScrollerBodyComponent body, bool squashed, float fromX)
        {
            var d = world.CreateEntity();
            world.AddComponent(d, new PipDefeatedComponent
            {
                Position = new Vector2(body.Pixel.X, body.Pixel.Y),
                Velocity = squashed ? Vector2.Zero : new Vector2(body.Center.X >= fromX ? 60f : -60f, -200f),
                Size = new Point(body.Box.Width, body.Box.Height),
                Kind = enemy.Kind,
                Squashed = squashed,
            });
            PipWorld.Burst(world, body.Center, PipEnemies.Info(enemy.Kind).Body, 10, 110f);
            PipWorld.Ring(world, body.Center, Color.White, (int)PipJuice.EnemyPopRing, PipJuice.EnemyPopSpeed);
            world.RemoveEntity(e);
        }

        private void UpdateDefeated(World world, float dt)
        {
            foreach (var e in world.Query<PipDefeatedComponent>().ToList())
            {
                var d = world.GetComponent<PipDefeatedComponent>(e);
                d.Time += dt;
                if (!d.Squashed) { d.Velocity.Y += 900f * dt; d.Position += d.Velocity * dt; }
                if (d.Time > (d.Squashed ? 0.45f : 1.5f)) { world.RemoveEntity(e); continue; }
                world.AddComponent(e, d);
            }
        }

        private void Spit(World world, ref PipEnemyComponent enemy, in SideScrollerBodyComponent body, Vector2 target, float dt)
        {
            var mouth = new Vector2(body.Center.X, body.Pixel.Y + 4);
            float dist = Vector2.Distance(target, mouth);
            if (dist > 170f) { enemy.WindingUp = false; enemy.ShotTimer = Math.Max(enemy.ShotTimer, 0.6f); return; }
            enemy.ShotTimer -= dt;
            enemy.WindingUp = enemy.ShotTimer <= 0.55f;
            if (enemy.ShotTimer > 0f) return;
            enemy.ShotTimer = 2.2f;
            enemy.WindingUp = false;
            var dir = target - mouth;
            dir.Normalize();
            var s = world.CreateEntity();
            world.AddComponent(s, new PipShotComponent { Position = mouth, Velocity = dir * 120f, Life = 3f });
            _ctx.Audio.Play(PipSound.Shot, 0.6f);
        }

        private void UpdateShots(World world, float dt, Entity hero, SideScrollerBodyComponent heroBody)
        {
            var map = _ctx.Level.Map;
            var grid = new SideScrollerGrid(map, int.MaxValue, true);
            foreach (var e in world.Query<PipShotComponent>().ToList())
            {
                var s = world.GetComponent<PipShotComponent>(e);
                if (!s.FromBoss || s.Velocity.Y != 0f) s.Velocity.Y += (s.FromBoss ? 260f : 0f) * dt;
                s.Position += s.Velocity * dt;
                s.Life -= dt;
                bool dead = s.Life <= 0f || grid.IsSolid((int)s.Position.X, (int)s.Position.Y);
                if (!dead && hero != null && heroBody.Bounds.Intersects(new Rectangle((int)s.Position.X - 3, (int)s.Position.Y - 3, 6, 6)))
                {
                    PipHeroSystem.Hurt(world, _ctx, hero, s.Position.X);
                    dead = true;
                }
                if (dead)
                {
                    PipWorld.Burst(world, s.Position, new Color(190, 140, 70), 5, 60f, 0.25f);
                    world.RemoveEntity(e);
                }
                else world.AddComponent(e, s);
            }
        }

        /// <summary>Mote hit an enemy: it is dazed (harmless to touch, stompable even with spikes) for a few seconds.</summary>
        public static void Daze(World world, PipContext ctx, Entity e)
        {
            var enemy = world.GetComponent<PipEnemyComponent>(e);
            enemy.Flipped = PipTuning.FlipTime;
            enemy.HurtFlash = 0.15f;
            enemy.WindingUp = false;
            world.AddComponent(e, enemy);
            world.AddComponent(e, new AiStunComponent(PipTuning.FlipTime));
            var body = world.GetComponent<SideScrollerBodyComponent>(e);
            body.Velocity = new Vector2(0f, body.GravityScale > 0f ? -120f : 0f);
            if (body.GravityScale <= 0f) { body.GravityScale = 1f; } // flitters drop to the ground when dazed
            world.AddComponent(e, body);
            PipWorld.Burst(world, body.Center, new Color(255, 250, 160), 8, 90f, 0.35f, 0f);
            ctx.Audio.Play(PipSound.MoteHit);
        }
    }
}
