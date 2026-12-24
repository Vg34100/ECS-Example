using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>
    /// Round 4 (creatures helper): contact rules from <see cref="HikeCritterRecipes"/> (stomp / bonk / touch, armored
    /// states), night-only presence, the cozy hurt (knockback, short i-frames, a dropped coin you can pick up again).
    /// </summary>
    public sealed partial class HikeCritterSystem
    {
        /// <summary>Per-frame round 4 upkeep. False = the critter is out of play this frame (hidden at the wrong time of day).</summary>
        private static bool Round4Tick(World world, HikeGame game, Entity e, ref HikeCritterComponent critter, ref SideScrollerBodyComponent body, float dt)
        {
            // Fell out of the world or rolled into the sea: quietly back home later (no coins, no count).
            if (body.Pixel.Y > game.Terrain.Height + 32)
            {
                critter.Dead = true;
                critter.RespawnTimer = 3f;
                if (world.HasComponent<SideScrollerIntentComponent>(e)) world.RemoveComponent<SideScrollerIntentComponent>(e);
                return false;
            }
            if (!world.TryGetComponent<HikeCritterPresenceComponent>(e, out var presence)) return true;
            var recipe = HikeCritterRecipes.Of(critter.Kind);
            bool outNow = HikeCritterRecipes.IsOut(recipe.Active, game.DisplayTimeOfDay);
            float step = dt / Math.Max(.01f, HikeCritterRecipes.WispFadeSeconds);
            presence.Visible = Math.Clamp(presence.Visible + (outNow ? step : -step), 0f, 1f);
            world.AddComponent(e, presence);
            return presence.Visible > .05f;
        }

        /// <summary>0..1 how visible a critter is (1 for every kind that is out at any time).</summary>
        public static float Presence(World world, Entity e) =>
            world.TryGetComponent<HikeCritterPresenceComponent>(e, out var p) ? p.Visible : 1f;

        /// <summary>Back home after a knock-out: the shared AI pieces start over.</summary>
        private static void ResetRound4(World world, Entity e, ref SideScrollerBodyComponent body)
        {
            if (world.TryGetComponent<SwooperComponent>(e, out var swoop))
            {
                SwooperSystem.Reset(ref swoop, ref body);
                world.AddComponent(e, swoop);
            }
            if (world.TryGetComponent<CurlRollerComponent>(e, out var curl))
            {
                curl.State = CurlState.Walk;
                curl.Timer = curl.Calm;
                world.AddComponent(e, curl);
            }
            if (world.TryGetComponent<SurfaceCrawlerComponent>(e, out var crawl))
            {
                crawl.Attached = false;
                world.AddComponent(e, crawl);
            }
        }

        private static void ContactByRecipe(World world, HikeGame game, Entity entity, ref HikeCritterComponent critter, ref SideScrollerBodyComponent body,
            ref SideScrollerBodyComponent hero, ref HikePlayerComponent heroState)
        {
            var recipe = HikeCritterRecipes.Of(critter.Kind);
            bool armored = recipe.Armored?.Invoke(world, entity) ?? false;
            var stomp = armored && recipe.Stomp == HikeHitRule.KnockOut ? HikeHitRule.Bounce : recipe.Stomp;
            var bonk = armored && recipe.Bonk == HikeHitRule.KnockOut ? HikeHitRule.Deflect : recipe.Bonk;
            var bounds = body.Bounds;
            var heroBounds = hero.Bounds;

            // Stomp: falling onto its top half.
            bool falling = hero.Velocity.Y > 60f;
            if (stomp != HikeHitRule.Ignore && falling && heroBounds.Intersects(new Rectangle(bounds.X - 2, bounds.Y - 4, bounds.Width + 4, bounds.Height / 2 + 4))
                && hero.Bottom <= bounds.Y + bounds.Height / 2 + 4)
            {
                if (stomp == HikeHitRule.KnockOut)
                {
                    KnockOut(world, game, entity, ref critter, body);
                    hero.Velocity.Y = -HikeTuning.StompBounce;
                }
                else
                {
                    // A hard shell or a jelly: Moss just bounces off.
                    hero.Velocity.Y = -HikeTuning.StompBounce * .85f;
                    critter.Flash = .2f;
                    game.Sounds.Play(HikeSound.Bonk, .5f, .7f);
                }
                hero.Remainder.Y = 0f;
                return;
            }

            // Bonk.
            if (heroState.BonkTimer > 0f && BonkBox(hero, heroState.BonkDirection).Intersects(bounds))
            {
                switch (bonk)
                {
                    case HikeHitRule.KnockOut:
                        KnockOut(world, game, entity, ref critter, body);
                        return;
                    case HikeHitRule.Deflect:
                        if (critter.Flash <= 0f)
                        {
                            critter.Flash = .25f;
                            game.Sounds.Play(HikeSound.Bonk, .6f, .5f);
                            game.Burst(new Vector2(bounds.Center.X, bounds.Top), Color.White, 4, 60f, .2f, 0f);
                            hero.Velocity.X = -heroState.BonkDirection * 90f;
                            Hint(game, critter.Kind);
                        }
                        return;
                    case HikeHitRule.Ignore:
                        if (critter.Flash <= 0f)
                        {
                            critter.Flash = .3f;
                            game.Burst(body.Center, critter.Kind == HikeCritterKind.Wisp ? new Color(200, 255, 230) : new Color(220, 220, 255), 5, 40f, .4f, -20f, 2f);
                        }
                        break;
                }
            }

            if (!heroBounds.Intersects(bounds)) return;
            switch (recipe.Touch)
            {
                case HikeTouchRule.Knockback:
                    if (heroState.Invulnerable <= 0f) HurtHero(world, game, ref hero, ref heroState, body.Center, recipe.CoinLoss);
                    break;
                case HikeTouchRule.PushSwimmer:
                {
                    var moves = world.GetComponent<SideMoveStateComponent>(game.Player);
                    if (moves.Move != SideMove.Swim) break; // harmless out of water
                    var away = hero.Center - body.Center;
                    if (away.LengthSquared() < 1f) away = new Vector2(0f, -1f);
                    away.Normalize();
                    hero.Velocity = away * HikeCritterRecipes.JellyPush;
                    hero.Remainder = Vector2.Zero;
                    if (critter.Flash <= 0f)
                    {
                        critter.Flash = .3f;
                        game.Sounds.Play(HikeSound.Bonk, .4f, .8f);
                        if (!game.Progress.Has("hint:jelly")) { game.Progress.Set("hint:jelly"); game.Toast("JELLIES PUSH SWIMMERS AWAY. SWIM AROUND THEM."); }
                    }
                    break;
                }
            }
        }

        private static void Hint(HikeGame game, HikeCritterKind kind)
        {
            string key = "hint:" + HikeCritterBook.LogKey(kind).ToLowerInvariant();
            if (game.Progress.Has(key)) return;
            game.Progress.Set(key);
            switch (kind)
            {
                case HikeCritterKind.PillBug: game.Toast("IT CURLED UP TOO TIGHT. JUMP OVER IT."); break;
                case HikeCritterKind.Swift: game.Toast("TOO FAST MID-DIVE. BONK IT WHILE IT RESTS."); break;
            }
        }

        /// <summary>
        /// The cozy hurt: knocked back away from <paramref name="source"/>, short i-frames, a tiny hit stop, and up to
        /// <paramref name="coinLoss"/> coins dropped a little way off (they stay there to be picked up again). Never death.
        /// </summary>
        public static void HurtHero(World world, HikeGame game, ref SideScrollerBodyComponent hero, ref HikePlayerComponent heroState, Vector2 source, int coinLoss)
        {
            int away = hero.Center.X < source.X ? -1 : 1;
            hero.Velocity = new Vector2(away * HikeTuning.HurtKnockbackX, -HikeTuning.HurtKnockbackY);
            hero.Remainder = Vector2.Zero;
            heroState.Invulnerable = HikeTuning.HurtInvulnerable;
            var moves = world.GetComponent<SideMoveStateComponent>(game.Player);
            if (moves.Move != SideMove.Swim) { moves.Move = SideMove.None; world.AddComponent(game.Player, moves); }
            game.Sounds.Play(HikeSound.Hurt);
            game.Shake = Math.Max(game.Shake, 3f);
            HitStop.Trigger(world, .05f, .3f);
            int drop = Math.Min(coinLoss, game.Progress.Coins);
            for (int i = 0; i < drop; i++)
            {
                game.Progress.Coins--;
                // Dropped on the side Moss came from, out of his reach while he flies back (walk over to get it).
                var at = hero.Center + new Vector2(-away * (34f + i * 10f), -4f);
                var coin = world.CreateEntity();
                world.AddComponent(coin, new HikePickupComponent { Kind = HikeMarker.Coin, Id = null, Center = at, Bob = i });
                game.Burst(at, new Color(255, 220, 90), 5, 50f, .3f, 0f);
            }
            if (drop > 0 && !game.Progress.Has("hint:coinloss"))
            {
                game.Progress.Set("hint:coinloss");
                game.Toast("YOU DROPPED A COIN. IT'S STILL THERE.");
            }
        }

        /// <summary>The same hurt for systems that do not hold the hero's components (obstacles).</summary>
        public static void HurtHero(World world, HikeGame game, Vector2 source, int coinLoss)
        {
            if (!game.HasPlayer) return;
            var hero = world.GetComponent<SideScrollerBodyComponent>(game.Player);
            var state = world.GetComponent<HikePlayerComponent>(game.Player);
            if (state.Invulnerable > 0f || state.Respawning) return;
            HurtHero(world, game, ref hero, ref state, source, coinLoss);
            world.AddComponent(game.Player, hero);
            world.AddComponent(game.Player, state);
        }
    }
}
