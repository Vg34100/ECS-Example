using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.UiSounds;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Ships: the SHIP hero card on both loadouts (Story hangar and Arcade) and the ship select screen (23), a grid of
    /// every ship (locked ones say how to unlock them). Picking an unlocked ship selects it for Story and the Arcade alike
    /// (vector_ships.json); it is put on the player at launch (ApplyToPlayer / the Story loadout).
    /// </summary>
    public partial class ArenaMetaSystem
    {
        public const int ShipScreen = 23;
        /// <summary>The SHIP hero card's entry on the loadout: after LAUNCH (Story) / after the VOLTAGE stepper (Arcade).</summary>
        public const int LoadoutShipEntryStory = 6, LoadoutShipEntryArcade = 11;
        public const int StoryLoadoutEntryCount = 7;

        internal static int LoadoutShipEntry(bool isStory) => isStory ? LoadoutShipEntryStory : LoadoutShipEntryArcade;

        /// <summary>Appends the SHIP hero entry (name, rule, colour, outline) as the loadout's last entry.</summary>
        private static void AppendShipHero(ref UISelectionMenuComponent menu, int index, ArenaShip? shown = null)
        {
            var ship = ArenaShips.Get(shown ?? ArenaShipProgress.Selected); // DAILY: the day's ship
            menu.Entries = Pad(menu.Entries, index, string.Empty).Append(ship.Name).ToArray();
            menu.Details = Pad(menu.Details, index, string.Empty).Append(ship.Rule).ToArray();
            menu.EntryPreviewColors = Pad(menu.EntryPreviewColors, index, Color.White).Append(ship.Accent).ToArray();
            menu.EntryPreviewShapes = Pad(menu.EntryPreviewShapes, index, UIPreviewShape.None).Append(UIPreviewShape.None).ToArray();
            var outlines = new Vector2[index + 1][];
            outlines[index] = ship.Ship == ArenaShip.Vector ? null : ship.Outline; // VECTOR keeps its filled rounded square
            menu.EntryOutlines = outlines;
            menu.LoadoutHero = true;
            menu.LoadoutHeroKicker = shown.HasValue ? "DAILY SHIP" : "SHIP";
        }

        private static T[] Pad<T>(T[] source, int length, T fill)
        {
            var result = Enumerable.Repeat(fill, length).ToArray();
            if (source != null) Array.Copy(source, result, Math.Min(source.Length, length));
            return result;
        }

        /// <summary>Screen 23: one card per ship (six: two rows of three).</summary>
        private static void FillShipMenu(ref UISelectionMenuComponent menu)
        {
            var ships = ArenaShips.All;
            var selected = ArenaShipProgress.Selected;
            menu.Title = "SHIPS";
            menu.Kicker = "REWRITE + ONE RULE";
            menu.Entries = ships.Select(s => s.Name).ToArray();
            menu.Details = ships.Select(s => ArenaShipProgress.IsUnlocked(s.Ship) ? s.Rule : s.UnlockHint).ToArray();
            menu.EntryBadges = ships.Select(s => !ArenaShipProgress.IsUnlocked(s.Ship) ? "LOCKED" : s.Ship == selected ? "FLYING" : string.Empty).ToArray();
            menu.EntryPreviewColors = ships.Select(s => ArenaShipProgress.IsUnlocked(s.Ship) ? s.Accent : new Color(84, 92, 110)).ToArray();
            menu.EntryPreviewShapes = ships.Select(s => s.Ship == ArenaShip.Vector ? UIPreviewShape.RoundedSquare : UIPreviewShape.None).ToArray();
            menu.EntryOutlines = ships.Select(s => s.Ship == ArenaShip.Vector ? null : s.Outline).ToArray();
            menu.GridColumns = 3;
            // A locked ship can be earned in the Arcade too: its challenge, Story route and progress pips.
            menu.EntryCurrentRanks = new int[ships.Length];
            menu.EntryMaxRanks = new int[ships.Length];
            for (int i = 0; i < ships.Length; i++)
            {
                var challenge = ArenaChallenges.For(ships[i].Ship);
                if (challenge == null || ArenaShipProgress.IsUnlocked(ships[i].Ship) || ships[i].Unreleased) continue;
                menu.Details[i] = ChallengeLine(challenge);
                (menu.EntryCurrentRanks[i], menu.EntryMaxRanks[i]) = ChallengePips(challenge);
            }
        }

        /// <summary>Screen 23 confirm: an unlocked ship is selected (saved) and the screen closes; a locked one only buzzes.</summary>
        private static void UpdateShipScreen(ref ArenaMetaProgressionComponent meta, bool confirm, bool isStory)
        {
            if (!confirm) return;
            int index = Math.Clamp(meta.MenuSelection, 0, ArenaShips.Count - 1);
            var ship = ArenaShips.All[index].Ship;
            if (!ArenaShipProgress.Select(ship)) { VectorAudioService.PlayUiSound(UiSound.Locked); return; }
            VectorAudioService.PlayUiSound(UiSound.Equip);
            PopMenuScreen(ref meta);
            meta.MenuSelection = LoadoutShipEntry(isStory);
        }
    }
}
