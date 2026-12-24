namespace ECS_Base.Mechanics.Hike.Data
{
    public static partial class HikeLegend
    {
        /// <summary>
        /// Round 4 marker chars (docs/hike-plan.md). Enemies: 'd' diving swift, 'q' pill bug, 's' wall snail, 't' cave bat,
        /// 'J' jelly (a water tile), 'N' wisp (night only). Obstacles: 'I' icicle, 'R' crumbling ledge (a one-way tile),
        /// 'O' log roller, 'W' gust vent, 'P' puff mushroom.
        /// </summary>
        public static HikeMarker Round4Marker(char c) => c switch
        {
            'd' => HikeMarker.Swift,
            'q' => HikeMarker.PillBug,
            's' => HikeMarker.WallSnail,
            't' => HikeMarker.Bat,
            'J' => HikeMarker.Jelly,
            'N' => HikeMarker.Wisp,
            'I' => HikeMarker.Icicle,
            'R' => HikeMarker.CrumbleLedge,
            'O' => HikeMarker.LogRoller,
            'W' => HikeMarker.GustVent,
            'P' => HikeMarker.PuffMushroom,
            _ => HikeMarker.None,
        };
    }

    public sealed partial class HikeTerrain
    {
        /// <summary>
        /// Changes one tile at run time (a crumbling ledge coming and going) and re-rasterizes around it. Not saved.
        /// </summary>
        public void SetTile(int tx, int ty, HikeTile tile)
        {
            if (tx < 0 || ty < 0 || tx >= TilesWide || ty >= TilesHigh) return;
            var old = Tiles[ty * TilesWide + tx];
            if (old == tile) return;
            Tiles[ty * TilesWide + tx] = tile;
            RasterizeArea(tx - 1, ty - 1, tx + 1, ty + 1);
            if (HikeLegend.IsSolidTile(old) != HikeLegend.IsSolidTile(tile)) _skyDistance = null;
        }
    }
}
