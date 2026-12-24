using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>Terrain surfaces of the garden (one byte per terrain cell; drawn with atlas tiles).</summary>
    public enum GardenSurface : byte { Grass = 0, Path = 1, PathEdge = 2, Soil = 3, Rock = 4, Gravel = 5, Concrete = 6, Planks = 7, Moss = 8, Clover = 9 }

    /// <summary>A named region of the garden (map screen, first-visit banners).</summary>
    public sealed class GardenRegion
    {
        public GardenArea Area;
        public string Name = string.Empty;
        public string Hint = string.Empty;
        public Vector2 Min, Max;
        /// <summary>Where the map writes the name.</summary>
        public Vector2 Label;
        public bool Contains(Vector3 p) => p.X >= Min.X && p.X <= Max.X && p.Z >= Min.Y && p.Z <= Max.Y;
    }

    /// <summary>
    /// The one open garden of GARDEN CREW as data: bounds, the terrain features (camp knoll, the hill, the ditch, the pond,
    /// the rockery terraces and ramps, the shed's raised base), worn paths, regions and the anchors other code uses
    /// (bridge, gates, walls). Meters: X east, Z south, camp at the origin. Replayed by <see cref="BuildTerrain"/>.
    /// </summary>
    public static class GardenMap
    {
        /// <summary>Glow spores in the shed (fairy loot), near the fairy buds and the first lantern.</summary>
        public static readonly (float X, float Z)[] ShedSpores = { (-4.5f, -38.5f), (4f, -39f), (7f, -42.5f), (-9.5f, -47f), (-3f, -48f) };

        public static readonly Vector2 Min = new Vector2(-70f, -76f);
        public static readonly Vector2 Max = new Vector2(80f, 80f);
        public const float CellSize = 1f;
        public const float WaterLevel = -.8f;

        // Heights.
        public const float CampHeight = .9f;
        public const float TerraceStep = 1.8f;
        public const float ShedFloor = 1.5f;

        // Anchors.
        public static readonly Vector2 HillTop = new Vector2(-36f, 58f);
        public const float HillRadius = 24f, HillHeight = 7f;
        public static readonly Vector2 PondCenter = new Vector2(40f, 56f);
        public static readonly Vector2 PondRadii = new Vector2(12f, 9f);
        public static readonly Vector2[] Ditch =
        {
            new Vector2(-74f, 33f), new Vector2(-42f, 29.5f), new Vector2(-14f, 31f), new Vector2(0f, 31f),
            new Vector2(14f, 31.5f), new Vector2(40f, 36f), new Vector2(84f, 33f),
        };
        public const float DitchWidth = 3.5f, DitchBottom = -1.7f, DitchBank = 1.4f;
        /// <summary>The twig bridge over the ditch (deck enabled once built).</summary>
        public static readonly Vector2 BridgeMin = new Vector2(-2.4f, 27.2f), BridgeMax = new Vector2(2.4f, 34.8f);
        public static readonly Vector3 BridgeSite = new Vector3(0f, 0f, 25.6f);
        public static readonly Vector3 BridgeCenter = new Vector3(0f, 0f, 31f);
        public const string BridgeDeck = "bridge";

        /// <summary>Fence between the camp side and the rockery (x), with the plate gate and the cracked shortcut.</summary>
        public const float RockeryFenceX = 22f;
        public static readonly Vector2 RockeryGate = new Vector2(22f, 0f);
        public static readonly Vector3 RockeryGatePlate = new Vector3(16f, 0f, 4.5f);
        public static readonly Vector2 RockeryCrack = new Vector2(22f, 14f);
        public static readonly Vector2 Terrace1Min = new Vector2(30f, -74f), Terrace2Min = new Vector2(47f, -74f), Terrace3Min = new Vector2(63f, -74f);
        public static readonly Vector2 Terrace1Max = new Vector2(80f, 24f), Terrace2Max = new Vector2(80f, 14f), Terrace3Max = new Vector2(80f, -2f);
        public static readonly (Vector2 From, Vector2 To)[] RockeryRamps =
        {
            (new Vector2(24f, -14f), new Vector2(31.5f, -14f)),
            (new Vector2(40.5f, 6f), new Vector2(48.5f, 6f)),
            (new Vector2(56.5f, -24f), new Vector2(64.5f, -24f)),
        };
        public const float RampWidth = 4.5f;

        /// <summary>The shed: a raised concrete base, wooden walls, a ramp up to the cracked door.</summary>
        public static readonly Vector2 ShedMin = new Vector2(-38f, -74f), ShedMax = new Vector2(18f, -31f);
        public static readonly Vector2 ShedDoor = new Vector2(0f, -31.4f);
        public static readonly Vector2 ShedRampFrom = new Vector2(0f, -21f), ShedRampTo = new Vector2(0f, -31.6f);
        public const float ShedRampWidth = 6.5f;

        public static readonly IReadOnlyList<Vector2[]> Paths = new[]
        {
            new[] { new Vector2(0f, 6f), new Vector2(0f, 26f) },                                                      // camp -> bridge
            new[] { new Vector2(0f, 35f), new Vector2(-8f, 42f), new Vector2(-20f, 49f), new Vector2(-29f, 54f) },     // bridge -> hill
            new[] { new Vector2(2f, 36f), new Vector2(14f, 44f), new Vector2(26f, 50f) },                              // bridge -> pond
            new[] { new Vector2(6f, .5f), new Vector2(22f, 0f), new Vector2(24.5f, -7f), new Vector2(25f, -14f) },     // camp -> gate -> ramp
            new[] { new Vector2(0f, -6f), new Vector2(0f, -21f) },                                                    // camp -> shed ramp
            new[] { new Vector2(-6f, 2f), new Vector2(-26f, 6f), new Vector2(-46f, 3f) },                              // camp -> west meadow
            new[] { new Vector2(31.5f, -14f), new Vector2(38f, -6f), new Vector2(40.5f, 6f) },                         // terrace 1 walk
            new[] { new Vector2(48.5f, 6f), new Vector2(53f, -12f), new Vector2(56.5f, -24f) },                        // terrace 2 walk
        };

        public static readonly IReadOnlyList<GardenRegion> Regions = new[]
        {
            new GardenRegion { Area = GardenArea.Camp, Name = "CAMP", Hint = "", Min = new Vector2(-11f, -11f), Max = new Vector2(11f, 11f), Label = new Vector2(0f, 8f) },
            new GardenRegion { Area = GardenArea.Shed, Name = "THE SHED", Hint = "Dark inside. Something big lives at the back.", Min = ShedMin, Max = ShedMax, Label = new Vector2(-10f, -52f) },
            new GardenRegion { Area = GardenArea.Ditch, Name = "THE DITCH", Hint = "Too deep to cross. Twigs could bridge it.", Min = new Vector2(-70f, 26f), Max = new Vector2(80f, 38f), Label = new Vector2(-40f, 31f) },
            new GardenRegion { Area = GardenArea.Hill, Name = "THE HILL", Hint = "Something shines on the top.", Min = new Vector2(-70f, 38f), Max = new Vector2(-12f, 80f), Label = HillTop },
            new GardenRegion { Area = GardenArea.Pond, Name = "THE POND", Hint = "Still water. Mind the edge.", Min = new Vector2(16f, 38f), Max = new Vector2(80f, 80f), Label = PondCenter },
            new GardenRegion { Area = GardenArea.Rockery, Name = "THE ROCKERY", Hint = "Stones that sleep, plates, gates and terraces.", Min = new Vector2(RockeryFenceX, -76f), Max = new Vector2(80f, 26f), Label = new Vector2(52f, -30f) },
            new GardenRegion { Area = GardenArea.Lawn, Name = "THE LAWN", Hint = "Seeds, twigs and the ditch to cross.", Min = new Vector2(-70f, -76f), Max = new Vector2(80f, 80f), Label = new Vector2(-30f, 16f) },
        };

        /// <summary>The region at a point (specific regions first, the lawn last).</summary>
        public static GardenRegion RegionAt(Vector3 p)
        {
            foreach (var r in Regions) if (r.Contains(p)) return r;
            return Regions[Regions.Count - 1];
        }

        /// <summary>Builds the garden terrain (deterministic: every day and every test gets the same ground).</summary>
        public static TerrainHeightField BuildTerrain(bool bridgeBuilt)
        {
            var b = new TerrainBuilder(Min, Max, CellSize);
            b.Noise(.6f, 26f, 3).Noise(.28f, 8f, 7);
            // Camp knoll and the west meadow's swell.
            b.Flatten(Vector2.Zero, 9f, CampHeight, 8f);
            b.Mound(new Vector2(-46f, 6f), new Vector2(18f, 13f), 1.6f, .3f);
            b.Hill(new Vector2(-56f, -50f), 10f, 3.2f);              // compost heap
            b.Mound(new Vector2(-30f, -20f), new Vector2(12f, 7f), 1.1f, -.4f);
            // THE HILL (south-west), with a rocky step on its north face.
            b.Hill(HillTop, HillRadius, HillHeight, .18f);
            b.Plateau(new Vector2(-42f, 40f), new Vector2(-30f, 44f), 3.2f, .5f);
            // THE DITCH and THE POND (water fills both to the same level).
            b.Channel(Ditch, DitchWidth, DitchBottom, DitchBank);
            b.Basin(PondCenter, PondRadii, -2.2f, 3.5f);
            b.Water(WaterLevel);
            // THE ROCKERY: three terraces with steep faces and ramps between them.
            b.Plateau(Terrace1Min, Terrace1Max, TerraceStep, .45f);
            b.Plateau(Terrace2Min, Terrace2Max, TerraceStep * 2f, .45f);
            b.Plateau(Terrace3Min, Terrace3Max, TerraceStep * 3f, .45f);
            for (int k = 0; k < RockeryRamps.Length; k++)
            {
                var (from, to) = RockeryRamps[k];
                float h0 = k == 0 ? b.Field.TerrainHeightAt(from.X, from.Y) : TerraceStep * k;
                b.Ramp(from, to, RampWidth, h0, TerraceStep * (k + 1));
            }
            // THE SHED on its raised base, with the ramp up to the door.
            b.Plateau(ShedMin, ShedMax, ShedFloor, .35f);
            b.Level(ShedMin, ShedMax, ShedFloor);
            float rampFoot = b.Field.TerrainHeightAt(ShedRampFrom.X, ShedRampFrom.Y);
            b.Ramp(ShedRampFrom, ShedRampTo, ShedRampWidth, rampFoot, ShedFloor);
            // Bridge deck (walkable once built).
            float deck = MathF.Max(b.Field.TerrainHeightAt(BridgeSite.X, BridgeSite.Z), .2f);
            b.Deck(BridgeDeck, BridgeMin, BridgeMax, deck, bridgeBuilt);

            // Surfaces.
            b.PaintAll((byte)GardenSurface.Grass);
            b.Paint((c, s) => c.X > RockeryFenceX && c.Y < 26f ? (byte)GardenSurface.Gravel : s);
            foreach (var path in Paths) b.PaintPath(path, 2.6f, (byte)GardenSurface.Path, .9f, (byte)GardenSurface.PathEdge);
            b.PaintCircle(HillTop, 5f, (byte)GardenSurface.Moss);
            b.PaintCircle(new Vector2(-48f, 18f), 4f, (byte)GardenSurface.Clover);
            b.PaintCircle(new Vector2(10f, 18f), 3f, (byte)GardenSurface.Clover);
            b.PaintCircle(new Vector2(-14f, 62f), 3.5f, (byte)GardenSurface.Clover);
            b.PaintRect(ShedMin - new Vector2(.6f, .6f), ShedMax + new Vector2(.6f, .6f), (byte)GardenSurface.Concrete);
            b.PaintRect(ShedMin + new Vector2(1f, 1f), ShedMax - new Vector2(1f, 1f), (byte)GardenSurface.Planks);
            b.PaintRect(new Vector2(-3.2f, -31.5f), new Vector2(3.2f, -21f), (byte)GardenSurface.Concrete);
            b.PaintUnderWater(.05f, (byte)GardenSurface.Soil);
            b.PaintSteep(MathHelper.ToRadians(40f), (byte)GardenSurface.Rock);
            return b.Field;
        }

        public static bool BridgeBuilt(TerrainHeightField field) => field?.Deck(BridgeDeck)?.Enabled ?? false;
    }
}
