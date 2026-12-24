using System;
using System.Linq;
using ECS_Base.Mechanics.Audio.Components;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Checkpoints.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Companion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>Turns a <see cref="PipLevelDef"/> into entities: map, hero, Mote, pickups, enemies, flags, movers, wind, lights.</summary>
    public static class PipLevelBuilder
    {
        public const int TS = PipLegend.TileSize;

        public static PipLevelState Build(World world, PipContext ctx, PipLevelDef def, int startFlag = 0)
        {
            var layout = PipLegend.Parse(def.Rows);
            var level = new PipLevelState
            {
                Def = def,
                Layout = layout,
                Map = PipLegend.BuildCollision(layout, true),
            };
            var record = ctx.Save.Levels.TryGetValue(def.Id, out var r) ? r : null;
            level.SunstonesBefore = record?.Sunstones ?? 0;
            ctx.Level = level;

            var holder = world.CreateEntity();
            world.AddComponent(holder, new SideScrollerLevelComponent(level.Map));
            world.AddComponent(holder, new MusicCueComponent(def.Music, 0.5f));
            if (def.Dark)
                world.AddComponent(holder, new DarknessComponent(0.94f, viewerRadius: 0f, viewerMaxDarkness: 0.6f, tint: new Color(6, 4, 14), cellSize: 8f));

            var camera = world.CreateEntity();
            world.AddComponent(camera, new CameraComponent(Vector2.Zero, zoom: PipCamera.Zoom));
            world.AddComponent(camera, new CameraShakeComponent(maxOffset: 5f, decayRate: 2.8f));
            world.AddComponent(camera, new FixedCameraZoomComponent());

            Point start = Point.Zero;
            var flags = layout.Spawns.Where(s => s.Kind == PipSpawn.Flag).OrderBy(s => s.Tile.X + s.Tile.Y * 0.001f).ToList();
            foreach (var s in layout.Spawns)
            {
                var px = new Vector2(s.Tile.X * TS, s.Tile.Y * TS);
                var center = px + new Vector2(TS / 2f);
                switch (s.Kind)
                {
                    case PipSpawn.Start: start = s.Tile; break;
                    case PipSpawn.Seed: Pickup(world, PipPickupKind.Seed, center, 0); level.SeedsTotal++; break;
                    case PipSpawn.Sunstone:
                        {
                            var e = Pickup(world, PipPickupKind.Sunstone, center, s.Index);
                            var p = world.GetComponent<PipPickupComponent>(e);
                            p.Found = (level.SunstonesBefore & (1 << s.Index)) != 0;
                            world.AddComponent(e, p);
                            break;
                        }
                    case PipSpawn.Heart: Pickup(world, PipPickupKind.Heart, center, 0); break;
                    case PipSpawn.Coat: Pickup(world, PipPickupKind.Coat, center, 0); break;
                    case PipSpawn.Goal:
                    case PipSpawn.SecretGoal:
                        {
                            var e = world.CreateEntity();
                            world.AddComponent(e, new PipGoalComponent { Tile = s.Tile, Secret = s.Kind == PipSpawn.SecretGoal });
                            break;
                        }
                    case PipSpawn.Sign:
                        {
                            var e = world.CreateEntity();
                            string text = s.Index < def.Signs.Count ? def.Signs[s.Index] : "";
                            world.AddComponent(e, new PipSignComponent { Tile = s.Tile, Text = text });
                            break;
                        }
                    case PipSpawn.Npc:
                        {
                            var e = world.CreateEntity();
                            string name = s.Index < def.Talks.Count && def.Talks[s.Index].Length > 0 ? def.Talks[s.Index][0].Speaker : "";
                            world.AddComponent(e, new PipNpcComponent { Tile = s.Tile, TalkIndex = s.Index, Name = name });
                            break;
                        }
                    case PipSpawn.Beetle: PipEnemies.Spawn(world, PipEnemyKind.Beetle, s.Tile, s.Index); break;
                    case PipSpawn.Spikeshell: PipEnemies.Spawn(world, PipEnemyKind.Spikeshell, s.Tile, s.Index); break;
                    case PipSpawn.Hopper: PipEnemies.Spawn(world, PipEnemyKind.Hopper, s.Tile, s.Index); break;
                    case PipSpawn.Flitter: PipEnemies.Spawn(world, PipEnemyKind.Flitter, s.Tile, s.Index); break;
                    case PipSpawn.Spitter: PipEnemies.Spawn(world, PipEnemyKind.Spitter, s.Tile, s.Index); break;
                    case PipSpawn.Roller: PipEnemies.Spawn(world, PipEnemyKind.Roller, s.Tile, s.Index); break;
                    case PipSpawn.Boss: PipBoss.Spawn(world, level, s.Tile); break;
                    case PipSpawn.CeilingStone: break; // round 4: the ceiling stones are gone (THORNBACK rework)
                    case PipSpawn.Pedestal:
                        {
                            var e = world.CreateEntity();
                            world.AddComponent(e, new PipPedestalComponent { Tile = s.Tile, Power = (PipPower)s.Index });
                            level.PowerUps++;
                            break;
                        }
                }
            }

            foreach (var (tile, power) in layout.Pods)
            {
                var e = world.CreateEntity();
                world.AddComponent(e, new PipPodComponent { Tile = tile, Power = power });
                level.PowerUps++;
            }

            // Lantern tiles become entities (they light up when Mote touches them).
            for (int y = 0; y < layout.Height; y++)
                for (int x = 0; x < layout.Width; x++)
                    if (layout.At(x, y) == PipTile.Lantern)
                    {
                        var e = world.CreateEntity();
                        world.AddComponent(e, new PipLanternComponent { Tile = new Point(x, y), Flicker = (x * 7 + y * 3) % 10 / 10f });
                        world.AddComponent(e, new PositionComponent { Value = new Vector2(x * TS + TS / 2f, y * TS + TS / 2f) });
                    }

            // Checkpoint flags: the shared Checkpoints mechanic tracks them (a column above the flag tile).
            for (int i = 0; i < flags.Count; i++)
            {
                var f = flags[i];
                var e = world.CreateEntity();
                var area = new Rectangle(f.Tile.X * TS - 4, (f.Tile.Y - 4) * TS, TS + 8, TS * 5);
                world.AddComponent(e, new CheckpointComponent(area, RespawnFor(f.Tile), i + 1));
                world.AddComponent(e, new PipFlagComponent { Tile = f.Tile, Order = i + 1 });
            }

            foreach (var m in def.Movers)
            {
                var e = world.CreateEntity();
                var size = new Point(m.Width * TS, m.OneWay ? 6 : 8);
                world.AddComponent(e, new MovingSolidComponent(new Vector2(m.From.X * TS, m.From.Y * TS), new Vector2(m.To.X * TS, m.To.Y * TS), size, m.Period, m.Phase, m.OneWay));
            }
            foreach (var w in def.Winds)
            {
                var e = world.CreateEntity();
                var area = new Rectangle(w.Tiles.X * TS, w.Tiles.Y * TS, w.Tiles.Width * TS, w.Tiles.Height * TS);
                world.AddComponent(e, new ForceZoneComponent(area, w.Push, w.Period, w.OnFraction, w.Phase, warning: 0.8f));
            }

            // Hero
            Point spawnPixel = RespawnFor(start).ToPoint();
            int startOrder = 0;
            if (startFlag > 0 && startFlag <= flags.Count)
            {
                spawnPixel = RespawnFor(flags[startFlag - 1].Tile).ToPoint();
                startOrder = startFlag;
            }
            var hero = world.CreateEntity();
            var body = new SideScrollerBodyComponent(spawnPixel, new PixelHitbox(PipTuning.HeroWidth, PipTuning.HeroHeight, 1, 1));
            world.AddComponent(hero, body);
            world.AddComponent(hero, new SideScrollerIntentComponent());
            world.AddComponent(hero, new SideScrollerTuningComponent(PipBadges.Apply(PipTuning.Hero, ctx.Save.BadgesEquipped)));
            world.AddComponent(hero, new SideMoveIntentComponent());
            world.AddComponent(hero, new SideMoveStateComponent());
            world.AddComponent(hero, PipTuning.Dive);
            world.AddComponent(hero, PipTuning.Slide);
            world.AddComponent(hero, PipTuning.Pound);
            world.AddComponent(hero, new PositionComponent { Value = new Vector2(spawnPixel.X, spawnPixel.Y) });
            world.AddComponent(hero, new ColliderComponent(new Rectangle(0, 0, PipTuning.HeroWidth, PipTuning.HeroHeight), ColliderComponent.ColliderType.Dynamic));
            int maxHealth = def.Hearts > 0 ? def.Hearts : PipBadges.MaxHealth(ctx.Save.BadgesEquipped);
            level.TimeLimit = def.TimeLimit;
            world.AddComponent(hero, new StatsComponent(maxHealth) { InvulnerableOverride = ctx.Scenario.Invincible });
            world.AddComponent(hero, new PipHeroComponent { PreviousBottom = spawnPixel.Y + PipTuning.HeroHeight });
            world.AddComponent(hero, new RespawnPointComponent(new Vector2(spawnPixel.X, spawnPixel.Y), startOrder));
            world.AddComponent(hero, new LightSourceComponent(PipTuning.HeroLight, 0.85f, 0.4f));
            world.AddComponent(hero, new ECS_Base.Mechanics.Input.Components.PlayerSlotComponent(0));
            // Start power-up: footage key, or the one picked at the Mossy Inn (used up by entering a level).
            var startPower = ctx.Scenario.Power != PipPower.None ? ctx.Scenario.Power : (PipPower)ctx.Save.InnPower;
            if (!def.Boss && startPower != PipPower.None)
            {
                PipPowerRules.Give(world, ctx, hero, startPower, quiet: true);
                ctx.Save.InnPower = 0;
            }
            level.Flag = startOrder;
            if (startOrder > 0)
                foreach (var fe in world.Query<PipFlagComponent>().ToList())
                {
                    var flag = world.GetComponent<PipFlagComponent>(fe);
                    if (flag.Order <= startOrder) { flag.Reached = true; world.AddComponent(fe, flag); }
                    var cp = world.GetComponent<CheckpointComponent>(fe);
                    if (cp.Order <= startOrder) { cp.Reached = true; world.AddComponent(fe, cp); }
                }

            var mote = world.CreateEntity();
            world.AddComponent(mote, new PipPartnerComponent { Slot = 0, Partner = PipPartners.Mote.Id, OwnerSlot = 0 });
            var heroCenter = new Vector2(spawnPixel.X + PipTuning.HeroWidth / 2f, spawnPixel.Y + PipTuning.HeroHeight / 2f);
            world.AddComponent(mote, new CompanionComponent(heroCenter + new Vector2(-12, -10), PipBadges.Resolve(ctx.Save.BadgesEquipped, PipBadges.Toss, PipTuning.MoteRange), PipTuning.MoteThrowSpeed, PipTuning.MoteReturnSpeed, new Vector2(-12, -12)));
            world.AddComponent(mote, new CompanionIntentComponent());
            world.AddComponent(mote, new PositionComponent { Value = heroCenter });
            world.AddComponent(mote, new LightSourceComponent(PipTuning.MoteLight, 1f, 0.5f));

            PipCamera.Snap(world, level, heroCenter);
            return level;
        }

        /// <summary>Hero top-left when standing on the tile below <paramref name="tile"/>.</summary>
        public static Vector2 RespawnFor(Point tile) =>
            new Vector2(tile.X * TS + (TS - PipTuning.HeroWidth) / 2, (tile.Y + 1) * TS - PipTuning.HeroHeight);

        public static Entity Pickup(World world, PipPickupKind kind, Vector2 center, int index)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new PipPickupComponent { Kind = kind, Position = center, Index = index, Bob = (center.X * 0.05f) % 6.28f });
            return e;
        }
    }
}
