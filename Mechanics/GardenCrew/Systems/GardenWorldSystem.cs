using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Components;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Presentation;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Particles.Systems;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Stats.Components;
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
            UpdateSightings(world);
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
            foreach (var e in world.Query<BridgeComponent>().ToList())
            {
                var site = world.GetComponent<WorkSiteComponent>(e);
                var bridge = world.GetComponent<BridgeComponent>(e);
                if (!site.Done || !world.TryGetEntity(bridge.GapBlockerId, out var gap)) continue;
                var blocker = world.GetComponent<GroundBlockerComponent>(gap);
                if (!blocker.Active) continue;
                blocker.Active = false;
                world.AddComponent(gap, blocker);
                _session.Progress.Set(GardenFlag.BridgeBuilt);
                var p = world.GetComponent<Transform3DComponent>(e).Position;
                Particle3DSystem.Burst(world, p + new Vector3(0f, .5f, 2f), new Color(170, 130, 90), 30, 4f, .8f, .15f);
                GardenSounds.Play(GardenSfx.Treasure, .8f, -.4f);
                _session.Banner("BRIDGE BUILT", "The far bank of the stream is open.", new Color(230, 200, 150));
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
            foreach (var e in world.Query<AreaComponent>())
            {
                var a = world.GetComponent<AreaComponent>(e);
                if (a.Area == GardenArea.Camp || !a.Contains(keeper)) continue;
                if (_session.FirstTime("area-" + a.Area))
                    _session.Banner(AreaName(a.Area), AreaHint(a.Area), new Color(255, 250, 230), 3.5f);
            }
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

        public static string AreaName(GardenArea a) => a switch
        {
            GardenArea.Lawn => "THE LAWN",
            GardenArea.Rockery => "THE ROCKERY",
            GardenArea.Shed => "THE SHED",
            _ => "CAMP",
        };

        private static string AreaHint(GardenArea a) => a switch
        {
            GardenArea.Lawn => "Seeds, twigs and a stream to cross.",
            GardenArea.Rockery => "Stones that sleep, plates and gates.",
            GardenArea.Shed => "Dark inside. Something big lives at the back.",
            _ => string.Empty,
        };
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
