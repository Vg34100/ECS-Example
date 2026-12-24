using System.Collections.Generic;
using ECS_Base.Mechanics.Economy.Data;
using ECS_Base.Mechanics.Economy.Systems;
using ECS_Base.Mechanics.SideScroller.Data;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>A badge in Burr's shop.</summary>
    public sealed class PipBadge
    {
        public int Index;
        public string Name = "";
        public string Text = "";
        public int Price;
        /// <summary>Badge points it uses when worn.</summary>
        public int Points;
        public ModifierDefinition Effect;
        /// <summary>Set for badges earned in a trial instead of bought (the trial's level id).</summary>
        public string EarnedIn;
    }

    /// <summary>
    /// The 5 badges, as an Economy modifier catalog: owned/worn are bit masks (ModifierFlags) and their effects resolve
    /// through ModifierApplier. Index = save bit: only append.
    /// </summary>
    public static class PipBadges
    {
        public const string Jump = "jump", Run = "run", Glide = "glide", Health = "health", AirJumps = "airjumps";
        public const string Sense = "sense", Keepsake = "keepsake", Toss = "toss", Magnet = "magnet";
        public const int SunstoneSense = 5, KeepsakeBadge = 6, LongToss = 7, SeedMagnet = 8;
        public const int MaxPoints = 3;

        public static readonly PipBadge[] All =
        {
            new PipBadge { Index = 0, Name = "SPRING STEP", Text = "Jump a little higher.", Price = 60, Points = 1,
                Effect = new ModifierDefinition("spring", StatModifier.Multiply(Jump, 1.1f)) },
            new PipBadge { Index = 1, Name = "SWIFT FEET", Text = "Run faster.", Price = 60, Points = 1,
                Effect = new ModifierDefinition("swift", StatModifier.Multiply(Run, 1.15f)) },
            new PipBadge { Index = 2, Name = "FEATHER FALL", Text = "Hold jump to fall slowly.", Price = 90, Points = 1,
                Effect = new ModifierDefinition("feather", StatModifier.Set(Glide, 70f)) },
            new PipBadge { Index = 3, Name = "THICK HIDE", Text = "One more heart.", Price = 120, Points = 2,
                Effect = new ModifierDefinition("hide", StatModifier.Add(Health, 1f)) },
            new PipBadge { Index = 4, Name = "DOUBLE HOP", Text = "Jump once more in the air.", Price = 180, Points = 2,
                Effect = new ModifierDefinition("hop", StatModifier.Add(AirJumps, 1f)) },
            // Round 4: earned in the four trials, not sold.
            new PipBadge { Index = 5, Name = "SUNSTONE SENSE", Text = "Mote hums from far away when a sunstone is near.", Points = 1, EarnedIn = "C-1",
                Effect = new ModifierDefinition("sense", StatModifier.Multiply(Sense, 2.5f)) },
            new PipBadge { Index = 6, Name = "KEEPSAKE", Text = "Power-ups take one more hit before they drop.", Points = 1, EarnedIn = "C-2",
                Effect = new ModifierDefinition("keepsake", StatModifier.Add(Keepsake, 1f)) },
            new PipBadge { Index = 7, Name = "LONG TOSS", Text = "Mote flies farther.", Points = 1, EarnedIn = "C-3",
                Effect = new ModifierDefinition("toss", StatModifier.Multiply(Toss, 1.4f)) },
            new PipBadge { Index = 8, Name = "SEED MAGNET", Text = "Seeds nearby fly to you.", Points = 1, EarnedIn = "C-4",
                Effect = new ModifierDefinition("magnet", StatModifier.Add(Magnet, 56f)) },
        };

        public static bool Wears(int equippedMask, int index) => ModifierFlags.Has(equippedMask, index);

        private static readonly List<ModifierDefinition> Catalog = BuildCatalog();
        private static List<ModifierDefinition> BuildCatalog()
        {
            var list = new List<ModifierDefinition>();
            foreach (var b in All) list.Add(b.Effect);
            return list;
        }

        public static int PointsUsed(int equippedMask)
        {
            int n = 0;
            foreach (var b in All) if (ModifierFlags.Has(equippedMask, b.Index)) n += b.Points;
            return n;
        }

        public static bool CanWear(int equippedMask, int index) =>
            ModifierFlags.Has(equippedMask, index) || PointsUsed(equippedMask) + All[index].Points <= MaxPoints;

        public static float Resolve(int equippedMask, string stat, float baseValue) => ModifierApplier.Resolve(Catalog, equippedMask, stat, baseValue);

        /// <summary>The hero's tuning with the worn badges applied.</summary>
        public static SideScrollerTuning Apply(SideScrollerTuning t, int equippedMask)
        {
            t.JumpSpeed = Resolve(equippedMask, Jump, t.JumpSpeed);
            t.RunSpeed = Resolve(equippedMask, Run, t.RunSpeed);
            t.HeldJumpMaxFall = Resolve(equippedMask, Glide, t.HeldJumpMaxFall);
            t.AirJumps = (int)Resolve(equippedMask, AirJumps, t.AirJumps);
            return t;
        }

        public static int MaxHealth(int equippedMask) => (int)Resolve(equippedMask, Health, PipTuning.BaseHealth);
    }
}
