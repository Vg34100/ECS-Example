using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>Builds a Highpine world from the terrain markers and a save: NPCs, critters, pickups, campfires, the hero.</summary>
    public static partial class HikeWorldBuilder
    {
        public static void Populate(World world, HikeGame game)
        {
            var p = game.Progress;
            foreach (var key in p.Broken)
            {
                var parts = key.Split(',');
                if (parts.Length == 2 && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y)) game.Terrain.Break(x, y);
            }
            if (p.Has(HikeShops.GateKeyFlag)) HikeFlowSystem.OpenGates(world, game);

            foreach (var spot in game.Terrain.Markers)
            {
                switch (spot.Kind)
                {
                    case HikeMarker.Npc:
                    {
                        var e = world.CreateEntity();
                        world.AddComponent(e, new HikeNpcComponent { Id = HikeLegend.NpcId(spot.Char), Foot = spot.Foot, Facing = -1 });
                        break;
                    }
                    case HikeMarker.Bench:
                    {
                        var e = world.CreateEntity();
                        world.AddComponent(e, new HikeCampfireComponent { Id = spot.Id, Name = HikeContent.CampfireName(spot), Foot = spot.Foot });
                        break;
                    }
                    case HikeMarker.Coin:
                    case HikeMarker.Seed:
                    case HikeMarker.Spool:
                    case HikeMarker.Kite:
                    case HikeMarker.Charm:
                    case HikeMarker.Bell:
                    case HikeMarker.Bee:
                    case HikeMarker.Cache:
                    case HikeMarker.Fossil:
                    case HikeMarker.Lens:
                        if (p.Collected.Contains(spot.Id)) break;
                        if (spot.Kind == HikeMarker.Fossil && p.Has(HikeFlags.FossilsDone)) break;
                        if (spot.Kind == HikeMarker.Lens && p.Has(HikeFlags.LensesDone)) break;
                        if (spot.Kind == HikeMarker.Bell && (p.Has(HikeFlags.BellCarried) || p.Has(HikeFlags.BellDelivered))) break;
                        if (spot.Kind == HikeMarker.Bee && p.Has(HikeFlags.BeesDelivered)) break;
                        if (spot.Kind == HikeMarker.Spool && (p.Has(HikeFlags.SpoolCarried) || p.Has(HikeFlags.SpoolDelivered))) break;
                        if (spot.Kind == HikeMarker.Kite && (p.Has(HikeFlags.KiteCarried) || p.Has(HikeFlags.KiteDelivered))) break;
                        if (spot.Kind == HikeMarker.Charm && p.HasGear(HikeGear.Dash)) break;
                        {
                            var e = world.CreateEntity();
                            world.AddComponent(e, new HikePickupComponent { Kind = spot.Kind, Id = spot.Id, Center = spot.Center, Bob = spot.Tile.X * .7f });
                        }
                        break;
                    case HikeMarker.Beetle:
                    case HikeMarker.Hopper:
                    case HikeMarker.Moth:
                    case HikeMarker.Crab:
                        SpawnCritter(world, spot);
                        break;
                }
            }
        }

        public static HikeCritterKind CritterKind(HikeMarker marker) => marker switch
        {
            HikeMarker.Hopper => HikeCritterKind.Hopper,
            HikeMarker.Moth => HikeCritterKind.Moth,
            HikeMarker.Crab => HikeCritterKind.Crab,
            _ => HikeCritterKind.Beetle,
        };

        public static PixelHitbox CritterBox(HikeCritterKind kind) => kind switch
        {
            HikeCritterKind.Hopper => new PixelHitbox(12, 10, 1, 0),
            HikeCritterKind.Moth => new PixelHitbox(12, 10, 2, 2),
            HikeCritterKind.Crab => new PixelHitbox(16, 11, 2, 0),
            _ => new PixelHitbox(14, 9, 2, 0),
        };

        public static Entity SpawnCritter(World world, HikeMarkerSpot spot)
        {
            var kind = CritterKind(spot.Kind);
            var box = CritterBox(kind);
            var foot = spot.Foot;
            var e = world.CreateEntity();
            var start = kind == HikeCritterKind.Moth
                ? new Point((int)spot.Center.X - box.Width / 2, (int)spot.Center.Y - box.Height / 2)
                : new Point((int)foot.X - box.Width / 2, (int)foot.Y - box.Height);
            world.AddComponent(e, new HikeCritterComponent { Kind = kind, Home = start, Anim = spot.Tile.X * .37f });
            world.AddComponent(e, new SideScrollerBodyComponent(start, box) { Facing = -1 });
            world.AddComponent(e, new SideScrollerIntentComponent());
            ApplyMotion(world, e, kind, spot);
            return e;
        }

        /// <summary>Critters run on the shared side-scroller AI: patrol walkers, a hopper, a sine flyer (numbers in <see cref="HikeTuning"/>).</summary>
        public static void ApplyMotion(World world, Entity e, HikeCritterKind kind, HikeMarkerSpot spot)
        {
            switch (kind)
            {
                case HikeCritterKind.Moth:
                {
                    var body = world.GetComponent<SideScrollerBodyComponent>(e);
                    body.GravityScale = 0f;
                    world.AddComponent(e, body);
                    world.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(0f)));
                    world.AddComponent(e, new SineFlyerComponent(new Vector2(body.Pixel.X, body.Pixel.Y), new Vector2(40f, 14f), .9f, spot.Tile.Y));
                    break;
                }
                case HikeCritterKind.Hopper:
                {
                    var t = SideScrollerTuning.Walker(70f);
                    t.JumpSpeed = 230f;
                    t.Gravity = 900f;
                    t.JumpCutMultiplier = 1f;
                    world.AddComponent(e, new SideScrollerTuningComponent(t));
                    world.AddComponent(e, new HopperComponent(1.4f, 90f, .3f, (spot.Tile.X % 5) * .1f));
                    break;
                }
                case HikeCritterKind.Crab:
                    world.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(22f)));
                    world.AddComponent(e, new PatrolWalkerComponent(1, true));
                    break;
                default:
                    world.AddComponent(e, new SideScrollerTuningComponent(SideScrollerTuning.Walker(30f)));
                    world.AddComponent(e, new PatrolWalkerComponent(-1, true));
                    break;
            }
        }

        /// <summary>Where a loaded game wakes: the last campfire rested at, else the spawn marker.</summary>
        public static Vector2 WakePoint(HikeGame game)
        {
            if (!string.IsNullOrEmpty(game.Progress.LastCampfire) && game.Spots.TryGetValue(game.Progress.LastCampfire, out var fire))
                return fire.Foot + new Vector2(14f, 0f);
            foreach (var spot in game.Terrain.Markers) if (spot.Kind == HikeMarker.Spawn) return spot.Foot;
            return new Vector2(200f, 1500f);
        }

        public static Entity SpawnPlayer(World world, HikeGame game, Vector2 foot)
        {
            var box = HikeTuning.HeroBox;
            var e = world.CreateEntity();
            var body = new SideScrollerBodyComponent(new Point((int)foot.X - box.Width / 2, (int)foot.Y - box.Height), box);
            // Never start inside terrain (the old prototype spawned inside the first hill).
            var grid = game.Terrain.Grid;
            for (int k = 0; k < 64 && ECS_Base.Mechanics.PixelTerrain.Systems.PixelMover.Overlaps(grid, body.Pixel, box); k++) body.Pixel.Y--;
            world.AddComponent(e, body);
            world.AddComponent(e, new SideScrollerIntentComponent());
            world.AddComponent(e, new SideScrollerTuningComponent(HikeTuning.Hero));
            world.AddComponent(e, new SideMoveIntentComponent());
            world.AddComponent(e, new SideMoveStateComponent());
            var stamina = new StaminaComponent(game.Progress.Segments, HikeTuning.StaminaPerSegment, HikeTuning.StaminaRecharge);
            world.AddComponent(e, stamina);
            world.AddComponent(e, HikeTuning.MoveStamina);
            world.AddComponent(e, new SideSafeGroundComponent { Pixel = body.Pixel, Valid = true });
            world.AddComponent(e, new HikePlayerComponent());
            game.Player = e;
            SyncGear(world, e, game.Progress.Abilities);
            game.Camera = body.Center;
            game.CameraSnap = true;
            return e;
        }

        /// <summary>Gear = move components on the hero (owning the claws = owning <see cref="SideClimbComponent"/>).</summary>
        public static void SyncGear(World world, Entity e, HikeGear gear)
        {
            static void Set<T>(World w, Entity en, bool on, T value) where T : struct
            {
                if (on) { if (!w.HasComponent<T>(en)) w.AddComponent(en, value); }
                else if (w.HasComponent<T>(en)) w.RemoveComponent<T>(en);
            }
            Set(world, e, (gear & HikeGear.Climb) != 0, HikeTuning.Claws);
            Set(world, e, (gear & HikeGear.Glide) != 0, HikeTuning.Cape);
            Set(world, e, (gear & HikeGear.Dash) != 0, HikeTuning.Charm);
            Set(world, e, (gear & HikeGear.Pound) != 0, HikeTuning.Boots);
            Set(world, e, (gear & HikeGear.Swim) != 0, HikeTuning.Goggles);
        }

        /// <summary>After the save changed (gear, seeds): the moves and stamina follow it.</summary>
        public static void SyncPlayerToProgress(World world, HikeGame game)
        {
            if (!game.HasPlayer) return;
            SyncGear(world, game.Player, game.Progress.Abilities);
            var stamina = world.GetComponent<StaminaComponent>(game.Player);
            if (stamina.SegmentCount != game.Progress.Segments)
            {
                stamina.SegmentCount = game.Progress.Segments;
                stamina.CurrentStamina = stamina.TotalMaxStamina;
                world.AddComponent(game.Player, stamina);
            }
        }
    }
}
