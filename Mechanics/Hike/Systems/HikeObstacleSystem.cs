using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>
    /// Round 4 obstacles (runs before the move step, on last frame's positions): icicles hurt while falling (the shared
    /// DropHazardSystem moves them), crumbling ledges shake and vanish under Moss and come back, log rollers send logs
    /// down the slope on a telegraphed timer, puff mushrooms launch Moss when he lands on them. Gust vents push through
    /// the shared ForceZoneSystem; this only adds their dust. Every hit is the cozy hurt (knockback, a dropped coin).
    /// </summary>
    public sealed class HikeObstacleSystem
    {
        public void Update(World world, float dt)
        {
            var game = HikeGame.Of(world);
            if (game == null || dt <= 0f || !(game.IsPlaying || game.Mode == HikeMode.Title)) return;
            bool hasHero = game.HasPlayer && game.IsPlaying && !world.GetComponent<HikePlayerComponent>(game.Player).Respawning;
            var hero = hasHero ? world.GetComponent<SideScrollerBodyComponent>(game.Player) : default;

            foreach (var e in world.Query<HikeObstacleComponent>().ToList())
            {
                var o = world.GetComponent<HikeObstacleComponent>(e);
                o.Anim = Math.Max(0f, o.Anim - dt);
                switch (o.Kind)
                {
                    case HikeObstacleKind.Icicle: Icicle(world, game, e, hasHero, hero); break;
                    case HikeObstacleKind.CrumbleLedge: Crumble(game, ref o, hasHero, hero, dt); break;
                    case HikeObstacleKind.LogRoller: Roller(world, game, ref o, hasHero, hero, dt); break;
                    case HikeObstacleKind.GustVent: Vent(world, game, e, o); break;
                    case HikeObstacleKind.PuffMushroom:
                        if (hasHero && Puff(world, game, ref o)) hero = world.GetComponent<SideScrollerBodyComponent>(game.Player);
                        break;
                }
                world.AddComponent(e, o);
            }
            Logs(world, game, hasHero, dt);
        }

        private static void Icicle(World world, HikeGame game, Entity e, bool hasHero, SideScrollerBodyComponent hero)
        {
            var d = world.GetComponent<DropHazardComponent>(e);
            var body = world.GetComponent<SideScrollerBodyComponent>(e);
            if (d.JustShattered)
            {
                game.Burst(d.ShatterAt, new Color(220, 240, 255), 10, 90f, .45f, 300f, 2f);
                game.Sounds.Play(HikeSound.Break, .5f, 1.4f);
            }
            if (d.State == DropHazardState.Shaking && (int)(d.Timer * 20f) % 4 == 0)
                game.Burst(new Vector2(body.Center.X, body.Pixel.Y), new Color(240, 248, 255), 1, 15f, .3f, 120f, 1.5f);
            if (hasHero && d.Falling && hero.Bounds.Intersects(body.Bounds))
            {
                HikeCritterSystem.HurtHero(world, game, body.Center, HikeCritterRecipes.HitCoinLoss);
                d.State = DropHazardState.Shattered;
                d.Timer = d.RegrowDelay;
                game.Burst(body.Center, new Color(220, 240, 255), 10, 90f, .45f, 300f, 2f);
                world.AddComponent(e, d);
            }
        }

        public static Rectangle CrumbleRect(in HikeObstacleComponent o) =>
            new Rectangle(o.Tile.X * HikeTerrain.TileSize, o.Tile.Y * HikeTerrain.TileSize, HikeTerrain.TileSize, HikeTerrain.TileSize);

        /// <summary>Moss stands on the top of this tile.</summary>
        public static bool StandsOn(in HikeObstacleComponent o, in SideScrollerBodyComponent hero)
        {
            var r = CrumbleRect(o);
            return hero.Grounded && Math.Abs(hero.Bottom - r.Top) <= 1 && hero.Pixel.X + hero.Box.Width > r.Left + 1 && hero.Pixel.X < r.Right - 1;
        }

        private static void Crumble(HikeGame game, ref HikeObstacleComponent o, bool hasHero, SideScrollerBodyComponent hero, float dt)
        {
            o.Timer -= dt;
            switch (o.State)
            {
                case 0:
                    if (hasHero && StandsOn(o, hero))
                    {
                        o.State = 1;
                        o.Timer = HikeObstacleTuning.CrumbleDelay;
                        game.Sounds.Play(HikeSound.Break, .25f, 1.6f);
                    }
                    break;
                case 1:
                    if ((int)(o.Timer * 30f) % 3 == 0)
                        game.Burst(new Vector2(o.Foot.X - 12 + (o.Timer * 97f) % 24, o.Foot.Y + 8), new Color(150, 130, 110), 1, 20f, .4f, 300f, 2f);
                    if (o.Timer <= 0f)
                    {
                        o.State = 2;
                        o.Timer = HikeObstacleTuning.CrumbleGone;
                        game.Terrain.SetTile(o.Tile.X, o.Tile.Y, HikeTile.Air);
                        game.Burst(o.Foot + new Vector2(0, 6), new Color(150, 130, 110), 10, 80f, .5f, 400f, 3f);
                        game.Sounds.Play(HikeSound.Break, .5f, 1.2f);
                    }
                    break;
                case 2:
                    if (o.Timer <= 0f && !(hasHero && hero.Bounds.Intersects(CrumbleRect(o))))
                    {
                        o.State = 0;
                        game.Terrain.SetTile(o.Tile.X, o.Tile.Y, HikeTile.OneWay);
                        o.Anim = .4f; // pops back in
                    }
                    break;
            }
        }

        private static void Roller(World world, HikeGame game, ref HikeObstacleComponent o, bool hasHero, SideScrollerBodyComponent hero, float dt)
        {
            // Only near Moss (and on the title backdrop, never).
            if (!hasHero || Vector2.Distance(hero.Center, o.Foot) > HikeObstacleTuning.LogActiveRange) return;
            o.Timer -= dt;
            if (o.Timer > 0f) return;
            o.Timer = HikeObstacleTuning.LogPeriod;
            int live = 0;
            foreach (var l in world.Query<HikeLogComponent>()) if (world.GetComponent<HikeLogComponent>(l).Roller == o.Tile) live++;
            if (live >= HikeObstacleTuning.LogMax) return;
            SpawnLog(world, o);
            game.Sounds.Play(HikeSound.Break, .3f, .7f);
        }

        /// <summary>Seconds until the next log (0..period), for the tell.</summary>
        public static bool RollerTelling(in HikeObstacleComponent o) => o.Kind == HikeObstacleKind.LogRoller && o.Timer < HikeObstacleTuning.LogTell;

        public static Entity SpawnLog(World world, in HikeObstacleComponent o)
        {
            var box = HikeObstacleTuning.LogBox;
            var e = world.CreateEntity();
            var start = new Point((int)o.Foot.X + o.Direction * 10 - box.Width / 2, (int)o.Foot.Y - box.Height - 1);
            world.AddComponent(e, new SideScrollerBodyComponent(start, box) { Facing = o.Direction });
            world.AddComponent(e, new SideScrollerIntentComponent { MoveX = o.Direction });
            var t = SideScrollerTuning.Walker(HikeObstacleTuning.LogSpeed);
            world.AddComponent(e, new SideScrollerTuningComponent(t));
            world.AddComponent(e, new HikeLogComponent { Life = HikeObstacleTuning.LogLife, Direction = o.Direction, Roller = o.Tile });
            return e;
        }

        private static void Logs(World world, HikeGame game, bool hasHero, float dt)
        {
            foreach (var e in world.Query<HikeLogComponent, SideScrollerBodyComponent>().ToList())
            {
                var log = world.GetComponent<HikeLogComponent>(e);
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                log.Age += dt;
                log.Life -= dt;
                log.Spin += log.Direction * Math.Abs(body.Velocity.X) * dt / 7f;
                bool water = game.Terrain.IsWater(body.Pixel.X + body.Box.Width / 2, body.Pixel.Y + body.Box.Height / 2);
                bool wall = log.Age > .25f && body.Has(SideScrollerEvents.HitWall);
                if (log.Life <= 0f || water || wall || body.Pixel.Y > game.Terrain.Height)
                {
                    game.Burst(body.Center, new Color(150, 100, 60), 8, 70f, .5f, 300f, 2.5f);
                    world.RemoveEntity(e);
                    continue;
                }
                var intent = world.GetComponent<SideScrollerIntentComponent>(e);
                intent.MoveX = log.Direction;
                world.AddComponent(e, intent);
                world.AddComponent(e, log);
                if (!hasHero) continue;
                var hero = world.GetComponent<SideScrollerBodyComponent>(game.Player);
                if (!hero.Bounds.Intersects(body.Bounds)) continue;
                // Landing on a log: a bounce, no harm (jump it).
                if (hero.Velocity.Y > 40f && hero.Bottom <= body.Pixel.Y + 6)
                {
                    hero.Velocity.Y = -HikeTuning.StompBounce * .8f;
                    hero.Remainder.Y = 0f;
                    world.AddComponent(game.Player, hero);
                    continue;
                }
                HikeCritterSystem.HurtHero(world, game, body.Center, HikeCritterRecipes.HitCoinLoss);
            }
        }

        private static void Vent(World world, HikeGame game, Entity e, in HikeObstacleComponent o)
        {
            if (!world.TryGetComponent<ForceZoneComponent>(e, out var zone)) return;
            uint h = (uint)(game.Time * 60f);
            if (zone.IsOn && h % 2 == 0 && game.Particles.Count < 600)
                game.Particles.Add(new HikeParticle
                {
                    Position = o.Foot + new Vector2(o.Direction * 4f, -HikeObstacleTuning.GustHeight / 2 + 6 + (h * 37) % (HikeObstacleTuning.GustHeight - 12)),
                    Velocity = new Vector2(o.Direction * 300f, 0f), Life = .65f, MaxLife = .65f, Size = 2f, Gravity = 0f, Color = new Color(235, 245, 255) * .8f,
                });
            else if (zone.IsWarning && h % 6 == 0)
                game.Burst(o.Foot + new Vector2(o.Direction * 3f, -8 + h % 16), new Color(235, 245, 255), 1, 25f, .35f, 0f, 1.5f);
        }

        /// <summary>The cap rectangle Moss lands on.</summary>
        public static Rectangle PuffCap(in HikeObstacleComponent o) =>
            new Rectangle((int)o.Foot.X - HikeObstacleTuning.PuffCapWidth / 2, (int)o.Foot.Y - HikeObstacleTuning.PuffCapHeight - 4, HikeObstacleTuning.PuffCapWidth, HikeObstacleTuning.PuffCapHeight + 4);

        private static bool Puff(World world, HikeGame game, ref HikeObstacleComponent o)
        {
            var hero = world.GetComponent<SideScrollerBodyComponent>(game.Player);
            if (o.Anim > HikeObstacleTuning.PuffSquash - .15f) return false; // just launched
            if (hero.Velocity.Y <= 30f && !hero.Grounded) return false;
            var feet = new Rectangle(hero.Pixel.X + 2, hero.Bottom - 3, hero.Box.Width - 4, 4);
            if (!feet.Intersects(PuffCap(o))) return false;
            if (hero.Grounded && hero.Velocity.Y <= 30f && !hero.Has(SideScrollerEvents.Landed)) return false;
            Launch(world, game, ref hero);
            o.Anim = HikeObstacleTuning.PuffSquash;
            game.Burst(o.Foot - new Vector2(0, 10), new Color(255, 220, 240), 10, 90f, .5f, 100f, 2.5f);
            game.Sounds.Play(HikeSound.Bonk, .7f, 1.5f);
            return true;
        }

        /// <summary>Shoots Moss up (also cancels a glide or a climb).</summary>
        public static void Launch(World world, HikeGame game, ref SideScrollerBodyComponent hero)
        {
            hero.Velocity.Y = -HikeObstacleTuning.PuffLaunch;
            hero.Remainder.Y = 0f;
            hero.Grounded = false;
            hero.Rising = false;
            hero.Pixel.Y -= 1;
            world.AddComponent(game.Player, hero);
            var moves = world.GetComponent<SideMoveStateComponent>(game.Player);
            if (moves.Move != SideMove.Swim) { moves.Move = SideMove.None; world.AddComponent(game.Player, moves); }
        }
    }
}
