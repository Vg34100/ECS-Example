using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;

using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>
    /// Critters (light combat): beetles walk, hoppers hop at you, moths swoop, shell crabs can only be stomped from
    /// above. A bonk or a stomp knocks one out (it drops coins and comes back later, out of sight); touching one
    /// knocks you back. No health, no death.
    /// </summary>
    public sealed partial class HikeCritterSystem
    {
        public void Update(World world, float dt)
        {
            var game = HikeGame.Of(world);
            if (game == null) return;
            bool playing = game.IsPlaying || game.Mode == HikeMode.Title;
            if (!playing || dt <= 0f) return;
            Vector2? target = null;
            SideScrollerBodyComponent hero = default;
            HikePlayerComponent heroState = default;
            if (game.HasPlayer)
            {
                hero = world.GetComponent<SideScrollerBodyComponent>(game.Player);
                heroState = world.GetComponent<HikePlayerComponent>(game.Player);
                if (!heroState.Respawning) target = hero.Center;
            }

            foreach (var e in world.Query<HikeCritterComponent, SideScrollerBodyComponent>().ToList())
            {
                var critter = world.GetComponent<HikeCritterComponent>(e);
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                critter.Anim += dt;
                critter.Flash = Math.Max(0f, critter.Flash - dt);
                if (critter.Dead)
                {
                    critter.RespawnTimer -= dt;
                    bool unseen = !target.HasValue || Vector2.Distance(target.Value, new Vector2(critter.Home.X, critter.Home.Y)) > 360f;
                    if (critter.RespawnTimer <= 0f && unseen)
                    {
                        critter.Dead = false;
                        body.Pixel = critter.Home;
                        body.Velocity = Vector2.Zero;
                        body.Remainder = Vector2.Zero;
                        world.AddComponent(e, new SideScrollerIntentComponent());
                        ResetRound4(world, e, ref body);
                    }
                    world.AddComponent(e, critter);
                    world.AddComponent(e, body);
                    continue;
                }

                if (!Round4Tick(world, game, e, ref critter, ref body, dt))
                {
                    world.AddComponent(e, critter);
                    world.AddComponent(e, body);
                    continue;
                }

                if (game.HasPlayer && !heroState.Respawning && game.IsPlaying)
                    Contact(world, game, e, ref critter, ref body, ref hero, ref heroState);

                world.AddComponent(e, critter);
                world.AddComponent(e, body);
            }

            if (game.HasPlayer && game.IsPlaying)
            {
                world.AddComponent(game.Player, hero);
                world.AddComponent(game.Player, heroState);
            }
        }

        /// <summary>Who the critter AI aims at: the hero (not while the respawn fade runs).</summary>
        public static Vector2? Target(World world)
        {
            var game = HikeGame.Of(world);
            if (game == null || !game.HasPlayer) return null;
            if (world.GetComponent<HikePlayerComponent>(game.Player).Respawning) return null;
            return world.GetComponent<SideScrollerBodyComponent>(game.Player).Center;
        }

        /// <summary>The bonk swipe in front of the hero (world pixels).</summary>
        public static Rectangle BonkBox(SideScrollerBodyComponent hero, int direction)
        {
            int w = (int)HikeTuning.BonkReach, h = (int)HikeTuning.BonkHeight;
            int x = direction > 0 ? hero.Pixel.X + hero.Box.Width - 2 : hero.Pixel.X - w + 2;
            return new Rectangle(x, hero.Pixel.Y + hero.Box.Height / 2 - h / 2, w, h);
        }

        private static void Contact(World world, HikeGame game, Entity entity, ref HikeCritterComponent critter, ref SideScrollerBodyComponent body,
            ref SideScrollerBodyComponent hero, ref HikePlayerComponent heroState)
        {
            if (HikeCritterRecipes.Of(critter.Kind).UsesRules)
            {
                ContactByRecipe(world, game, entity, ref critter, ref body, ref hero, ref heroState);
                return;
            }
            var bounds = body.Bounds;
            var heroBounds = hero.Bounds;

            // Stomp: falling onto its top half.
            bool falling = hero.Velocity.Y > 60f;
            if (falling && heroBounds.Intersects(new Rectangle(bounds.X - 2, bounds.Y - 4, bounds.Width + 4, bounds.Height / 2 + 4)) && hero.Bottom <= bounds.Y + bounds.Height / 2 + 4)
            {
                KnockOut(world, game, entity, ref critter, body);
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
                KnockOut(world, game, entity, ref critter, body);
                return;
            }

            // Touching it: knockback (no damage).
            if (heroState.Invulnerable <= 0f && heroBounds.Intersects(bounds))
            {
                int away = hero.Center.X < body.Center.X ? -1 : 1;
                hero.Velocity = new Vector2(away * HikeTuning.HurtKnockbackX, -HikeTuning.HurtKnockbackY);
                hero.Remainder = Vector2.Zero;
                heroState.Invulnerable = HikeTuning.HurtInvulnerable;
                var moves = world.GetComponent<SideMoveStateComponent>(game.Player);
                if (moves.Move != SideMove.Swim) { moves.Move = SideMove.None; world.AddComponent(game.Player, moves); }
                game.Sounds.Play(HikeSound.Hurt);
                game.Shake = Math.Max(game.Shake, 3f);
                HitStop.Trigger(world, .05f, .3f);
            }
        }

        public static void KnockOut(World world, HikeGame game, Entity entity, ref HikeCritterComponent critter, SideScrollerBodyComponent body)
        {
            critter.Dead = true;
            // Knocked-out critters stop moving until they come back (no intent = the motion system skips them).
            if (world.HasComponent<SideScrollerIntentComponent>(entity)) world.RemoveComponent<SideScrollerIntentComponent>(entity);
            critter.RespawnTimer = HikeTuning.CritterRespawn;
            game.Progress.Critters++;
            var logKey = HikeCritterBook.LogKey(critter.Kind);
            game.Progress.CritterLog[logKey] = (game.Progress.CritterLog.TryGetValue(logKey, out int seen) ? seen : 0) + 1;
            game.Bonks++;
            var c = body.Center;
            game.Sounds.Play(HikeSound.Bonk);
            game.Sounds.Play(HikeSound.Poof, .7f);
            game.Burst(c, new Color(250, 250, 240), 12, 110f, .45f, 100f, 3f);
            game.Shake = Math.Max(game.Shake, 2.5f);
            HitStop.Trigger(world, .06f, .15f);
            // Round 4: a coin only sometimes (round 3 paid 2 per knock-out, forever: the island flooded with coins).
            int drops = WorldRandom.Get(world).NextDouble() < HikeTuning.CritterCoinChance ? HikeTuning.CritterCoinDrop : 0;
            for (int i = 0; i < drops; i++)
            {
                var coin = world.CreateEntity();
                world.AddComponent(coin, new HikePickupComponent { Kind = HikeMarker.Coin, Id = null, Center = c + new Vector2(i * 10 - 5, -6), Bob = i });
            }
        }

        /// <summary>A ground pound knocks out critters standing close to the landing spot.</summary>
        public static void PoundShock(World world, HikeGame game, Vector2 feet)
        {
            foreach (var e in world.Query<HikeCritterComponent, SideScrollerBodyComponent>().ToList())
            {
                var critter = world.GetComponent<HikeCritterComponent>(e);
                if (critter.Dead) continue;
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                if (Math.Abs(body.Feet().Y - feet.Y) < 20f && Math.Abs(body.Center.X - feet.X) < 44f)
                {
                    KnockOut(world, game, e, ref critter, body);
                    world.AddComponent(e, critter);
                }
            }
        }
    }
}
