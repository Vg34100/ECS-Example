using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PipMote.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>Hitting blocks (head bump from below or a thrown Mote): prize blocks, switches, cracked blocks.</summary>
    public static class PipBlocks
    {
        public static bool Bump(World world, PipContext ctx, Point tile, bool fromMote)
        {
            var level = ctx.Level;
            if (level == null) return false;
            var t = level.Layout.At(tile.X, tile.Y);
            var center = new Vector2(tile.X * 16 + 8, tile.Y * 16 + 8);
            switch (t)
            {
                case PipTile.Prize:
                    level.Layout.Set(tile.X, tile.Y, PipTile.PrizeUsed);
                    for (int i = 0; i < PipTuning.PrizeSeeds; i++)
                    {
                        var e = PipLevelBuilder.Pickup(world, PipPickupKind.Seed, center - new Vector2(0, 10), 0);
                        var p = world.GetComponent<PipPickupComponent>(e);
                        p.Velocity = new Vector2((i - 2) * 28f, -170f - i % 2 * 30f);
                        p.Life = 0.25f; // briefly uncollectable so they visibly pop
                        world.AddComponent(e, p);
                    }
                    ctx.Audio.Play(PipSound.Prize);
                    PipWorld.Burst(world, center - new Vector2(0, 8), new Color(255, 220, 120), 6, 60f, 0.3f);
                    return true;
                case PipTile.PrizeCoat:
                    {
                        level.Layout.Set(tile.X, tile.Y, PipTile.PrizeUsed);
                        var e = PipLevelBuilder.Pickup(world, PipPickupKind.Coat, center - new Vector2(0, 16), 0);
                        var p = world.GetComponent<PipPickupComponent>(e);
                        p.Velocity = new Vector2(0f, -120f);
                        p.Life = 0.3f;
                        world.AddComponent(e, p);
                        ctx.Audio.Play(PipSound.Prize);
                        return true;
                    }
                case PipTile.Switch:
                    Toggle(world, ctx);
                    return true;
                case PipTile.Cracked:
                    if (!fromMote) return false;
                    level.Layout.Set(tile.X, tile.Y, PipTile.Empty);
                    level.Map.Set(tile.X, tile.Y, TileCollision.Empty);
                    ctx.Audio.Play(PipSound.Break);
                    PipWorld.Burst(world, center, new Color(170, 140, 110), 14, 120f, 0.6f, 500f, 3f);
                    PipWorld.Shake(world, 0.15f);
                    // Neighbouring cracked blocks crumble together (a whole secret wall opens at once).
                    foreach (var d in new[] { new Point(1, 0), new Point(-1, 0), new Point(0, 1), new Point(0, -1) })
                        if (level.Layout.At(tile.X + d.X, tile.Y + d.Y) == PipTile.Cracked) Bump(world, ctx, new Point(tile.X + d.X, tile.Y + d.Y), true);
                    return true;
            }
            return false;
        }

        /// <summary>Flips red / blue blocks.</summary>
        public static void Toggle(World world, PipContext ctx)
        {
            var level = ctx.Level;
            level.RedSolid = !level.RedSolid;
            level.SwitchFlash = 0.35f;
            for (int y = 0; y < level.Layout.Height; y++)
                for (int x = 0; x < level.Layout.Width; x++)
                {
                    var t = level.Layout.At(x, y);
                    if (t == PipTile.Red || t == PipTile.Blue) level.Map.Set(x, y, PipLegend.CollisionOf(t, level.RedSolid));
                }
            ctx.Audio.Play(PipSound.Switch);
            PipWorld.Shake(world, 0.1f);
        }
    }
}
