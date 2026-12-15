using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Components
{
    /// <summary>
    /// One level of a shift (world singleton, main loop only): which level it is, what the next request carries,
    /// and the lift panel's state. Level time feeds the level-pressure hook (cave-ins come next).
    /// </summary>
    public struct DigLevelComponent
    {
        public DigShiftState Shift;
        public int Level;
        public int BiomeIndex;
        public bool Station;
        /// <summary>No drill license: a station offers no fuel refill (DigLiftPanel.Choices).</summary>
        public bool FuelLocked;
        public bool Last;
        public float LevelTime;
        /// <summary>Height of this level in world pixels (added to the depth offset on GO DEEPER).</summary>
        public float LevelHeight;
        public bool PanelOpen;
        public int PanelIndex;
        /// <summary>GO DEEPER was chosen: the world is being rebuilt, ignore input.</summary>
        public bool Leaving;
        public string PanelNotice;
        public float PanelNoticeTime;

        public DigBiome Biome => DigShiftRules.Biomes[System.Math.Clamp(BiomeIndex, 0, DigShiftRules.Biomes.Length - 1)];
    }

    /// <summary>The lift at the bottom of a level (F opens the CLOCK OUT / GO DEEPER panel).</summary>
    public struct DigLiftComponent
    {
        public bool Station;
    }

    /// <summary>A lift cage drawn by the styled painter (the arrival cage at the entry, the lift's cage at the bottom).</summary>
    public struct DigLiftCageComponent
    {
        /// <summary>The cage the player arrived in (open gate, no beacon).</summary>
        public bool Arrived;
        public bool Station;
    }

    public enum DigPickupKind { Fuel, BombCharge }

    /// <summary>Something lying in a level, taken on touch: a fuel canister or a bomb charge.</summary>
    public struct DigPickupComponent
    {
        public DigPickupKind Kind;
        public float Amount;

        public DigPickupComponent(DigPickupKind kind, float amount)
        {
            Kind = kind;
            Amount = amount;
        }
    }

    /// <summary>Placeholder marker for a rescue spot (inmates come with the progression step).</summary>
    public struct DigRescueSpotComponent { }
}
