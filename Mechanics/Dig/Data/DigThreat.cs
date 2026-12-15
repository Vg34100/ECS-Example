using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.PixelTerrain.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>Which creature set a shift level gets (scenario <c>threat:classic|new</c>, dev key F9 = from the next level).</summary>
    public enum DigThreatMode { Classic, New }

    /// <summary>Where a travel-danger creature is put relative to the level's route (spawn to lift).</summary>
    public enum DigThreatRole
    {
        /// <summary>Standing on the route's floor, in the way.</summary>
        OnRoute,
        /// <summary>On the ceiling over a stretch of route the miner climbs or drops through (shafts first).</summary>
        Ceiling,
        /// <summary>In the rock beside / over the route (moles, worms).</summary>
        InRock,
        /// <summary>In the open air of a route shaft (fire bats).</summary>
        Air,
        /// <summary>A side spot near the route; it hears digging and comes through the tunnels.</summary>
        Listener,
    }

    /// <summary>One row of the creature table: what, where, how many (base + per level inside the biome), how hard it hits.</summary>
    public readonly struct DigThreatEntry
    {
        public readonly DigEnemyKind Kind;
        public readonly DigThreatRole Role;
        public readonly int Base;
        public readonly float PerLevel;
        /// <summary>Contact / bite / dive damage (0 = the kind's classic damage).</summary>
        public readonly float Damage;
        /// <summary>Hunts by sound and chases through tunnels (DigHunterComponent).</summary>
        public readonly bool Hunter;

        public DigThreatEntry(DigEnemyKind kind, DigThreatRole role, int count, float perLevel, float damage = 0f, bool hunter = false)
        {
            Kind = kind;
            Role = role;
            Base = count;
            PerLevel = perLevel;
            Damage = damage;
            Hunter = hunter;
        }

        /// <summary>How many on the n-th level of the biome (0, 1, 2).</summary>
        public int Count(int levelInBiome) => Base + (int)(PerLevel * Math.Max(0, levelInBiome));
    }

    /// <summary>
    /// TRAVEL DANGER (threat:new, 2026-12-15): creatures placed along the level's route, not only guarding pockets.
    /// Every number is here. Classic levels are untouched (own random, added on top of the classic set).
    /// </summary>
    public static class DigThreatRules
    {
        public static readonly DigThreatEntry[][] Table =
        {
            // TOPSOIL: ticks over the shafts, grubs that hear digging, a pilferer on the way.
            new[]
            {
                new DigThreatEntry(DigEnemyKind.Tick, DigThreatRole.Ceiling, 2, 0.5f, damage: 1f),
                new DigThreatEntry(DigEnemyKind.Grub, DigThreatRole.Listener, 1, 0.5f, damage: 1f, hunter: true),
                new DigThreatEntry(DigEnemyKind.Thief, DigThreatRole.OnRoute, 1, 0f),
            },
            // CAVERNS: moles over the route, mimics that wake to digging and bite for 2, spitters on the way.
            new[]
            {
                new DigThreatEntry(DigEnemyKind.Mole, DigThreatRole.InRock, 1, 0.5f),
                new DigThreatEntry(DigEnemyKind.Mimic, DigThreatRole.Listener, 2, 0.5f, damage: 2f, hunter: true),
                new DigThreatEntry(DigEnemyKind.Spitter, DigThreatRole.OnRoute, 1, 0.5f, damage: 1f),
                new DigThreatEntry(DigEnemyKind.Tick, DigThreatRole.Ceiling, 1, 0f, damage: 2f),
            },
            // DEEP: fire bats in the shafts dive for 3, worms that hear further and bite for 3, slugs on the floor.
            new[]
            {
                new DigThreatEntry(DigEnemyKind.FireBat, DigThreatRole.Air, 2, 0.5f, damage: 3f),
                new DigThreatEntry(DigEnemyKind.Worm, DigThreatRole.InRock, 1, 0.5f, damage: 3f, hunter: true),
                new DigThreatEntry(DigEnemyKind.Slug, DigThreatRole.OnRoute, 1, 0.5f),
                new DigThreatEntry(DigEnemyKind.Mimic, DigThreatRole.Listener, 1, 0f, damage: 2f, hunter: true),
            },
        };

        /// <summary>No travel creature within this many px (along the route) of the spawn, or of the lift.</summary>
        public const float SpawnClearance = 90f, LiftClearance = 60f;
        /// <summary>Creatures keep at least this far apart (straight line).</summary>
        public const float MinGap = 48f;
        /// <summary>A ceiling ambusher hangs at most this far over the route (and at least this far: room to drop).</summary>
        public const int CeilingMax = 90, CeilingMin = 14;
        /// <summary>A listener waits this far to the side of the route (px).</summary>
        public const int ListenerMin = 36, ListenerMax = 110;
        /// <summary>Rock dwellers sit this far from the route (px).</summary>
        public const int RockMin = 22, RockMax = 48;

        // ---------------- hunters (DigHunterComponent) ----------------
        /// <summary>A hunter hears a sound when it is inside the sound's reach x this (worms hear further).</summary>
        public const float HunterHearing = 1f, WormHearing = 1.5f;
        /// <summary>It sees the miner this close if it has a route of at most <see cref="HunterChaseRoute"/> px.</summary>
        public const float HunterSight = 70f, HunterChaseRoute = 220f;
        /// <summary>Freeze and flash before it starts moving (the tell).</summary>
        public const float HunterAlert = 0.45f;
        /// <summary>Speeds (px/s): going to a sound, chasing the miner.</summary>
        public const float HunterInvestigateSpeed = 22f, HunterChaseSpeed = 30f;
        /// <summary>Gives up a sound after this long, and the chase after this long without a route or sight.</summary>
        public const float HunterInvestigateFor = 8f, HunterLoseAfter = 2.5f;
        public const float HunterRepath = 0.35f;
        /// <summary>Half the area a hunter searches for its route (px).</summary>
        public const int HunterWindowHalfWidth = 210, HunterWindowHalfHeight = 150;
        /// <summary>Straight-up leap from a floor into a shaft opening (px).</summary>
        public const int HunterJump = 18;
        /// <summary>A hard landing makes noise too (only with threat:new): reach in px per landing impact (0..1).</summary>
        public const float LandingNoise = 110f;
        public const float LandingImpactMin = 0.35f;
    }

    /// <summary>
    /// Places the threat:new creatures along the solver's pickaxe route (DigLevelSolver.RoutePath): spread out evenly
    /// by route distance, each role searching around its route point for a fitting spot (floor, ceiling, rock, air, a
    /// side bay). Own random: the level layout and the classic creatures stay the same.
    /// </summary>
    public static class DigThreatPlanner
    {
        public static void Place(DigLevelResult level, int seed, int levelInBiome)
        {
            var route = DigLevelSolver.RoutePath(level);
            if (route.Count < 8) return;
            var random = new Random(unchecked(seed * 31 + 0x7e11));
            var table = DigThreatRules.Table[Math.Clamp(level.BiomeIndex, 0, DigThreatRules.Table.Length - 1)];

            // Cumulative distance along the route, and the usable stretch (clear of spawn and lift).
            var along = new float[route.Count];
            for (int i = 1; i < route.Count; i++) along[i] = along[i - 1] + Vector2.Distance(route[i - 1], route[i]);
            float total = along[^1];
            float from = DigThreatRules.SpawnClearance, to = total - DigThreatRules.LiftClearance;
            if (to <= from) return;

            var placed = new List<Vector2>();
            foreach (var c in level.Critters) placed.Add(c.At);
            foreach (var entry in table)
            {
                int count = entry.Count(levelInBiome);
                for (int k = 0; k < count; k++)
                {
                    // Spread: the k-th of this kind near (k + 0.5) / count of the stretch, jittered, trying nearby points.
                    float baseT = (k + 0.3f + 0.4f * (float)random.NextDouble()) / count;
                    for (int attempt = 0; attempt < 30; attempt++)
                    {
                        float t = Math.Clamp(baseT + (attempt == 0 ? 0f : ((float)random.NextDouble() - 0.5f) * (attempt < 15 ? 0.5f : 1.2f)), 0f, 1f);
                        int i = IndexAt(along, from + (to - from) * t);
                        if (!TryRoleSpot(level, route, i, entry.Role, random, out var at)) continue;
                        if (TooClose(placed, at)) continue;
                        if (Vector2.Distance(at, level.Spawn) < DigThreatRules.SpawnClearance || Vector2.Distance(at, level.Lift) < DigThreatRules.LiftClearance) continue;
                        placed.Add(at);
                        level.Critters.Add(new DigCritterSpawn(entry.Kind, at) { Damage = entry.Damage, Hunter = entry.Hunter, Threat = true });
                        break;
                    }
                }
            }
        }

        private static bool TooClose(List<Vector2> placed, Vector2 at)
        {
            foreach (var p in placed) if (Vector2.Distance(p, at) < DigThreatRules.MinGap) return true;
            return false;
        }

        private static int IndexAt(float[] along, float distance)
        {
            int i = Array.BinarySearch(along, distance);
            return Math.Clamp(i < 0 ? ~i : i, 0, along.Length - 1);
        }

        private static bool Open(DigLevelResult l, int x, int y) => x >= 0 && y >= 0 && x < l.Width && y < l.Height && l.Cells[y * l.Width + x] == 0;
        private static bool Solid(DigLevelResult l, int x, int y) => x < 0 || y < 0 || x >= l.Width || y >= l.Height || l.Cells[y * l.Width + x] != 0;
        private static bool BoxOpen(DigLevelResult l, int x0, int y0, int w, int h)
        {
            for (int y = y0; y < y0 + h; y++) for (int x = x0; x < x0 + w; x++) if (!Open(l, x, y)) return false;
            return true;
        }

        /// <summary>A spot for <paramref name="role"/> around route point <paramref name="i"/> (feet for floor walkers, the ceiling cell for ceiling hangers, a centre otherwise).</summary>
        public static bool TryRoleSpot(DigLevelResult level, List<Vector2> route, int i, DigThreatRole role, Random random, out Vector2 at)
        {
            // Floor walkers and ceiling hangers need open route: where the route is a tunnel still to dig, look a little
            // further along it (both ways) for the nearest open stretch.
            if (role == DigThreatRole.OnRoute || role == DigThreatRole.Ceiling)
            {
                foreach (int step in RouteSteps)
                {
                    int j = i + step;
                    if (j < 0 || j >= route.Count) continue;
                    if (TrySpotAt(level, route, j, role, random, out at)) return true;
                }
                at = default;
                return false;
            }
            return TrySpotAt(level, route, i, role, random, out at);
        }

        private static readonly int[] RouteSteps = { 0, 4, -4, 8, -8, 14, -14, 22, -22, 32, -32 };

        private static bool TrySpotAt(DigLevelResult level, List<Vector2> route, int i, DigThreatRole role, Random random, out Vector2 at)
        {
            at = default;
            var p = route[i];
            int px = (int)p.X, py = (int)p.Y;
            switch (role)
            {
                case DigThreatRole.OnRoute:
                    return FloorSpot(level, px, py, out at);
                case DigThreatRole.Ceiling:
                {
                    // Over open route: the first solid row above, far enough up to drop, not through a thin crust.
                    if (!Open(level, px, py)) return false;
                    int y = py;
                    while (y > level.SurfaceY + 2 && Open(level, px, y - 1) && py - y < DigThreatRules.CeilingMax) y--;
                    if (!Solid(level, px, y - 1) || py - y < DigThreatRules.CeilingMin) return false;
                    if (!BoxOpen(level, px - 2, y, 5, 4)) return false;
                    at = new Vector2(px, y);
                    return true;
                }
                case DigThreatRole.InRock:
                    for (int attempt = 0; attempt < 20; attempt++)
                    {
                        double a = random.NextDouble() * Math.PI * 2;
                        int r = random.Next(DigThreatRules.RockMin, DigThreatRules.RockMax + 1);
                        int x = px + (int)(Math.Cos(a) * r), y = py - Math.Abs((int)(Math.Sin(a) * r)); // above or beside, never under
                        if (x < 12 || y < level.SurfaceY + 12 || x >= level.Width - 12 || y >= level.Height - 12) continue;
                        bool rock = true;
                        for (int dy = -3; dy <= 3 && rock; dy++)
                            for (int dx = -3; dx <= 3 && rock; dx++)
                            {
                                byte c = level.Cells[(y + dy) * level.Width + x + dx];
                                if (c == 0 || DigLevelSolver.IsBlocking(c)) rock = false;
                            }
                        if (!rock) continue;
                        at = new Vector2(x, y);
                        return true;
                    }
                    return false;
                case DigThreatRole.Air:
                    if (!BoxOpen(level, px - 5, py - 6, 11, 12)) return false;
                    at = new Vector2(px, py - 2);
                    return true;
                case DigThreatRole.Listener:
                    // A side bay it can walk (or climb) out of to the route: it has to be able to come when it hears you.
                    for (int attempt = 0; attempt < 16; attempt++)
                    {
                        int side = random.Next(2) == 0 ? -1 : 1;
                        int x = px + side * random.Next(DigThreatRules.ListenerMin, DigThreatRules.ListenerMax + 1);
                        int y = py + random.Next(-30, 31);
                        if (x < 12 || x >= level.Width - 12 || y < level.SurfaceY + 10 || y >= level.Height - 12) continue;
                        if (FloorSpot(level, x, y, out at) && ConnectsToRoute(level, at, route, i)) return true;
                    }
                    return FloorSpot(level, px, py, out at); // no side bay: on the route itself
            }
            return false;
        }

        private readonly struct CellGrid : IPixelSolidGrid
        {
            private readonly DigLevelResult _l;
            public CellGrid(DigLevelResult l) { _l = l; }
            public bool IsSolid(int x, int y) => Solid(_l, x, y);
        }

        [ThreadStatic] private static PixelNavField _field;

        /// <summary>True if a listener standing at <paramref name="feet"/> has a hunter's route (PixelNavField, same rules as
        /// DigHunters) to an open stretch of the route near point <paramref name="i"/>.</summary>
        private static bool ConnectsToRoute(DigLevelResult level, Vector2 feet, List<Vector2> route, int i)
        {
            var rules = PixelNavRules.For(8, 6, climbWalls: true, halfWidth: DigThreatRules.HunterWindowHalfWidth, halfHeight: DigThreatRules.HunterWindowHalfHeight, jumpHeight: DigThreatRules.HunterJump);
            var field = _field ??= new PixelNavField();
            if (!field.Build(new CellGrid(level), new Point((int)feet.X - 4, (int)feet.Y - 5), rules)) return false;
            for (int j = Math.Max(0, i - 40); j < Math.Min(route.Count, i + 40); j += 4)
                if (Open(level, (int)route[j].X, (int)route[j].Y) && field.StepsTo(route[j], 8f) >= 0) return true;
            return false;
        }

        /// <summary>Feet on a floor under an open point (room for an 8 x 8 body).</summary>
        private static bool FloorSpot(DigLevelResult level, int x, int y, out Vector2 at)
        {
            at = default;
            if (!Open(level, x, y)) return false;
            int fy = y;
            for (int k = 0; k < 60 && fy < level.Height - 2 && Open(level, x, fy + 1); k++) fy++;
            if (!Solid(level, x, fy + 1) || fy + 1 >= level.Height || level.Cells[(fy + 1) * level.Width + x] == (byte)DigCellType.Magma) return false;
            if (!BoxOpen(level, x - 4, fy - 7, 9, 8)) return false;
            at = new Vector2(x, fy);
            return true;
        }
    }
}
