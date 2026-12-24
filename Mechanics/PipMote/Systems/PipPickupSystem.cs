using System;
using System.Linq;
using ECS_Base.Mechanics.Checkpoints.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>Seeds, sunstones, hearts and the thorn coat: bobbing, popping out of blocks, being collected. Also flag effects.</summary>
    public sealed class PipPickupSystem
    {
        private readonly PipContext _ctx;
        public PipPickupSystem(PipContext ctx) { _ctx = ctx; }

        public void Update(World world, float deltaTime)
        {
            var level = _ctx.Level;
            if (level == null || _ctx.Suspended(world) || deltaTime <= 0f) return;
            bool haveHero = PipWorld.TryHero(world, out var hero, out var body);
            bool live = haveHero && !world.GetComponent<PipHeroComponent>(hero).Dead;
            var heroBox = haveHero ? body.Bounds : Rectangle.Empty;
            heroBox.Inflate(2, 2);
            var grid = level.Map.Grid();
            float magnet = PipBadges.Resolve(_ctx.Save.BadgesEquipped, PipBadges.Magnet, 0f);

            foreach (var e in world.Query<PipPickupComponent>().ToList())
            {
                var p = world.GetComponent<PipPickupComponent>(e);
                p.Bob += deltaTime * 3f;
                if (p.Velocity != Vector2.Zero)
                {
                    p.Velocity.Y += 600f * deltaTime;
                    var next = p.Position + p.Velocity * deltaTime;
                    if (p.Velocity.Y > 0f && grid.IsSolid((int)next.X, (int)next.Y + 5)) { p.Velocity = Vector2.Zero; next.Y = MathF.Floor((next.Y + 5) / 16f) * 16f - 6f; }
                    else if (grid.IsSolid((int)next.X + Math.Sign(p.Velocity.X) * 4, (int)next.Y)) p.Velocity.X = 0f;
                    p.Position = next;
                    if (p.Position.Y > level.Map.PixelHeight + 40) { world.RemoveEntity(e); continue; }
                }
                if (p.Life > 0f) p.Life -= deltaTime;
                if (p.Expire > 0f)
                {
                    p.Expire -= deltaTime;
                    if (p.Expire <= 0f) { PipWorld.Burst(world, p.Position, new Color(230, 230, 230), 8, 50f, 0.4f, -20f); world.RemoveEntity(e); continue; }
                }
                // SEED MAGNET: loose seeds drift to Pip.
                if (magnet > 0f && live && p.Kind == PipPickupKind.Seed && p.Velocity == Vector2.Zero)
                {
                    var to = heroBox.Center.ToVector2() - p.Position;
                    float d = to.Length();
                    if (d < magnet && d > 1f) p.Position += to / d * Math.Min(d, 220f * deltaTime);
                }
                world.AddComponent(e, p);
                if (!live || p.Life > 0f) continue;
                var box = new Rectangle((int)p.Position.X - 5, (int)p.Position.Y - 5, 10, 10);
                if (box.Intersects(heroBox)) Collect(world, _ctx, e, p);
            }
        }

        public static void Collect(World world, PipContext ctx, Entity e, PipPickupComponent p)
        {
            var level = ctx.Level;
            world.RemoveEntity(e);
            switch (p.Kind)
            {
                case PipPickupKind.Seed:
                    {
                        level.Seeds++;
                        int chain = 0;
                        if (PipWorld.TryHero(world, out var sh, out _))
                        {
                            var hh = world.GetComponent<PipHeroComponent>(sh);
                            chain = hh.SeedChainTimer > 0f ? hh.SeedChain + 1 : 0;
                            hh.SeedChain = chain;
                            hh.SeedChainTimer = PipJuice.SeedChainWindow;
                            world.AddComponent(sh, hh);
                        }
                        ctx.Audio.Play(PipSound.Seed, 0.6f, Math.Min(PipJuice.ChainPitchMax, chain * PipJuice.ChainPitchStep));
                        PipWorld.Burst(world, p.Position, new Color(255, 225, 110), 5 + Math.Min(chain, 6), 55f, 0.3f, 0f, 1.5f);
                        if (chain >= 4 && chain % 4 == 0) PipWorld.Popup(world, p.Position - new Vector2(0, 10), $"x{chain + 1}", new Color(255, 225, 110));
                        break;
                    }
                case PipPickupKind.Power:
                    if (PipWorld.TryHero(world, out var ph, out _)) PipPowerRules.Give(world, ctx, ph, (PipPower)p.Index);
                    break;
                case PipPickupKind.Sunstone:
                    level.SunstonesThisRun |= 1 << p.Index;
                    ctx.Audio.Play(PipSound.Sunstone);
                    PipWorld.Burst(world, p.Position, new Color(255, 200, 80), 20, 130f, 0.7f, 40f);
                    PipWorld.Popup(world, p.Position - new Vector2(0, 14), $"SUNSTONE {CountBits(level.SunstonesNow)}/3", new Color(255, 215, 90));
                    HitStop.Trigger(world, 0.06f);
                    Console.WriteLine($"[pip] sunstone {p.Index + 1} in {level.Def.Id} at {level.Time:0.0}s");
                    break;
                case PipPickupKind.Heart:
                    if (PipWorld.TryHero(world, out var hero, out _))
                    {
                        var stats = world.GetComponent<StatsComponent>(hero);
                        stats.Heal(1f);
                        world.AddComponent(hero, stats);
                    }
                    ctx.Audio.Play(PipSound.Heart);
                    PipWorld.Popup(world, p.Position - new Vector2(0, 12), "+1 HEART", new Color(255, 130, 140));
                    break;
                case PipPickupKind.Coat: // round 1-3 thorn coat: now the acorn helm
                    if (PipWorld.TryHero(world, out var h2, out _)) PipPowerRules.Give(world, ctx, h2, PipPower.Helm);
                    break;
            }
        }

        public static int CountBits(int mask)
        {
            int n = 0;
            for (int i = 0; i < 3; i++) if ((mask & (1 << i)) != 0) n++;
            return n;
        }

        /// <summary>Checkpoint callback (shared CheckpointSystem): raise the flag, refill to at least 2 hearts.</summary>
        public static void FlagReached(World world, PipContext ctx, Entity traveller, Entity checkpoint)
        {
            if (!world.TryGetComponent<PipFlagComponent>(checkpoint, out var flag)) return;
            flag.Reached = true;
            world.AddComponent(checkpoint, flag);
            if (ctx.Level != null) ctx.Level.Flag = Math.Max(ctx.Level.Flag, flag.Order);
            ctx.Audio.Play(PipSound.Flag);
            int flagCount = world.Query<PipFlagComponent>().Count();
            if (ctx.Level != null) ctx.Barks?.Flag(ctx.Level.Def.Id, flag.Order, flagCount);
            var at = new Vector2(flag.Tile.X * 16 + 8, flag.Tile.Y * 16 - 20);
            PipWorld.Popup(world, at, "FLAG", new Color(140, 220, 255));
            PipWorld.Burst(world, at, new Color(140, 220, 255), 12, 90f, 0.5f, 0f);
            Console.WriteLine($"[pip] flag {flag.Order} in {ctx.Level?.Def.Id} at {ctx.Level?.Time:0.0}s");
        }
    }
}
