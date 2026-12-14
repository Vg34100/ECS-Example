using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vector_ships.json (version 1): which ships are unlocked and which one is selected. Its own small file because a
    /// ship is shared by Story (where it is unlocked) and the Arcade (where it is used too): the story save is campaign
    /// progress and the arcade save is Arcade-only, and vector-arena-meta.json's format is pinned.
    /// { "Version": 1, "Unlocked": ["Needle", ...], "Selected": "Vector", "StoryChecked": true,
    /// "StoryShipsChecked": ["Needle", "Echo", "Anchor", "Tether", "Prism"] } (Prism = the finished campaign was looked at). Names are ArenaShip
    /// names; unknown names are dropped on load.
    /// </summary>
    public sealed class ArenaShipSaveData
    {
        public const int CurrentVersion = 1;
        public int Version { get; set; } = CurrentVersion;
        public List<string> Unlocked { get; set; } = new();
        public string Selected { get; set; } = nameof(ArenaShip.Vector);
        /// <summary>Old Story progress has been looked at once (ships for missions already cleared).</summary>
        public bool StoryChecked { get; set; }
        /// <summary>
        /// Ships whose Story mission has been looked at (TETHER came with Act III, after StoryChecked saves existed; a save
        /// with StoryChecked and no list has had NEEDLE, ECHO and ANCHOR looked at).
        /// </summary>
        public List<string> StoryShipsChecked { get; set; }

        public void Normalize()
        {
            Unlocked = (Unlocked ?? new List<string>())
                .Where(n => Enum.TryParse<ArenaShip>(n, true, out var s) && s != ArenaShip.Vector)
                .Select(n => Enum.Parse<ArenaShip>(n, true).ToString()).Distinct().ToList();
            if (!Enum.TryParse<ArenaShip>(Selected ?? "", true, out var selected) || !IsUnlocked(selected)) selected = ArenaShip.Vector;
            Selected = selected.ToString();
        }

        public bool IsUnlocked(ArenaShip ship) => ship == ArenaShip.Vector || (Unlocked?.Contains(ship.ToString()) ?? false);

        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
        public string ToJson() => JsonSerializer.Serialize(this, Options);

        public static ArenaShipSaveData FromJson(string json)
        {
            var data = JsonSerializer.Deserialize<ArenaShipSaveData>(json, Options) ?? throw new JsonException("empty ship save");
            data.Normalize();
            return data;
        }
    }

    /// <summary>
    /// The live ship progress. Tests use the in-memory store; only the running game installs the file store
    /// (<see cref="UseGameSave"/>), so tests never touch real saves.
    /// </summary>
    public static class ArenaShipProgress
    {
        public const string FileName = "vector_ships.json";

        /// <summary>The Story mission whose captured unit unlocks each ship.</summary>
        public static readonly (ArenaShip ship, string missionId)[] StoryUnlocks =
        {
            (ArenaShip.Needle, "dark-sector"), (ArenaShip.Echo, "echo"), (ArenaShip.Anchor, "collapse"), (ArenaShip.Tether, "hive"),
        };

        /// <summary>The ship a finished campaign unlocks (PRISM).</summary>
        public const ArenaShip CampaignShip = ArenaShip.Prism;

        /// <summary>The Story ending: unlocks <see cref="CampaignShip"/> once the campaign is complete. True the first time.</summary>
        public static bool NoteCampaign(VectorStorySaveData story) => story != null && story.CampaignComplete && Unlock(CampaignShip);

        /// <summary>The ships the first migration (StoryChecked, Act II) looked at.</summary>
        private static readonly ArenaShip[] FirstChecked = { ArenaShip.Needle, ArenaShip.Echo, ArenaShip.Anchor };

        private static readonly object Gate = new();
        private static ITextSaveStore _store = new MemoryTextSaveStore();
        private static ArenaShipSaveData _data;

        public static ITextSaveStore Store
        {
            get => _store;
            set { lock (Gate) { _store = value ?? new MemoryTextSaveStore(); _data = null; } }
        }

        public static ArenaShipSaveData Data
        {
            get
            {
                lock (Gate)
                {
                    if (_data != null) return _data;
                    if (!_store.TryRead(ArenaShipSaveData.FromJson, out _data)) { _data = new ArenaShipSaveData(); _data.Normalize(); }
                    return _data;
                }
            }
        }

        public static void UseGameSave()
        {
            if (_store is FileTextSaveStore) return;
            Store = new FileTextSaveStore(() => SaveLocation.File(FileName));
        }

        public static void Reset() { lock (Gate) _data = null; }

        public static bool IsUnlocked(ArenaShip ship) => !ArenaShips.Get(ship).Unreleased && Data.IsUnlocked(ship);

        /// <summary>The selected ship (VECTOR if the saved one is locked).</summary>
        public static ArenaShip Selected =>
            Enum.TryParse<ArenaShip>(Data.Selected, true, out var ship) && IsUnlocked(ship) ? ship : ArenaShip.Vector;

        /// <summary>Unlocks a ship (saved at once). True the first time.</summary>
        public static bool Unlock(ArenaShip ship)
        {
            var data = Data;
            if (ship == ArenaShip.Vector || data.IsUnlocked(ship)) return false;
            data.Unlocked.Add(ship.ToString());
            Persist();
            return true;
        }

        /// <summary>Selects an unlocked ship (saved). False when it is locked.</summary>
        public static bool Select(ArenaShip ship)
        {
            if (!IsUnlocked(ship)) return false;
            Data.Selected = ship.ToString();
            Persist();
            return true;
        }

        /// <summary>
        /// Once per save: a player who already cleared a ship's mission before ships existed gets that ship. True when
        /// something changed (it is then persisted).
        /// </summary>
        public static bool MigrateFromStory(ArenaShipSaveData data, VectorStorySaveData story, StoryCampaign campaign)
        {
            if (story == null || campaign == null) return false;
            var looked = data.StoryShipsChecked ??= data.StoryChecked ? FirstChecked.Select(s => s.ToString()).ToList() : new List<string>();
            bool changed = !data.StoryChecked;
            data.StoryChecked = true;
            foreach (var (ship, missionId) in StoryUnlocks)
            {
                if (looked.Contains(ship.ToString())) continue;
                looked.Add(ship.ToString());
                changed = true;
                int index = campaign.IndexOf(missionId);
                if (index >= 0 && StoryProgress.IsCompleted(story, campaign, index) && !data.IsUnlocked(ship)) data.Unlocked.Add(ship.ToString());
            }
            // PRISM: a finished campaign (it came after the other ships, so old complete saves get it here, once).
            if (!looked.Contains(CampaignShip.ToString()))
            {
                looked.Add(CampaignShip.ToString());
                changed = true;
                if (story.CampaignComplete && !data.IsUnlocked(CampaignShip)) data.Unlocked.Add(CampaignShip.ToString());
            }
            return changed;
        }

        /// <summary>Called once the saves are loaded (ArenaMetaSystem).</summary>
        public static void Prepare(VectorStorySaveData story, StoryCampaign campaign)
        {
            if (MigrateFromStory(Data, story, campaign)) Persist();
        }

        public static void Persist()
        {
            ArenaShipSaveData data;
            lock (Gate) data = _data;
            if (data == null) return;
            _store.Write(data.ToJson());
        }
    }
}
