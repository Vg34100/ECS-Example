using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Systems;

namespace ECS_Base.Mechanics.Hike.Playtest
{
    /// <summary>
    /// Round 4 footage keys (fishing + journal): fishspot:&lt;n|name&gt; (the fish bot fishes there: n = 1-based fishing
    /// spot in map order, or a spot name like fish-lake), fishlog:N (the first N fish of the table caught once),
    /// journal:&lt;quests|gear|collections|keys|creatures&gt; (the journal bot opens that tab), journaldemo (a mid-game
    /// save: met everyone nearby, some errands, gear, collections, creatures and fish, so every tab has something).
    /// </summary>
    public sealed partial class HikeScenario
    {
        public string FishSpot;
        public int FishLog = -1;
        public HikeJournalTab? JournalTab;
        public bool JournalDemo;

        private void ParseRound4Ui(string key, string value)
        {
            switch (key)
            {
                case "fishspot": FishSpot = value; SkipTitle = true; break;
                case "fishlog": int.TryParse(value, out FishLog); break;
                case "journal":
                    JournalTab = value switch
                    {
                        "gear" => HikeJournalTab.Gear,
                        "collections" or "collection" => HikeJournalTab.Collections,
                        "keys" or "keyitems" or "items" => HikeJournalTab.KeyItems,
                        "creatures" or "journal" or "fish" => HikeJournalTab.Creatures,
                        _ => HikeJournalTab.Quests,
                    };
                    SkipTitle = true;
                    break;
                case "journaldemo": JournalDemo = true; SkipTitle = true; break;
            }
        }

        private void ApplyRound4Ui(World world, HikeGame game)
        {
            var p = game.Progress;
            if (FishSpot != null) p.Set(HikeFlags.Met(4)); // the rod
            if (FishLog > 0)
                for (int i = 0; i < Math.Min(FishLog, HikeFish.All.Length); i++) { p.FishLog[HikeFish.All[i].Id] = 1 + i % 3; p.FishCaught += 1 + i % 3; }
            if (JournalDemo) HikeCheats.JournalDemo(world, game);
            if (JournalTab.HasValue) game.Journal.Tab = JournalTab.Value;
        }

        /// <summary>The fishing spot a fishspot: value names (null if none).</summary>
        public HikeMarkerSpot? FishSpotFor(HikeGame game)
        {
            if (FishSpot == null) return null;
            var spots = HikeCheats.FishingSpots(game);
            if (int.TryParse(FishSpot, out int n)) return n >= 1 && n <= spots.Count ? spots[n - 1] : (HikeMarkerSpot?)null;
            foreach (var (name, tile) in HikeWorldMap.Spots)
                if (name == FishSpot)
                    foreach (var s in spots) if (Math.Abs(s.Tile.X - tile.X) <= 1 && Math.Abs(s.Tile.Y - tile.Y) <= 1) return s;
            return null;
        }
    }

    public static partial class HikeCheats
    {
        /// <summary>Fishing spots in map order (top to bottom, left to right).</summary>
        public static List<HikeMarkerSpot> FishingSpots(HikeGame game) =>
            game.Terrain.Markers.Where(m => m.Kind == HikeMarker.FishingSpot).ToList();

        /// <summary>A believable mid-game save for journal stills.</summary>
        public static void JournalDemo(World world, HikeGame game)
        {
            var p = game.Progress;
            foreach (int npc in new[] { 1, 2, 3, 4, 5, 6, 7, 9, 11, 12 }) p.Set(HikeFlags.Met(npc));
            p.Set(HikeFlags.LunchCarried); p.Set(HikeFlags.LunchDelivered);
            p.Set(HikeFlags.SpoolAsked); p.Set(HikeFlags.SpoolCarried); p.Set(HikeFlags.SpoolDelivered);
            p.Set(HikeFlags.LetterCarried);
            p.Set(HikeFlags.BeesAsked);
            p.Set(HikeFlags.CompassBought);
            GiveGear(world, game, HikeGear.Climb | HikeGear.Glide | HikeGear.Pound);
            SetSeeds(world, game, 2);
            int i = 0;
            foreach (var m in game.Terrain.Markers)
            {
                if (m.Kind == HikeMarker.Cairn && i < 3) { p.Collected.Add(m.Id); i++; }
                if (m.Kind == HikeMarker.Bee && HikeContent.BeesFound(p) < 1) p.Collected.Add(m.Id);
                if (m.Kind == HikeMarker.Bench && p.Campfires.Count < 7) p.Campfires.Add(m.Id);
                if (m.Kind == HikeMarker.Lookout && HikeContent.Found(p, 'w') < 2) p.Collected.Add(m.Id);
            }
            p.CritterLog[HikeCritterBook.LogKey(HikeCritterKind.Beetle)] = 7;
            p.CritterLog[HikeCritterBook.LogKey(HikeCritterKind.Hopper)] = 3;
            p.CritterLog[HikeCritterBook.LogKey(HikeCritterKind.Moth)] = 2;
            foreach (var (id, n) in new[] { ("silverside", 4), ("perch", 1), ("minnow", 2), ("mooneel", 1) }) { p.FishLog[id] = n; p.FishCaught += n; }
            game.Discovery.RevealAll();
        }
    }
}
