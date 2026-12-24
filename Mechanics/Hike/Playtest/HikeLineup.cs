using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Systems;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Playtest
{
    public sealed partial class HikeScenario
    {
        /// <summary>lineup:creatures (the round 4 kinds side by side in the old tunnel) or lineup:frogs (three frogs by a wall).</summary>
        public string Lineup;
    }

    /// <summary>
    /// Footage only: puts the round 4 creatures and obstacles side by side in the west end of the old tunnel (3 tiles
    /// tall, a wall at the west end) and warps Moss beside them. Jellies need water: see warp:marker:J.
    /// </summary>
    public static class HikeLineup
    {
        /// <summary>West end of the old tunnel: the open row just above its floor, and the wall's last column.</summary>
        public const int Row = 130, WallX = 98;

        public static void Build(World world, HikeGame game, string kind)
        {
            // Clear the round 1 critters near the lineup so the shot reads.
            foreach (var e in world.Query<HikeCritterComponent>().ToList())
            {
                var c = world.GetComponent<HikeCritterComponent>(e);
                if (Math.Abs(c.Home.X / HikeTerrain.TileSize - (WallX + 12)) < 16 && Math.Abs(c.Home.Y / HikeTerrain.TileSize - Row) < 5) world.RemoveEntity(e);
            }
            if (kind == "frogs")
            {
                Critter(world, 'h', WallX + 2, Row);
                Critter(world, 'h', WallX + 5, Row);
                Critter(world, 'h', WallX + 9, Row);
                HikeCheats.Warp(world, game, Foot(WallX + 16, Row), -1);
                Console.WriteLine("[hike-lineup] frogs");
                return;
            }
            Obstacle(world, game, 'W', WallX + 1, Row);
            Obstacle(world, game, 'P', WallX + 3, Row);
            Critter(world, 'q', WallX + 5, Row);
            Critter(world, 's', WallX + 7, Row - 2);
            Critter(world, 't', WallX + 9, Row);
            Obstacle(world, game, 'I', WallX + 11, Row);
            var swift = Critter(world, 'd', WallX + 13, Row);
            // Perch the swift up under the ceiling so it has room to dive.
            var body = world.GetComponent<SideScrollerBodyComponent>(swift);
            body.Pixel.Y = (Row - 2) * HikeTerrain.TileSize + 2;
            world.AddComponent(swift, body);
            var sw = world.GetComponent<SwooperComponent>(swift);
            sw.Home = new Vector2(body.Pixel.X, body.Pixel.Y);
            world.AddComponent(swift, sw);
            var crit = world.GetComponent<HikeCritterComponent>(swift);
            crit.Home = body.Pixel;
            world.AddComponent(swift, crit);
            Critter(world, 'N', WallX + 15, Row);
            for (int x = WallX + 17; x <= WallX + 18; x++)
            {
                game.Terrain.SetTile(x, Row - 1, HikeTile.OneWay);
                Obstacle(world, game, 'R', x, Row - 1);
            }
            HikeCheats.Warp(world, game, Foot(WallX + 21, Row), -1);
            Console.WriteLine("[hike-lineup] creatures");
        }

        public static Vector2 Foot(int tx, int ty) => new Vector2(tx * HikeTerrain.TileSize + HikeTerrain.TileSize / 2f, (ty + 1) * HikeTerrain.TileSize);

        public static Entity Critter(World world, char c, int tx, int ty) =>
            HikeWorldBuilder.SpawnCritter(world, new HikeMarkerSpot(HikeLegend.MarkerOf(c), c, new Point(tx, ty)));

        public static Entity Obstacle(World world, HikeGame game, char c, int tx, int ty)
        {
            var marker = HikeLegend.MarkerOf(c);
            var kind = marker switch
            {
                HikeMarker.Icicle => HikeObstacleKind.Icicle,
                HikeMarker.CrumbleLedge => HikeObstacleKind.CrumbleLedge,
                HikeMarker.LogRoller => HikeObstacleKind.LogRoller,
                HikeMarker.GustVent => HikeObstacleKind.GustVent,
                _ => HikeObstacleKind.PuffMushroom,
            };
            return HikeWorldBuilder.SpawnObstacle(world, game, new HikeMarkerSpot(marker, c, new Point(tx, ty)), kind);
        }
    }
}
