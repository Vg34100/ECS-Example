using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Presentation;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Playtest
{
    /// <summary>
    /// Footage only (scenario key <c>lineup</c>): every code-built model in two rows in front of the keeper, facing the
    /// camera. Creatures walk in place; loot, treasures and cocoons sit in the front row. No gameplay components.
    /// </summary>
    public static class GardenLineup
    {
        public static void Spawn(World world, Vector3 keeper, float cameraYaw)
        {
            var fwd = SquadRules.Forward(cameraYaw);
            var right = new Vector3(-fwd.Z, 0f, fwd.X);
            float face = cameraYaw + MathF.PI;
            var terrain = TerrainGround.For(world);
            void Put(string group, float along, float depth, float lift, bool walk, float scale = 1f)
            {
                var at = keeper + fwd * depth + right * along;
                at.Y = (terrain?.HeightAt(at.X, at.Z) ?? 0f);
                var e = world.CreateEntity();
                world.AddComponent(e, new Transform3DComponent(at));
                world.AddComponent(e, new GardenShowcaseComponent { Group = group, Yaw = face + (walk ? .35f : .5f), Scale = scale, Walk = walk, Lift = lift });
            }
            string[] creatures = GardenCreatureModels.Creatures;
            float[] spots = { -6.4f, -4f, -1.6f, .8f, 3.2f, 7f };
            for (int i = 0; i < creatures.Length; i++)
                Put(creatures[i], spots[i], i == creatures.Length - 1 ? 11f : 8.5f, creatures[i] == GardenCreatureModels.GloomMoth ? 1.1f : 0f, true);
            string[] loot = GardenCreatureModels.Loot;
            for (int i = 0; i < loot.Length; i++)
                Put(loot[i], -6.75f + i * 1.5f, 5.5f, -1f, false); // -1: sits on the ground
            int k = 0;
            foreach (HelperKind kind in Enum.GetValues(typeof(HelperKind)))
                Put(GardenCreatureModels.CocoonOf(kind), -1.5f + k++ * 1.5f, 3.6f, 0f, false);
        }
    }
}
