using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Components;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Presentation;
using ECS_Base.Mechanics.Hazard3D.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Particles.Systems;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Systems
{
    /// <summary>
    /// The garden reacting to the swarm: plate gates open while held, cracked walls and the bridge open the way when done,
    /// lit lanterns push back the dark (loot can't be carried through dark ground, gloom moths drop when lit), and
    /// first sightings of areas and creatures show a banner.
    /// </summary>
    public class GardenWorldSystem
    {
        private readonly GardenSession _session;

        public GardenWorldSystem(GardenSession session) { _session = session; }

        public void Update(World world, float deltaTime)
        {
            if (GardenFlow.IsSuspended(world)) return;
            UpdateGates(world, deltaTime);
            UpdateWalls(world, deltaTime);
            UpdateBridge(world);
            UpdateLanterns(world, deltaTime);
            UpdateDarkness(world);
            UpdateSprinklers(world);
            UpdatePuddles(world);
            UpdateBuried(world);
            UpdateScoutMarks(world);
            UpdateSightings(world);
            UpdateFairyLoot(world);
        }

        /// <summary>
        /// The sprinkler: while its valve is held it stays off; otherwise it sprays on its cycle and knocks every helper
        /// that isn't heavy out of its circle (carried loot drops). Golems stand in the spray.
        /// </summary>
        private void UpdateSprinklers(World world)
        {
            foreach (var e in world.Query<SprinklerComponent>().ToList())
            {
                var s = world.GetComponent<SprinklerComponent>(e);
                var cycle = world.GetComponent<TimedCycleComponent>(e);
                bool held = world.TryGetEntity(s.ValveId, out var valve) && world.TryGetComponent<WorkSiteComponent>(valve, out var vs) && vs.Held;
                if (cycle.Held != held)
                {
                    cycle.Held = held;
                    world.AddComponent(e, cycle);
                    if (held && _session.FirstTime("valve")) _session.Banner("WATER OFF", "Keep the valve held down and the sprinkler stays off.", new Color(170, 210, 255));
                }
                if (!cycle.Active) continue;
                var c = world.GetComponent<Transform3DComponent>(e).Position;
                foreach (var m in world.Query<SquadMemberComponent>().ToList())
                {
                    var mm = world.GetComponent<SquadMemberComponent>(m);
                    if (mm.State == SquadState.Knocked || mm.State == SquadState.Thrown) continue;
                    var a = world.GetComponent<SquadAbilitiesComponent>(m);
                    if (a.Can(SquadAbility.Heavy)) continue;
                    var mp = world.GetComponent<Transform3DComponent>(m).Position;
                    float d = SquadRules.DistanceXZ(mp, c);
                    if (d > s.Radius) continue;
                    var outward = new Vector3(mp.X - c.X, 0f, mp.Z - c.Z);
                    if (outward.LengthSquared() < 1e-4f) outward = Vector3.UnitX; else outward.Normalize();
                    mm.State = SquadState.Knocked;
                    mm.Job = SquadJob.None;
                    mm.TargetId = -1;
                    mm.Arrived = false;
                    mm.StateTime = 0f;
                    mm.Velocity = outward * GardenRules.SprinklerKnock + new Vector3(0f, 4.5f, 0f);
                    world.AddComponent(m, mm);
                    if (_session.FirstTime("sprinkler")) _session.Banner("THE SPRINKLER", "The spray knocks light helpers away. Rock golems stand firm. Find the valve.", new Color(170, 210, 255), 6f);
                }
            }
        }

        private void UpdatePuddles(World world)
        {
            foreach (var e in world.Query<PuddleComponent>().ToList())
            {
                var site = world.GetComponent<WorkSiteComponent>(e);
                var blocker = world.GetComponent<GroundBlockerComponent>(e);
                if (!site.Done || !blocker.Active) continue;
                blocker.Active = false;
                world.AddComponent(e, blocker);
                _session.Progress.Set(world.GetComponent<PuddleComponent>(e).Flag);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                Particle3DSystem.Burst(world, p + new Vector3(0f, .3f, 0f), new Color(180, 220, 255), 16, 3f, .6f, .08f);
                GardenSounds.Play(GardenSfx.Splash, .6f, .2f);
                if (_session.FirstTime("puddle")) _session.Banner("PUDDLE SOAKED UP", "Cotton helpers drink up standing water.", new Color(200, 230, 255));
            }
        }

        private void UpdateBuried(World world)
        {
            foreach (var e in world.Query<BuriedComponent>().ToList())
            {
                var site = world.GetComponent<WorkSiteComponent>(e);
                if (!site.Done) continue;
                var b = world.GetComponent<BuriedComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                world.RemoveEntity(e);
                _session.Progress.Set(b.Flag);
                Particle3DSystem.Burst(world, p + new Vector3(0f, .3f, 0f), new Color(120, 90, 60), 20, 3.5f, .6f, .09f);
                GardenSounds.Play(GardenSfx.WallHit, .6f, .3f);
                var def = GardenTreasures.Get(b.TreasureId);
                if (def != null) GardenLayout.SpawnTreasure(world, _session.Progress, def, p);
                else GardenLayout.SpawnLoot(world, p, LootShape.Berry, Math.Max(1, b.LootValue), 2f);
                _session.Banner("DUG UP", def != null ? def.Name : "Something good was buried here.", new Color(220, 190, 140));
            }
        }

        /// <summary>Leaf scouts mark buried spots and treasures they pass on the map.</summary>
        private static void UpdateScoutMarks(World world)
        {
            var scouts = new List<Vector3>();
            foreach (var e in world.Query<SquadMemberComponent>())
                if (world.GetComponent<SquadMemberComponent>(e).Kind == (int)HelperKind.Scout) scouts.Add(world.GetComponent<Transform3DComponent>(e).Position);
            if (scouts.Count == 0) return;
            void Mark(Entity e)
            {
                if (world.HasComponent<MapMarkComponent>(e)) return;
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                foreach (var s in scouts)
                    if (SquadRules.DistanceXZ(s, p) <= GardenRules.ScoutMarkRadius) { world.AddComponent(e, new MapMarkComponent()); return; }
            }
            foreach (var e in world.Query<BuriedComponent>().ToList()) Mark(e);
            foreach (var e in world.Query<TreasureComponent>().ToList()) Mark(e);
        }

        /// <summary>The first fairy loot seen with fairies unlocked: say what it is for (once per save).</summary>
        private void UpdateFairyLoot(World world)
        {
            var p = _session.Progress;
            if (p.Has(GardenFlag.PollenTaught) || !p.IsUnlocked(HelperKind.Fairy)) return;
            Vector3 keeper = Vector3.Zero;
            foreach (var e in world.Query<KeeperComponent>()) keeper = world.GetComponent<Transform3DComponent>(e).Position;
            foreach (var e in world.Query<LootComponent>())
            {
                var shape = world.GetComponent<LootComponent>(e).Shape;
                if (shape != LootShape.Pollen && shape != LootShape.Spore) continue;
                if (SquadRules.DistanceXZ(world.GetComponent<Transform3DComponent>(e).Position, keeper) > 12f) continue;
                p.Set(GardenFlag.PollenTaught);
                _session.Banner(shape == LootShape.Spore ? "GLOW SPORES" : "POLLEN", "Only leaf fairies can lift it. Fairies carry it to the nest and it hatches more fairies.", GardenKinds.Fairy.Color, 7f);
                return;
            }
        }

        private void UpdateGates(World world, float dt)
        {
            foreach (var e in world.Query<PlateGateComponent>().ToList())
            {
                var gate = world.GetComponent<PlateGateComponent>(e);
                bool held = world.TryGetEntity(gate.PlateId, out var plate) && world.TryGetComponent<WorkSiteComponent>(plate, out var site) && site.Held;
                float before = gate.Open;
                gate.Open = MathHelper.Clamp(gate.Open + (held ? 1.6f : -1.2f) * dt, 0f, 1f);
                var blocker = world.GetComponent<GroundBlockerComponent>(e);
                bool active = gate.Open < .6f;
                if (blocker.Active != active)
                {
                    blocker.Active = active;
                    world.AddComponent(e, blocker);
                    GardenSounds.Play(GardenSfx.Gate);
                    if (!active && _session.FirstTime("gate-open")) _session.Banner("GATE OPEN", "It stays open while the plate is held down.", new Color(200, 220, 255));
                }
                if (before != gate.Open) world.AddComponent(e, gate);
            }
        }

        private void UpdateWalls(World world, float dt)
        {
            foreach (var e in world.Query<BreakWallComponent>().ToList())
            {
                var wall = world.GetComponent<BreakWallComponent>(e);
                var site = world.GetComponent<WorkSiteComponent>(e);
                var blocker = world.GetComponent<GroundBlockerComponent>(e);
                wall.Shake = MathF.Max(0f, wall.Shake - dt * 3f);
                if (site.Workers > 0 && !site.Done)
                {
                    wall.Shake = .6f;
                    if (WorldRandom.NextFloat(world) < dt * 6f)
                    {
                        var p = world.GetComponent<Transform3DComponent>(e).Position;
                        Particle3DSystem.Burst(world, p + new Vector3(0f, .8f, 0f), GardenLayout.CrackColor, 2, 2.5f, .4f, .1f);
                        GardenSounds.Play(GardenSfx.WallHit, .4f);
                    }
                }
                if (site.Done && blocker.Active)
                {
                    blocker.Active = false;
                    world.AddComponent(e, blocker);
                    _session.Progress.Set(wall.Flag);
                    GardenFeedback.WallBroken(world, world.GetComponent<Transform3DComponent>(e).Position, wall.Size);
                    _session.Banner("WALL BROKEN", WallText(wall.Flag), new Color(220, 200, 170));
                }
                world.AddComponent(e, wall);
            }
        }

        private static string WallText(GardenFlag flag) => flag switch
        {
            GardenFlag.ShedWallBroken => "The way into the shed is open.",
            GardenFlag.RockGateCrackBroken => "A shortcut between camp and the rockery.",
            GardenFlag.NookWallBroken => "Something shiny was walled in here.",
            GardenFlag.DialRoomWallBroken => "The back room of the shed is open.",
            _ => "The way is open.",
        };

        private void UpdateBridge(World world)
        {
            UpdateDecks(world);
            var terrain = TerrainGround.For(world);
            foreach (var e in world.Query<BridgeComponent>().ToList())
            {
                var site = world.GetComponent<WorkSiteComponent>(e);
                if (!site.Done || GardenMap.BridgeBuilt(terrain)) continue;
                // The deck makes the ditch walkable: the navigation grid rebuilds from the terrain's new version.
                terrain?.SetDeck(GardenMap.BridgeDeck, true);
                _session.Progress.Set(GardenFlag.BridgeBuilt);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                Particle3DSystem.Burst(world, p + new Vector3(0f, .5f, 4f), new Color(170, 130, 90), 30, 4f, .8f, .15f);
                GardenSounds.Play(GardenSfx.Treasure, .8f, -.4f);
                HitStop.Trigger(world, .08f, .3f);
                _session.Banner("BRIDGE BUILT", "The far side of the ditch is open: the hill and the pond.", new Color(230, 200, 150));
            }
        }

        /// <summary>Decks that open when their build site is done or their wall is broken (the hose bridge, the roots).</summary>
        private void UpdateDecks(World world)
        {
            var terrain = TerrainGround.For(world);
            if (terrain == null) return;
            foreach (var e in world.Query<DeckOpenerComponent>().ToList())
            {
                var d = world.GetComponent<DeckOpenerComponent>(e);
                bool done = world.TryGetComponent<WorkSiteComponent>(e, out var site) && site.Done;
                var deck = terrain.Deck(d.Deck);
                if (!done || deck == null || deck.Enabled) continue;
                terrain.SetDeck(d.Deck, true);
                _session.Progress.Set(d.Flag);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                Particle3DSystem.Burst(world, p + new Vector3(0f, .5f, 0f), new Color(170, 200, 140), 24, 4f, .8f, .12f);
                GardenSounds.Play(GardenSfx.Treasure, .7f, -.3f);
                HitStop.Trigger(world, .06f, .3f);
                if (!string.IsNullOrEmpty(d.Banner)) _session.Banner(d.Banner, d.Body, new Color(200, 230, 170));
            }
        }

        private void UpdateLanterns(World world, float dt)
        {
            foreach (var e in world.Query<LanternComponent>().ToList())
            {
                var l = world.GetComponent<LanternComponent>(e);
                var site = world.GetComponent<WorkSiteComponent>(e);
                if (site.Done && !l.Lit)
                {
                    l.Lit = true;
                    _session.Progress.Set(l.Flag);
                    var p = world.GetComponent<Transform3DComponent>(e).Position;
                    Particle3DSystem.Burst(world, p + new Vector3(0f, 1.6f, 0f), new Color(255, 236, 150), 24, 3f, 1f, .1f, 2f, 1f, 1f);
                    GardenSounds.Play(GardenSfx.Lantern);
                    if (_session.FirstTime("lantern")) _session.Banner("LANTERN LIT", "Loot can be carried through lit ground.", new Color(255, 236, 150));
                }
                l.Glow = MathHelper.Lerp(l.Glow, l.Lit ? 1f : MathHelper.Clamp(site.Progress, 0f, 1f) * .6f, 1f - MathF.Exp(-4f * dt));
                world.AddComponent(e, l);
            }
        }

        private static void UpdateDarkness(World world)
        {
            var lights = GardenLight.Collect(world);
            foreach (var e in world.Query<CarryableComponent>().ToList())
            {
                var c = world.GetComponent<CarryableComponent>(e);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                bool dark = GardenLight.IsDark(world, p, lights);
                if (c.Stalled != dark) { c.Stalled = dark; world.AddComponent(e, c); }
            }
            foreach (var e in world.Query<GardenCreatureComponent>().ToList())
            {
                var gc = world.GetComponent<GardenCreatureComponent>(e);
                if (gc.Kind != CreatureKind.GloomMoth || gc.Dead || !world.TryGetComponent<CreatureComponent>(e, out var c)) continue;
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                bool lit = !GardenLight.IsDark(world, p, lights);
                if (c.Asleep != lit) { c.Asleep = lit; world.AddComponent(e, c); }
            }
        }

        private void UpdateSightings(World world)
        {
            Vector3 keeper = Vector3.Zero;
            bool found = false;
            foreach (var e in world.Query<KeeperComponent>()) { keeper = world.GetComponent<Transform3DComponent>(e).Position; found = true; break; }
            if (!found) return;
            var region = GardenMap.RegionAt(keeper);
            if (region.Area != GardenArea.Camp && _session.FirstTime("area-" + region.Area))
                _session.Banner(region.Name, region.Hint, new Color(255, 250, 230), 3.5f);
            _session.Progress.Visit(region.Area);
            foreach (var e in world.Query<GardenCreatureComponent>())
            {
                var gc = world.GetComponent<GardenCreatureComponent>(e);
                if (gc.Dead) continue;
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                if (SquadRules.DistanceXZ(p, keeper) > 9f) continue;
                if (_session.FirstTime("creature-" + gc.Kind))
                    _session.Banner(GardenCreatures.NameOf(gc.Kind), GardenCreatures.HintOf(gc.Kind), new Color(255, 140, 130), 5f);
            }
        }

        public static string AreaName(GardenArea a)
        {
            foreach (var r in GardenMap.Regions) if (r.Area == a) return r.Name;
            return "CAMP";
        }
    }

    /// <summary>Light and dark ground: lit lanterns, skylight pools and leaf fairies light the dark zones.</summary>
    public static class GardenLight
    {
        public static List<(Vector3 P, float R)> Collect(World world)
        {
            var lights = new List<(Vector3, float)>();
            foreach (var e in world.Query<LanternComponent>())
                if (world.GetComponent<LanternComponent>(e).Lit) lights.Add((world.GetComponent<Transform3DComponent>(e).Position, GardenRules.LanternRadius));
            foreach (var e in world.Query<LightPoolComponent>())
                lights.Add((world.GetComponent<Transform3DComponent>(e).Position, world.GetComponent<LightPoolComponent>(e).Radius));
            foreach (var e in world.Query<SquadMemberComponent>())
                if (world.GetComponent<SquadMemberComponent>(e).Kind == (int)HelperKind.Fairy)
                    lights.Add((world.GetComponent<Transform3DComponent>(e).Position, GardenRules.FairyLightRadius));
            foreach (var e in world.Query<LootComponent>())
                if (world.GetComponent<LootComponent>(e).Shape == LootShape.Spore)
                    lights.Add((world.GetComponent<Transform3DComponent>(e).Position, GardenRules.SporeLightRadius));
            return lights;
        }

        public static bool InDarkZone(World world, Vector3 p)
        {
            foreach (var e in world.Query<DarkZoneComponent>())
                if (world.GetComponent<DarkZoneComponent>(e).Contains(p)) return true;
            return false;
        }

        public static bool IsDark(World world, Vector3 p, List<(Vector3 P, float R)> lights = null)
        {
            if (!InDarkZone(world, p)) return false;
            lights ??= Collect(world);
            foreach (var (lp, r) in lights)
                if (SquadRules.DistanceXZ(lp, p) <= r) return false;
            return true;
        }
    }
}
