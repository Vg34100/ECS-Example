using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.PixelPlatformer.Components;
using ECS_Base.Mechanics.PixelPlatformer.Data;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>Builds a Highpine world from the terrain markers and a save: NPCs, critters, pickups, campfires, the hero.</summary>
    public static class HikeWorldBuilder
    {
        public static void Populate(World world, HikeGame game)
        {
            var p = game.Progress;
            foreach (var key in p.Broken)
            {
                var parts = key.Split(',');
                if (parts.Length == 2 && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y)) game.Terrain.Break(x, y);
            }

            foreach (var spot in game.Terrain.Markers)
            {
                switch (spot.Kind)
                {
                    case HikeMarker.Npc:
                    {
                        var e = world.CreateEntity();
                        world.AddComponent(e, new HikeNpcComponent { Id = spot.Char - '0', Foot = spot.Foot, Facing = -1 });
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
                        if (p.Collected.Contains(spot.Id)) break;
                        if (spot.Kind == HikeMarker.Spool && (p.Has(HikeFlags.SpoolCarried) || p.Has(HikeFlags.SpoolDelivered))) break;
                        if (spot.Kind == HikeMarker.Kite && (p.Has(HikeFlags.KiteCarried) || p.Has(HikeFlags.KiteDelivered))) break;
                        if (spot.Kind == HikeMarker.Charm && p.HasGear(MoveAbility.Dash)) break;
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
            world.AddComponent(e, new PixelBodyComponent(start, box));
            ApplyMotion(world, e, kind, spot);
            return e;
        }

        public static void ApplyMotion(World world, Entity e, HikeCritterKind kind, HikeMarkerSpot spot)
        {
            switch (kind)
            {
                case HikeCritterKind.Moth:
                    world.AddComponent(e, new PixelFlyerComponent { Home = spot.Center, RadiusX = 40f, RadiusY = 14f, Speed = .9f, Phase = spot.Tile.Y, ChaseRange = 70f, ChaseSpeed = 55f });
                    break;
                case HikeCritterKind.Hopper:
                    world.AddComponent(e, new PixelWalkerComponent { Gravity = 900f, MaxFall = 300f, HopSpeedY = 230f, HopSpeedX = 70f, HopEvery = 1.4f, HopTimer = 1f, AggroRange = 90f, TurnAtLedges = true, Direction = -1 });
                    break;
                case HikeCritterKind.Crab:
                    world.AddComponent(e, new PixelWalkerComponent { Speed = 22f, Gravity = 900f, MaxFall = 300f, TurnAtLedges = true, Direction = 1 });
                    break;
                default:
                    world.AddComponent(e, new PixelWalkerComponent { Speed = 30f, Gravity = 900f, MaxFall = 300f, TurnAtLedges = true, Direction = -1 });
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
            var body = new PixelBodyComponent(new Point((int)foot.X - box.Width / 2, (int)foot.Y - box.Height), box);
            // Never start inside terrain (the old prototype spawned inside the first hill).
            var grid = game.Terrain.Grid;
            var at = body.Position;
            for (int k = 0; k < 64 && ECS_Base.Mechanics.PixelTerrain.Systems.PixelMover.Overlaps(grid, at, box); k++) at.Y--;
            body.Position = at;
            world.AddComponent(e, body);
            world.AddComponent(e, new PixelPlatformerComponent(HikeTuning.Hero, game.Progress.Abilities));
            world.AddComponent(e, new PlatformerIntentComponent());
            var stamina = new StaminaComponent(game.Progress.Segments, HikeTuning.StaminaPerSegment, HikeTuning.StaminaRecharge);
            world.AddComponent(e, stamina);
            world.AddComponent(e, new SafeGroundComponent { Position = body.Position, Valid = true });
            world.AddComponent(e, new HikePlayerComponent());
            game.Player = e;
            game.Camera = body.Center;
            game.CameraSnap = true;
            return e;
        }

        /// <summary>After the save changed (gear, seeds): the motor and stamina follow it.</summary>
        public static void SyncPlayerToProgress(World world, HikeGame game)
        {
            if (!game.HasPlayer) return;
            var motor = world.GetComponent<PixelPlatformerComponent>(game.Player);
            motor.Abilities = game.Progress.Abilities;
            world.AddComponent(game.Player, motor);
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
