using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>What one tool bite did to the terrain.</summary>
    public struct DigBiteResult
    {
        public int Removed;
        public int Cracked;
        public int Blocked;
        public int Gold;
        public int Iron;
        public int OreCount;
        /// <summary>The first cell the bite touched (removed or cracked; else the first one it could not cut).</summary>
        public DigCellType Material;
        public bool Touched => Removed > 0 || Cracked > 0;
        public DigImpactMaterial OreMaterial;
    }

    /// <summary>
    /// Terrain side of digging (no entities, so tests can call it): a round brush swept along the aim (PixelBrush
    /// capsule) deals dig points to every cell in it (DigMaterials); cells that reach their toughness are removed,
    /// the rest keep cracks. After a bite that removed something, one-pixel spurs left on the rim are cleaned off so
    /// tunnels have clean round edges and nothing snags. All edits go through DigWorldUtils.SetCell.
    /// </summary>
    public static class DigDigging
    {
        [ThreadStatic] private static List<Point> _cells;
        [ThreadStatic] private static List<Point> _rim;

        /// <param name="maxY">Rows below this are left alone (keeps the floor flat when digging sideways on foot).</param>
        public static DigBiteResult Bite(ref DigWorldComponent world, Vector2 from, Vector2 to, float radius, bool drill, bool hardenedBit, int maxY = int.MaxValue)
        {
            var result = new DigBiteResult { OreMaterial = DigImpactMaterial.Gold };
            bool haveMaterial = false;
            var cells = _cells ??= new List<Point>(256);
            PixelBrush.Capsule(from, to, radius, cells);
            foreach (var p in cells)
            {
                if (p.Y > maxY || !InMap(world, p)) continue;
                var cell = DigWorldUtils.GetCell(world, p.X, p.Y);
                if (cell == DigCellType.Empty) continue;
                int toughness = DigMaterials.Toughness(cell);
                if (toughness <= 0)
                {
                    result.Blocked++;
                    if (!haveMaterial) result.Material = cell;
                    continue;
                }
                if (!haveMaterial) { result.Material = cell; haveMaterial = true; }
                int damage = world.DamageAt(p.X, p.Y) + DigMaterials.Power(cell, drill, hardenedBit);
                if (damage >= toughness)
                {
                    Remove(ref world, p, cell, ref result);
                }
                else
                {
                    world.SetDamage(p.X, p.Y, damage);
                    result.Cracked++;
                }
            }

            if (result.Removed > 0)
            {
                // Spurs: rim cells with at most one solid neighbour after the bite. Decide first, then remove, so the
                // cleanup is the same whichever side of the tunnel it scans first.
                var rim = _rim ??= new List<Point>(128);
                PixelBrush.Rim(from, to, radius, 1.5f, rim);
                int spurs = 0;
                for (int i = 0; i < rim.Count; i++)
                {
                    var p = rim[i];
                    if (p.Y > maxY || !InMap(world, p) || !DigMaterials.IsCuttable(DigWorldUtils.GetCell(world, p.X, p.Y))) continue;
                    int neighbours = 0;
                    if (DigWorldUtils.IsSolid(world, p.X - 1, p.Y)) neighbours++;
                    if (DigWorldUtils.IsSolid(world, p.X + 1, p.Y)) neighbours++;
                    if (DigWorldUtils.IsSolid(world, p.X, p.Y - 1)) neighbours++;
                    if (DigWorldUtils.IsSolid(world, p.X, p.Y + 1)) neighbours++;
                    if (neighbours <= 1) rim[spurs++] = p;
                }
                for (int i = 0; i < spurs; i++)
                    Remove(ref world, rim[i], DigWorldUtils.GetCell(world, rim[i].X, rim[i].Y), ref result);
            }
            return result;
        }

        private static bool InMap(in DigWorldComponent world, Point p) => p.X >= 0 && p.Y >= 0 && p.X < world.Width && p.Y < world.Height;

        private static void Remove(ref DigWorldComponent world, Point p, DigCellType cell, ref DigBiteResult result)
        {
            var biome = DigBiomes.At(world, p.Y); // shift levels use their fixed biome
            if (cell == DigCellType.Gold) { result.Gold += biome.GoldPerCell; result.OreCount++; result.OreMaterial = DigImpactMaterial.Gold; }
            else if (cell == DigCellType.Crystal) { result.Gold += biome.CrystalGold; result.OreCount++; result.OreMaterial = DigImpactMaterial.Crystal; }
            else if (cell == DigCellType.Gem) { result.Gold += biome.GemGold; result.OreCount++; result.OreMaterial = DigImpactMaterial.Gem; }
            else if (cell == DigCellType.Iron) { result.Iron += biome.IronPerCell; result.OreCount++; if (result.Gold == 0) result.OreMaterial = DigImpactMaterial.Iron; }
            DigWorldUtils.SetCell(ref world, p.X, p.Y, DigCellType.Empty);
            result.Removed++;
        }
    }
}
