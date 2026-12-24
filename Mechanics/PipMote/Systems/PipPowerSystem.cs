using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.SideScroller.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>
    /// Power-up rules: giving one to Pip (move add-ons, light, glowcaps), knocking it off on a hit (it drops and can be
    /// grabbed back), seed pods (Mote opens them) and pedestals.
    /// </summary>
    public static class PipPowerRules
    {
        /// <summary>Puts <paramref name="power"/> on Pip (replaces the one worn). Owning the add-on = owning the move.</summary>
        public static void Give(World world, PipContext ctx, Entity hero, PipPower power, bool quiet = false)
        {
            var h = world.GetComponent<PipHeroComponent>(hero);
            bool changed = h.Power != power;
            h.Power = power;
            h.PowerHits = PipPowers.Info(power).Hits + (int)PipBadges.Resolve(ctx.Save.BadgesEquipped, PipBadges.Keepsake, 0f);
            h.PowerFlash = power == PipPower.None ? 0f : PipJuice.PowerFlash;
            world.AddComponent(hero, h);
            ApplyComponents(world, hero, power);
            SetGlow(world, ctx, power == PipPower.Firefly);
            if (world.TryGetComponent<LightSourceComponent>(hero, out var light))
            {
                light.Radius = power == PipPower.Firefly ? PipPowers.FireflyLight : PipTuning.HeroLight;
                world.AddComponent(hero, light);
            }
            if (quiet || power == PipPower.None) return;
            var body = world.GetComponent<SideScrollerBodyComponent>(hero);
            var info = PipPowers.Info(power);
            ctx.Audio.Play(PipSound.Coat);
            PipWorld.Popup(world, body.Center - new Vector2(0, 16), info.Name, info.Accent);
            PipWorld.Burst(world, body.Center, info.Main, 18, 110f, 0.6f, 0f);
            PipWorld.Shake(world, PipJuice.PowerShake);
            if (changed) { ctx.StatPowers++; ctx.Barks?.Power(power); }
            Console.WriteLine($"[pip] power {info.Name} in {ctx.Level?.Def.Id} at {ctx.Level?.Time:0.0}s");
        }

        /// <summary>Adds or removes the shared move add-ons for <paramref name="power"/>.</summary>
        public static void ApplyComponents(World world, Entity hero, PipPower power)
        {
            if (power == PipPower.Cape) world.AddComponent(hero, PipPowers.Cape);
            else if (world.HasComponent<SideGlideComponent>(hero)) world.RemoveComponent<SideGlideComponent>(hero);
            if (power == PipPower.Burr) world.AddComponent(hero, PipPowers.Burr);
            else if (world.HasComponent<SideClimbComponent>(hero)) world.RemoveComponent<SideClimbComponent>(hero);
            // A move that belonged to the old power ends (a glide or a climb).
            if (world.TryGetComponent<SideMoveStateComponent>(hero, out var mv) &&
                ((mv.Move == SideMove.Glide && power != PipPower.Cape) || ((mv.Move == SideMove.Climb || mv.Move == SideMove.Vault) && power != PipPower.Burr)))
            {
                SideMoves.SetMove(ref mv, SideMove.None);
                world.AddComponent(hero, mv);
            }
        }

        /// <summary>Glowcaps hold Pip only while the firefly is on.</summary>
        public static void SetGlow(World world, PipContext ctx, bool glow)
        {
            var level = ctx.Level;
            if (level == null || level.Glow == glow) return;
            level.Glow = glow;
            for (int y = 0; y < level.Layout.Height; y++)
                for (int x = 0; x < level.Layout.Width; x++)
                    if (level.Layout.At(x, y) == PipTile.Glowcap) level.Map.Set(x, y, PipLegend.CollisionOf(PipTile.Glowcap, level.RedSolid, glow));
        }

        /// <summary>A hit with a power-up on: the helm cracks first; otherwise the power-up pops off and can be grabbed back.</summary>
        public static bool TakeHit(World world, PipContext ctx, Entity hero)
        {
            var h = world.GetComponent<PipHeroComponent>(hero);
            if (h.Power == PipPower.None) return false;
            var body = world.GetComponent<SideScrollerBodyComponent>(hero);
            var info = PipPowers.Info(h.Power);
            if (h.PowerHits > 1)
            {
                h.PowerHits--;
                world.AddComponent(hero, h);
                PipWorld.Burst(world, body.Center - new Vector2(0, 6), info.Main, 10, 90f);
                PipWorld.Popup(world, body.Center - new Vector2(0, 14), "CRACK", info.Accent);
                return true;
            }
            var lost = h.Power;
            Give(world, ctx, hero, PipPower.None, quiet: true);
            var e = PipLevelBuilder.Pickup(world, PipPickupKind.Power, body.Center - new Vector2(0, 8), (int)lost);
            var p = world.GetComponent<PipPickupComponent>(e);
            p.Velocity = new Vector2(-body.Facing * 70f, -230f);
            p.Life = 0.45f;
            p.Expire = PipPowers.DropGrabTime + 0.45f;
            world.AddComponent(e, p);
            PipWorld.Burst(world, body.Center, info.Main, 14, 120f);
            PipWorld.Popup(world, body.Center - new Vector2(0, 14), "GRAB IT!", info.Accent);
            ctx.Barks?.Say(PipBarks.Dropped);
            return true;
        }

        /// <summary>Mote hit a seed pod: it splits and the power-up drops out.</summary>
        public static bool OpenPod(World world, PipContext ctx, Point tile)
        {
            var level = ctx.Level;
            if (!level.Layout.Pods.TryGetValue(tile, out var power)) return false;
            level.Layout.Set(tile.X, tile.Y, PipTile.Empty);
            level.Map.Set(tile.X, tile.Y, TileCollision.Empty);
            foreach (var e in world.Query<PipPodComponent>().ToList())
            {
                var pod = world.GetComponent<PipPodComponent>(e);
                if (pod.Tile != tile) continue;
                pod.Open = true;
                pod.Regrow = PipPowers.PodRegrow;
                world.AddComponent(e, pod);
            }
            var center = new Vector2(tile.X * 16 + 8, tile.Y * 16 + 8);
            var item = PipLevelBuilder.Pickup(world, PipPickupKind.Power, center, (int)power);
            var p = world.GetComponent<PipPickupComponent>(item);
            p.Velocity = new Vector2(0f, -150f);
            p.Life = 0.3f;
            world.AddComponent(item, p);
            ctx.Audio.Play(PipSound.Prize);
            PipWorld.Burst(world, center, new Color(170, 220, 110), 14, 110f, 0.5f, 300f, 2.5f);
            Console.WriteLine($"[pip] pod {PipPowers.Info(power).Name} opened at {tile}");
            return true;
        }
    }

    /// <summary>Pedestals and pods growing back, dropped power-ups fading, firefly lanterns, the power-up flash timer.</summary>
    public sealed class PipPowerSystem
    {
        private readonly PipContext _ctx;
        public PipPowerSystem(PipContext ctx) { _ctx = ctx; }

        public void Update(World world, float deltaTime)
        {
            var level = _ctx.Level;
            if (level == null || _ctx.Suspended(world) || deltaTime <= 0f) return;
            bool haveHero = PipWorld.TryHero(world, out var hero, out var body);
            var h = haveHero ? world.GetComponent<PipHeroComponent>(hero) : default;
            if (haveHero)
            {
                h.PowerFlash = Math.Max(0f, h.PowerFlash - deltaTime);
                world.AddComponent(hero, h);
            }
            var box = haveHero ? body.Bounds : Rectangle.Empty;
            box.Inflate(3, 3);

            foreach (var e in world.Query<PipPedestalComponent>().ToList())
            {
                var ped = world.GetComponent<PipPedestalComponent>(e);
                if (!ped.Ready)
                {
                    ped.Regrow -= deltaTime;
                    world.AddComponent(e, ped);
                    continue;
                }
                if (!haveHero || h.Dead || h.Power == ped.Power) continue;
                var item = new Rectangle(ped.Tile.X * 16 + 1, ped.Tile.Y * 16 - 6, 14, 18);
                if (!item.Intersects(box)) continue;
                ped.Regrow = PipPowers.PedestalRegrow;
                world.AddComponent(e, ped);
                PipPowerRules.Give(world, _ctx, hero, ped.Power);
            }

            foreach (var e in world.Query<PipPodComponent>().ToList())
            {
                var pod = world.GetComponent<PipPodComponent>(e);
                if (!pod.Open) continue;
                pod.Regrow -= deltaTime;
                var r = new Rectangle(pod.Tile.X * 16, pod.Tile.Y * 16, 16, 16);
                if (pod.Regrow <= 0f && !(haveHero && r.Intersects(body.Bounds)))
                {
                    pod.Open = false;
                    level.Layout.Set(pod.Tile.X, pod.Tile.Y, PipTile.Pod);
                    level.Map.Set(pod.Tile.X, pod.Tile.Y, TileCollision.Solid);
                }
                world.AddComponent(e, pod);
            }

            // The firefly lights lanterns by touch.
            if (haveHero && h.Power == PipPower.Firefly)
                foreach (var e in world.Query<PipLanternComponent>().ToList())
                {
                    var lantern = world.GetComponent<PipLanternComponent>(e);
                    if (lantern.Lit) continue;
                    var r = new Rectangle(lantern.Tile.X * 16 - 6, lantern.Tile.Y * 16 - 6, 28, 28);
                    if (r.Intersects(body.Bounds)) PipMoteSystem.Light(world, _ctx, e);
                }
        }
    }
}
