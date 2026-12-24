using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>Round 4 (creatures helper): spawning the new creature kinds by anchor and the obstacles.</summary>
    public static partial class HikeWorldBuilder
    {
        /// <summary>Markers the round 1-3 switch does not know: round 4 creatures and obstacles.</summary>
        public static void PopulateRound4(World world, HikeGame game, HikeMarkerSpot spot)
        {
            if (HikeCritterRecipes.IsCritterMarker(spot.Kind)) { SpawnCritter(world, spot); return; }
            switch (spot.Kind)
            {
                case HikeMarker.Icicle: SpawnObstacle(world, game, spot, HikeObstacleKind.Icicle); break;
                case HikeMarker.CrumbleLedge: SpawnObstacle(world, game, spot, HikeObstacleKind.CrumbleLedge); break;
                case HikeMarker.LogRoller: SpawnObstacle(world, game, spot, HikeObstacleKind.LogRoller); break;
                case HikeMarker.GustVent: SpawnObstacle(world, game, spot, HikeObstacleKind.GustVent); break;
                case HikeMarker.PuffMushroom: SpawnObstacle(world, game, spot, HikeObstacleKind.PuffMushroom); break;
            }
        }

        /// <summary>Body top-left for a recipe's anchor: standing on the marker's floor, hanging from the ceiling above it, centered in its tile...</summary>
        public static Point StartPixel(World world, HikeCritterRecipe recipe, HikeMarkerSpot spot)
        {
            var box = recipe.Box;
            var foot = spot.Foot;
            var t = HikeGame.Of(world)?.Terrain;
            switch (recipe.Anchor)
            {
                case HikeAnchor.Air:
                case HikeAnchor.Water:
                    return new Point((int)spot.Center.X - box.Width / 2, (int)spot.Center.Y - box.Height / 2);
                case HikeAnchor.Ceiling:
                {
                    int y = t != null ? CeilingAbove(t, (int)foot.X, (int)foot.Y - 4) : (int)foot.Y - HikeTerrain.TileSize * 3;
                    return new Point((int)foot.X - box.Width / 2, y);
                }
                default:
                {
                    int y = t != null ? (int)FloorBelow(t, foot).Y : (int)foot.Y;
                    return new Point((int)foot.X - box.Width / 2, y - box.Height);
                }
            }
        }

        /// <summary>First open pixel row under the ceiling straight above (x, y), searching up to 12 tiles.</summary>
        public static int CeilingAbove(HikeTerrain t, int x, int y)
        {
            int top = Math.Max(0, y - HikeTerrain.TileSize * 12);
            for (int yy = y; yy > top; yy--)
                if (t.IsSolid(x, yy - 1) || t.IsSolid(x - 3, yy - 1) || t.IsSolid(x + 3, yy - 1)) return yy;
            return y - HikeTerrain.TileSize * 3;
        }

        /// <summary>The floor under a foot point (slopes and rounded corners included).</summary>
        public static Vector2 FloorBelow(HikeTerrain t, Vector2 foot)
        {
            int x = (int)foot.X;
            int y = Math.Max(0, (int)foot.Y - HikeTerrain.TileSize + 2);
            while (y < t.Height - 1 && !t.IsSolid(x, y) && !t.Has(x, y, HikeTerrain.OneWay)) y++;
            return new Vector2(x, y);
        }

        private static void OnCritterSpawned(World world, Entity e, HikeCritterRecipe recipe)
        {
            if (recipe.Active == HikeActiveTime.Any) return;
            float now = HikeGame.Of(world)?.DisplayTimeOfDay ?? .5f;
            world.AddComponent(e, new HikeCritterPresenceComponent { Visible = HikeCritterRecipes.IsOut(recipe.Active, now) ? 1f : 0f });
        }

        public static Entity SpawnObstacle(World world, HikeGame game, HikeMarkerSpot spot, HikeObstacleKind kind)
        {
            var t = game.Terrain;
            var e = world.CreateEntity();
            var o = new HikeObstacleComponent { Kind = kind, Tile = spot.Tile, Foot = spot.Foot, Direction = 1, Anim = spot.Tile.X * .31f };
            switch (kind)
            {
                case HikeObstacleKind.Icicle:
                {
                    var box = HikeObstacleTuning.IcicleBox;
                    int top = CeilingAbove(t, (int)spot.Foot.X, (int)spot.Foot.Y - 4);
                    var home = new Point((int)spot.Foot.X - box.Width / 2, top);
                    world.AddComponent(e, new SideScrollerBodyComponent(home, box) { GravityScale = 0f });
                    world.AddComponent(e, new DropHazardComponent(home, HikeObstacleTuning.IcicleTriggerHalfWidth, HikeObstacleTuning.IcicleTriggerDepth)
                    { ShakeTime = HikeObstacleTuning.IcicleShake, RegrowDelay = HikeObstacleTuning.IcicleRegrowDelay, RegrowTime = HikeObstacleTuning.IcicleRegrowTime });
                    break;
                }
                case HikeObstacleKind.CrumbleLedge:
                    o.Foot = new Vector2(spot.Tile.X * HikeTerrain.TileSize + HikeTerrain.TileSize / 2f, spot.Tile.Y * HikeTerrain.TileSize);
                    break;
                case HikeObstacleKind.LogRoller:
                    o.Foot = FloorBelow(t, spot.Foot);
                    o.Direction = DownhillSide(t, o.Foot);
                    o.Timer = HikeObstacleTuning.LogPeriod * (.4f + (spot.Tile.X % 3) * .2f);
                    break;
                case HikeObstacleKind.GustVent:
                {
                    // The vent sits in the wall beside the marker and blows away from it.
                    bool wallLeft = HikeLegend.IsSolidTile(t.TileAt(spot.Tile.X - 1, spot.Tile.Y));
                    o.Direction = wallLeft ? 1 : -1;
                    int face = wallLeft ? spot.Tile.X * HikeTerrain.TileSize : (spot.Tile.X + 1) * HikeTerrain.TileSize;
                    int cy = spot.Tile.Y * HikeTerrain.TileSize + HikeTerrain.TileSize / 2;
                    o.Foot = new Vector2(face, cy);
                    int reach = HikeObstacleTuning.GustReach;
                    var area = new Rectangle(wallLeft ? face : face - reach, cy - HikeObstacleTuning.GustHeight / 2, reach, HikeObstacleTuning.GustHeight);
                    world.AddComponent(e, new ForceZoneComponent(area, new Vector2(o.Direction * HikeObstacleTuning.GustPush, 0f),
                        HikeObstacleTuning.GustPeriod, HikeObstacleTuning.GustOnFraction, (spot.Tile.X % 4) * .25f, HikeObstacleTuning.GustWarning));
                    break;
                }
                case HikeObstacleKind.PuffMushroom:
                    o.Foot = FloorBelow(t, spot.Foot);
                    break;
            }
            world.AddComponent(e, o);
            return e;
        }

        /// <summary>-1 if the ground goes down to the left within 3 tiles, else +1 (logs roll downhill).</summary>
        public static int DownhillSide(HikeTerrain t, Vector2 foot)
        {
            int left = (int)FloorBelow(t, foot - new Vector2(HikeTerrain.TileSize * 3, 0)).Y;
            int right = (int)FloorBelow(t, foot + new Vector2(HikeTerrain.TileSize * 3, 0)).Y;
            return left > right ? -1 : 1;
        }
    }
}
