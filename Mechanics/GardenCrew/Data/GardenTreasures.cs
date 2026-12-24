using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    public enum GardenArea { Camp, Lawn, Rockery, Shed, Ditch, Hill, Pond, FlowerBed, UnderDeck, Compost, OldTree }

    public enum TreasureShape { Dial, Thimble, Marble, Button, Spool, Coin }

    /// <summary>A treasure to bring home. <see cref="Id"/> is its save bit: only append.</summary>
    public sealed class TreasureDef
    {
        public int Id;
        public string Name = string.Empty;
        public bool IsDialPiece;
        public float Weight;
        public int MaxCarriers;
        public GardenArea Area;
        public Vector3 Position;
        public TreasureShape Shape;
        public Color Color;
        /// <summary>Dropped by a creature instead of lying in the garden (-1 = lies in the garden).</summary>
        public bool FromBoss;
    }

    /// <summary>The treasures and the six dial pieces (the win goal).</summary>
    public static class GardenTreasures
    {
        public const int DialPieces = 6;

        public static readonly IReadOnlyList<TreasureDef> All = new[]
        {
            new TreasureDef { Id = 0, Name = "DIAL PIECE I", IsDialPiece = true, Weight = 5, MaxCarriers = 12, Area = GardenArea.Hill, Position = new Vector3(-36f, 0f, 58f), Shape = TreasureShape.Dial, Color = new Color(250, 214, 88) },
            new TreasureDef { Id = 1, Name = "THIMBLE", Weight = 2, MaxCarriers = 6, Area = GardenArea.Pond, Position = new Vector3(22f, 0f, 62f), Shape = TreasureShape.Thimble, Color = new Color(196, 204, 214) },
            new TreasureDef { Id = 2, Name = "GLASS MARBLE", Weight = 1, MaxCarriers = 4, Area = GardenArea.Lawn, Position = new Vector3(-50f, 0f, 16f), Shape = TreasureShape.Marble, Color = new Color(110, 200, 236) },
            new TreasureDef { Id = 3, Name = "DIAL PIECE II", IsDialPiece = true, Weight = 6, MaxCarriers = 12, Area = GardenArea.Rockery, Position = new Vector3(73f, 0f, 8f), Shape = TreasureShape.Dial, Color = new Color(250, 214, 88) },
            new TreasureDef { Id = 4, Name = "BRASS BUTTON", Weight = 3, MaxCarriers = 8, Area = GardenArea.Rockery, Position = new Vector3(73f, 0f, -31f), Shape = TreasureShape.Button, Color = new Color(214, 164, 70) },
            new TreasureDef { Id = 5, Name = "SPOOL OF THREAD", Weight = 3, MaxCarriers = 8, Area = GardenArea.Rockery, Position = new Vector3(37f, 0f, -34f), Shape = TreasureShape.Spool, Color = new Color(214, 92, 120) },
            new TreasureDef { Id = 6, Name = "DIAL PIECE III", IsDialPiece = true, Weight = 8, MaxCarriers = 16, Area = GardenArea.Shed, Position = new Vector3(-31f, 0f, -66f), Shape = TreasureShape.Dial, Color = new Color(250, 214, 88) },
            new TreasureDef { Id = 7, Name = "OLD COIN", Weight = 2, MaxCarriers = 6, Area = GardenArea.Shed, Position = new Vector3(10f, 0f, -48f), Shape = TreasureShape.Coin, Color = new Color(206, 176, 96) },
            new TreasureDef { Id = 8, Name = "DIAL PIECE IV", IsDialPiece = true, Weight = 10, MaxCarriers = 20, Area = GardenArea.Shed, Position = new Vector3(8f, 0f, -66f), Shape = TreasureShape.Dial, Color = new Color(250, 214, 88), FromBoss = true },
            // Round 4 (2026-12-24): the bigger garden.
            new TreasureDef { Id = 9, Name = "BOTTLE CAP", Weight = 2, MaxCarriers = 6, Area = GardenArea.Compost, Position = new Vector3(-56f, 0f, -50f), Shape = TreasureShape.Coin, Color = new Color(206, 70, 58) },
            new TreasureDef { Id = 10, Name = "DIAL PIECE V", IsDialPiece = true, Weight = 12, MaxCarriers = 24, Area = GardenArea.UnderDeck, Position = new Vector3(-62f, 0f, -30f), Shape = TreasureShape.Dial, Color = new Color(250, 214, 88) },
            new TreasureDef { Id = 11, Name = "DIAL PIECE VI", IsDialPiece = true, Weight = 8, MaxCarriers = 16, Area = GardenArea.Pond, Position = new Vector3(44f, 0f, 57.2f), Shape = TreasureShape.Dial, Color = new Color(250, 214, 88) },
            new TreasureDef { Id = 12, Name = "BLUE BEAD", Weight = 1, MaxCarriers = 4, Area = GardenArea.OldTree, Position = new Vector3(-63f, 0f, 43f), Shape = TreasureShape.Marble, Color = new Color(60, 90, 220) },
        };

        public static int TreasureCount
        {
            get { int n = 0; foreach (var t in All) if (!t.IsDialPiece) n++; return n; }
        }

        public static TreasureDef Get(int id) => id >= 0 && id < All.Count ? All[id] : null;
    }
}
