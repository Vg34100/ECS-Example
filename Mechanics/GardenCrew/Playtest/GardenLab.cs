using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Components;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Playtest
{
    /// <summary>
    /// The helper lab (scenario <c>lab:helpers</c>): all six helper types stand in a row in front of the keeper (one each,
    /// facing the camera), the keeper's squad has two of each, and one job per type waits further on: a seed (carrier bug),
    /// a cracked wall (rock golem), pollen (leaf fairy), a snap bulb (red helper, from range), a puddle (cotton helper),
    /// a buried spot (leaf scout). The round-4 helpers are not in the garden yet: this is where their jobs run.
    /// </summary>
    public static class GardenLab
    {
        /// <summary>Job targets by helper type, in the order the lab bot works them.</summary>
        public static readonly List<(HelperKind Kind, int TargetId)> Jobs = new List<(HelperKind, int)>();

        public static readonly HelperKind[] Order = { HelperKind.Carrier, HelperKind.Golem, HelperKind.Fairy, HelperKind.Ranger, HelperKind.Cotton, HelperKind.Scout };

        public static bool Lineup;

        /// <summary>
        /// The aim stage (scenario <c>lab:aim</c>): a mite right in front of the keeper (closer than a ground cursor could
        /// reach behind it), a seed to the left, an acorn to the right, a snap bulb further on. The aim bot locks on and
        /// cycles through them, throwing at each.
        /// </summary>
        public static void SpawnAim(World world, Entity keeper, float cameraYaw)
        {
            Jobs.Clear();
            var kp = world.GetComponent<Transform3DComponent>(keeper).Position;
            var fwd = SquadRules.Forward(cameraYaw);
            var right = new Vector3(-fwd.Z, 0f, fwd.X);
            foreach (var c in new List<Entity>(world.Query<CreatureComponent>()))
                if (SquadRules.DistanceXZ(world.GetComponent<Transform3DComponent>(c).Position, kp) < 30f) world.RemoveEntity(c);
            Vector3 At(float along, float depth) { var p = kp + fwd * depth + right * along; p.Y = TerrainGround.Height(world, p); return p; }
            var mite = GardenCreatures.Spawn(world, CreatureKind.Mite, At(1.3f, 2f));
            var seed = GardenLayout.SpawnLoot(world, At(-3.2f, 4f), LootShape.Seed, 1, 1f);
            var acorn = GardenLayout.SpawnLoot(world, At(3.6f, 6f), LootShape.Acorn, 10, 4f);
            var bulb = GardenCreatures.Spawn(world, CreatureKind.SnapBulb, At(-.5f, 9.5f));
            Jobs.Add((HelperKind.Carrier, mite.Id));
            Jobs.Add((HelperKind.Carrier, seed.Id));
            Jobs.Add((HelperKind.Carrier, acorn.Id));
            Jobs.Add((HelperKind.Carrier, bulb.Id));
        }

        public static void Spawn(World world, GardenProgress progress, Entity keeper, float cameraYaw)
        {
            Jobs.Clear();
            foreach (var k in Order) progress.Unlock(k);
            var kp = world.GetComponent<Transform3DComponent>(keeper).Position;
            var fwd = SquadRules.Forward(cameraYaw);
            var right = new Vector3(-fwd.Z, 0f, fwd.X);
            float face = cameraYaw + MathF.PI;
            // A quiet stage: no wild creatures nearby.
            foreach (var c in new List<Entity>(world.Query<CreatureComponent>()))
                if (SquadRules.DistanceXZ(world.GetComponent<Transform3DComponent>(c).Position, kp) < 30f) world.RemoveEntity(c);
            Vector3 At(float along, float depth) { var p = kp + fwd * depth + right * along; p.Y = TerrainGround.Height(world, p); return p; }

            // The row of six, standing still facing the camera (lab:lineup = close, for the lineup still, nothing else).
            bool lineup = Lineup;
            for (int i = 0; i < Order.Length; i++)
            {
                var spot = lineup ? At(-1.75f + i * .7f, -1.6f) : At(-3.75f + i * 1.5f, 3.2f);
                var e = GardenLayout.SpawnHelper(world, keeper.Id, Order[i], spot, SquadState.Idle);
                var t = world.GetComponent<Transform3DComponent>(e);
                t.Rotation.Y = face;
                world.AddComponent(e, t);
                world.AddComponent(e, new LabDisplayComponent());
            }
            if (lineup) return;
            // The squad: two of each beside the keeper.
            int n = 0;
            foreach (var k in Order)
                for (int j = 0; j < 2; j++)
                {
                    var s = SquadRules.Sunflower(n++, .5f);
                    GardenLayout.SpawnHelper(world, keeper.Id, k, kp - right * 2.2f + fwd * .5f + new Vector3(s.X, 0f, s.Y), SquadState.Following);
                }

            // One job per type, left to right.
            float depth = 9.5f;
            var seed = GardenLayout.SpawnLoot(world, At(-7.5f, depth), LootShape.Seed, 1, 1f);
            Jobs.Add((HelperKind.Carrier, seed.Id));
            var wallAt = At(-4.5f, depth + .5f);
            var wall = GardenLayout.CrackedWall(world, progress, GardenFlag.LabWall, new Vector2(wallAt.X, wallAt.Z), new Vector2(1.1f, .5f), 6f);
            Jobs.Add((HelperKind.Golem, wall.Id));
            var pollen = GardenLayout.SpawnLoot(world, At(-1.5f, depth), LootShape.Pollen, 1, 1f);
            Jobs.Add((HelperKind.Fairy, pollen.Id));
            var bulb = GardenCreatures.Spawn(world, CreatureKind.SnapBulb, At(1.8f, depth + 1f));
            Jobs.Add((HelperKind.Ranger, bulb.Id));
            var puddle = GardenLayout.Puddle(world, progress, GardenFlag.LabPuddle, At(4.8f, depth), 1.2f, 5f);
            Jobs.Add((HelperKind.Cotton, puddle.Id));
            var buried = GardenLayout.Buried(world, progress, GardenFlag.LabBuried, At(7.8f, depth), -1, 4, 4f);
            Jobs.Add((HelperKind.Scout, buried.Id));
        }
    }

    /// <summary>A lab helper that stands in the display row (the lab bot never whistles it).</summary>
    public struct LabDisplayComponent { }
}
