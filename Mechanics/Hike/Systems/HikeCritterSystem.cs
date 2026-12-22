using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.PixelPlatformer.Components;
using ECS_Base.Mechanics.PixelPlatformer.Data;
using ECS_Base.Mechanics.PixelPlatformer.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>
    /// Critters (light combat): beetles walk, hoppers hop at you, moths swoop, shell crabs can only be stomped from
    /// above. A bonk or a stomp knocks one out (it drops coins and comes back later, out of sight); touching one
    /// knocks you back. No health, no death.
    /// </summary>
    public sealed class HikeCritterSystem
    {
        public void Update(World world, float dt)
        {
            var game = HikeGame.Of(world);
            if (game == null) return;
            bool playing = game.IsPlaying || game.Mode == HikeMode.Title;
            if (!playing || dt <= 0f) return;
            var grid = game.Terrain.Grid;
            Vector2? target = null;
            PixelBodyComponent hero = default;
            HikePlayerComponent heroState = default;
            if (game.HasPlayer)
            {
                hero = world.GetComponent<PixelBodyComponent>(game.Player);
                heroState = world.GetComponent<HikePlayerComponent>(game.Player);
                if (!heroState.Respawning) target = hero.Center;
            }

            foreach (var e in world.Query<HikeCritterComponent, PixelBodyComponent>().ToList())
            {
                var critter = world.GetComponent<HikeCritterComponent>(e);
                var body = world.GetComponent<PixelBodyComponent>(e);
                critter.Anim += dt;
                critter.Flash = Math.Max(0f, critter.Flash - dt);
                if (critter.Dead)
                {
                    critter.RespawnTimer -= dt;
                    bool unseen = !target.HasValue || Vector2.Distance(target.Value, new Vector2(critter.Home.X, critter.Home.Y)) > 360f;
                    if (critter.RespawnTimer <= 0f && unseen)
                    {
                        critter.Dead = false;
                        body.Position = critter.Home;
                        body.Velocity = Vector2.Zero;
                    }
                    world.AddComponent(e, critter);
                    world.AddComponent(e, body);
                    continue;
                }

                if (world.TryGetComponent<PixelWalkerComponent>(e, out var walker))
                {
                    PixelCritterMotion.StepWalker(grid, ref body, ref walker, target, dt);
                    world.AddComponent(e, walker);
                }
                else if (world.TryGetComponent<PixelFlyerComponent>(e, out var flyer))
                {
                    PixelCritterMotion.StepFlyer(grid, ref body, ref flyer, target, game.Time, dt);
                    world.AddComponent(e, flyer);
                }

                if (game.HasPlayer && !heroState.Respawning && game.IsPlaying)
                    Contact(world, game, ref critter, ref body, ref hero, ref heroState);

                world.AddComponent(e, critter);
                world.AddComponent(e, body);
            }

            if (game.HasPlayer && game.IsPlaying)
            {
                world.AddComponent(game.Player, hero);
                world.AddComponent(game.Player, heroState);
            }
        }

        /// <summary>The bonk swipe in front of the hero (world pixels).</summary>
        public static Rectangle BonkBox(PixelBodyComponent hero, int direction)
        {
            int w = (int)HikeTuning.BonkReach, h = (int)HikeTuning.BonkHeight;
            int x = direction > 0 ? hero.Position.X + hero.Box.Width - 2 : hero.Position.X - w + 2;
            return new Rectangle(x, hero.Position.Y + hero.Box.Height / 2 - h / 2, w, h);
        }

        private static void Contact(World world, HikeGame game, ref HikeCritterComponent critter, ref PixelBodyComponent body,
            ref PixelBodyComponent hero, ref HikePlayerComponent heroState)
        {
            var bounds = body.Bounds;
            var heroBounds = hero.Bounds;

            // Stomp: falling onto its top half.
            bool falling = hero.Velocity.Y > 60f;
            if (falling && heroBounds.Intersects(new Rectangle(bounds.X - 2, bounds.Y - 4, bounds.Width + 4, bounds.Height / 2 + 4)) && hero.Position.Y + hero.Box.Height <= bounds.Y + bounds.Height / 2 + 4)
            {
                KnockOut(world, game, ref critter, body);
                hero.Velocity.Y = -HikeTuning.StompBounce;
                hero.Remainder.Y = 0f;
                return;
            }

            // Bonk.
            if (heroState.BonkTimer > 0f && BonkBox(hero, heroState.BonkDirection).Intersects(bounds))
            {
                if (critter.Kind == HikeCritterKind.Crab)
                {
                    if (critter.Flash <= 0f)
                    {
                        critter.Flash = .25f;
                        game.Sounds.Play(HikeSound.Bonk, .6f, .5f);
                        game.Burst(new Vector2(bounds.Center.X, bounds.Top), Color.White, 4, 60f, .2f, 0f);
                        if (!game.Progress.Has("hint:crab")) { game.Progress.Set("hint:crab"); game.Toast("ITS SHELL IS TOO HARD. JUMP ON IT."); }
                        hero.Velocity.X = -heroState.BonkDirection * 90f;
                    }
                    return;
                }
                KnockOut(world, game, ref critter, body);
                return;
            }

            // Touching it: knockback (no damage).
            if (heroState.Invulnerable <= 0f && heroBounds.Intersects(bounds))
            {
                int away = hero.Center.X < body.Center.X ? -1 : 1;
                hero.Velocity = new Vector2(away * HikeTuning.HurtKnockbackX, -HikeTuning.HurtKnockbackY);
                hero.Remainder = Vector2.Zero;
                heroState.Invulnerable = HikeTuning.HurtInvulnerable;
                var motor = world.GetComponent<PixelPlatformerComponent>(game.Player);
                if (motor.State != PlatformerState.Swimming) { motor.State = PlatformerState.Normal; world.AddComponent(game.Player, motor); }
                game.Sounds.Play(HikeSound.Hurt);
                game.Shake = Math.Max(game.Shake, 3f);
                HitStop.Trigger(world, .05f, .3f);
            }
        }

        public static void KnockOut(World world, HikeGame game, ref HikeCritterComponent critter, PixelBodyComponent body)
        {
            critter.Dead = true;
            critter.RespawnTimer = HikeTuning.CritterRespawn;
            game.Progress.Critters++;
            game.Bonks++;
            var c = body.Center;
            game.Sounds.Play(HikeSound.Bonk);
            game.Sounds.Play(HikeSound.Poof, .7f);
            game.Burst(c, new Color(250, 250, 240), 12, 110f, .45f, 100f, 3f);
            game.Shake = Math.Max(game.Shake, 2.5f);
            HitStop.Trigger(world, .06f, .15f);
            for (int i = 0; i < HikeTuning.CritterCoinDrop; i++)
            {
                var coin = world.CreateEntity();
                world.AddComponent(coin, new HikePickupComponent { Kind = HikeMarker.Coin, Id = null, Center = c + new Vector2(i * 10 - 5, -6), Bob = i });
            }
        }

        /// <summary>A ground pound knocks out critters standing close to the landing spot.</summary>
        public static void PoundShock(World world, HikeGame game, Vector2 feet)
        {
            foreach (var e in world.Query<HikeCritterComponent, PixelBodyComponent>().ToList())
            {
                var critter = world.GetComponent<HikeCritterComponent>(e);
                if (critter.Dead) continue;
                var body = world.GetComponent<PixelBodyComponent>(e);
                if (Math.Abs(body.Feet.Y - feet.Y) < 20f && Math.Abs(body.Center.X - feet.X) < 44f)
                {
                    KnockOut(world, game, ref critter, body);
                    world.AddComponent(e, critter);
                }
            }
        }
    }
}
