using System;
using System.Linq;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>A hull palette: one color for every ship, or (SIGNAL) each ship's own accent.</summary>
    public sealed class ArenaShipPalette
    {
        public string Id { get; init; }
        public string Name { get; init; }
        /// <summary>The hull color; ignored when <see cref="UsesShipAccent"/>.</summary>
        public Color Hull { get; init; } = Color.White;
        public bool UsesShipAccent { get; init; }
    }

    /// <summary>
    /// Ship colors (round 2 medal rewards): palette swaps of the hull fill, picked per ship on the SHIPS screen (Q / E,
    /// LB / RB) and saved in vector_medals.json. CLASSIC (white, the look every ship had) is always there. Colors stay
    /// light so the hull never reads as an enemy or a bullet. Ids are save keys: append only.
    /// </summary>
    public static class ArenaShipColors
    {
        public const string Classic = "classic", Signal = "signal", Dawn = "dawn", Mint = "mint", Rose = "rose", Chrome = "chrome", Gold = "gold";

        public static readonly ArenaShipPalette[] All =
        {
            new() { Id = Classic, Name = "CLASSIC", Hull = Color.White },
            new() { Id = Signal, Name = "SIGNAL", UsesShipAccent = true },
            new() { Id = Dawn, Name = "DAWN", Hull = new Color(255, 222, 160) },
            new() { Id = Mint, Name = "MINT", Hull = new Color(178, 255, 216) },
            new() { Id = Rose, Name = "ROSE", Hull = new Color(255, 196, 222) },
            new() { Id = Chrome, Name = "CHROME", Hull = new Color(206, 216, 232) },
            new() { Id = Gold, Name = "GOLD", Hull = new Color(255, 212, 96) },
        };

        public static ArenaShipPalette Get(string id) => All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];

        /// <summary>A palette's swatch for menus (SIGNAL shows VECTOR's cyan-white as a stand-in).</summary>
        public static Color Swatch(string id)
        {
            var palette = Get(id);
            return palette.UsesShipAccent ? new Color(126, 225, 246) : palette.Hull;
        }

        public static Color HullOf(ArenaShipPalette palette, ArenaShip ship) => palette.UsesShipAccent ? ArenaShips.Get(ship).Accent : palette.Hull;

        /// <summary>CLASSIC always; the others once their medal reward is earned.</summary>
        public static bool IsUnlocked(string id)
        {
            var palette = Get(id);
            if (palette.Id == Classic) return true;
            var reward = StoryMedalRewards.Track.FirstOrDefault(r => r.Kind == StoryRewardKind.ShipColor && r.ColorId == palette.Id);
            return reward != null && StoryMedalRewards.IsEarned(reward);
        }

        public static ArenaShipPalette[] Unlocked() => All.Where(p => IsUnlocked(p.Id)).ToArray();

        /// <summary>The palette picked for a ship (CLASSIC when none, or when the saved one is locked).</summary>
        public static ArenaShipPalette Selected(ArenaShip ship)
        {
            var colors = StoryMedalProgress.Data.Colors;
            if (colors != null && colors.TryGetValue(ship.ToString(), out var id) && IsUnlocked(id)) return Get(id);
            return All[0];
        }

        /// <summary>The hull fill the ship flies with.</summary>
        public static Color Hull(ArenaShip ship) => HullOf(Selected(ship), ship);

        /// <summary>Steps the ship's palette through the unlocked ones (wraps) and saves. Returns the new palette.</summary>
        public static ArenaShipPalette Cycle(ArenaShip ship, int direction)
        {
            var unlocked = Unlocked();
            int index = Array.FindIndex(unlocked, p => p.Id == Selected(ship).Id);
            int next = ((Math.Max(0, index) + Math.Sign(direction)) % unlocked.Length + unlocked.Length) % unlocked.Length;
            var palette = unlocked[next];
            StoryMedalProgress.Data.Colors[ship.ToString()] = palette.Id;
            StoryMedalProgress.Persist();
            return palette;
        }
    }
}
