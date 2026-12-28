using System;
using System.Linq;
using System.Text.Json;
using ECS_Base.Mechanics.Challenges.Data;
using ECS_Base.Mechanics.Codex.Data;
using ECS_Base.Mechanics.Economy.Systems;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.VectorArena.Codex;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vector_challenges.json (version 1): Arcade challenge progress. Its own file (the meta save's format is pinned).
    /// { "Version": 1, "Migrated": true, "Lifetime": { "kills": 412, "kills@2": 80, ... }, "Completed": ["spread-60-kills"],
    /// "Granted": ["weapon.Piercer", ...] }. Granted = rewards kept from before challenges existed.
    /// </summary>
    public sealed class ArenaChallengeSaveData : ChallengeRecord
    {
        public const int CurrentVersion = 1;
        public int Version { get; set; } = CurrentVersion;
        /// <summary>The pre-challenge saves have been looked at once (see <see cref="ArenaChallengeProgress.Migrate"/>).</summary>
        public bool Migrated { get; set; }
        /// <summary>vr2 goals: CORE earned by goals and not yet paid (paid at the next ranked Arcade game over).</summary>
        public int PendingCore { get; set; }

        public void Normalize()
        {
            NormalizeRecord();
            PendingCore = Math.Max(0, PendingCore);
            Completed = Completed.Where(id => ArenaChallenges.Book.Get(id) != null).ToList(); // a removed challenge is forgotten
        }

        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
        public string ToJson() => JsonSerializer.Serialize(this, Options);

        public static ArenaChallengeSaveData FromJson(string json)
        {
            var data = JsonSerializer.Deserialize<ArenaChallengeSaveData>(json, Options) ?? throw new JsonException("empty challenge save");
            data.Normalize();
            return data;
        }
    }

    /// <summary>
    /// The live challenge progress. Tests use the in-memory store; only the running game installs the file store
    /// (<see cref="UseGameSave"/>), so tests never touch real saves.
    /// </summary>
    public static class ArenaChallengeProgress
    {
        public const string FileName = "vector_challenges.json";

        private static readonly object Gate = new();
        private static ITextSaveStore _store = new MemoryTextSaveStore();
        private static ArenaChallengeSaveData _data;

        public static ITextSaveStore Store
        {
            get => _store;
            set { lock (Gate) { _store = value ?? new MemoryTextSaveStore(); _data = null; } }
        }

        public static ArenaChallengeSaveData Data
        {
            get
            {
                lock (Gate)
                {
                    if (_data != null) return _data;
                    if (!_store.TryRead(ArenaChallengeSaveData.FromJson, out _data)) { _data = new ArenaChallengeSaveData(); _data.Normalize(); }
                    return _data;
                }
            }
        }

        public static void UseGameSave()
        {
            if (_store is FileTextSaveStore) return;
            Store = new FileTextSaveStore(() => SaveLocation.File(FileName));
        }

        /// <summary>Forgets the loaded data (tests).</summary>
        public static void Reset() { lock (Gate) _data = null; }

        /// <summary>Footage only (autoplay "challenges:fresh"): a brand-new player's progress, already migrated.</summary>
        public static void ResetToFresh()
        {
            lock (Gate) { _data = new ArenaChallengeSaveData { Migrated = true }; _data.Normalize(); }
            Persist();
        }

        public static bool IsUnlocked(ArenaLoadoutWeapon weapon) =>
            ArenaChallenges.IsStarter(weapon) || Data.HasReward(ArenaChallenges.Book, ArenaChallenges.Reward(weapon));

        public static bool IsUnlocked(ArenaLoadoutAbility ability) =>
            ArenaChallenges.IsStarter(ability) || Data.HasReward(ArenaChallenges.Book, ArenaChallenges.Reward(ability));

        /// <summary>Progress toward <paramref name="challenge"/> outside a run (lifetime challenges; run ones show 0 until done).</summary>
        public static int Progress(ChallengeDefinition challenge, ChallengeRun run = null) => ChallengeTracker.Progress(challenge, Data, run);

        /// <summary>
        /// Once per save: a player from before challenges existed keeps everything. Any Arcade progress (a best score,
        /// CORE, a module beyond the free one, a VOLTAGE tier) unlocks every weapon and ability; otherwise each weapon or
        /// ability already equipped or used (Codex) is kept. Ships are untouched (owned ones stay owned in vector_ships.json).
        /// True when something changed (then persist).
        /// </summary>
        public static bool Migrate(ArenaChallengeSaveData data, in ArenaMetaProgressionComponent meta, ArenaArcadeSaveData arcade, CodexLog codex)
        {
            if (data.Migrated) return false;
            data.Migrated = true;
            bool progress = meta.BestScore > 0 || meta.Currency > 0 || (meta.UnlockedMetaMask & ~1) != 0;
            if (arcade != null)
            {
                progress |= arcade.Voltage != null && arcade.Voltage.UnlockedTier > 0;
                for (int i = 1; i < (arcade.ModuleRanks?.Length ?? 0); i++) progress |= arcade.ModuleRanks[i] > 0;
                if (arcade.ModuleRanks != null && arcade.ModuleRanks.Length > 0) progress |= arcade.ModuleRanks[0] > 1;
            }
            if (progress)
            {
                foreach (var reward in ArenaChallenges.LoadoutRewards()) data.Grant(reward);
                return true;
            }
            foreach (ArenaLoadoutWeapon weapon in Enum.GetValues(typeof(ArenaLoadoutWeapon)))
            {
                if (ArenaChallenges.IsStarter(weapon)) continue;
                bool used = weapon == meta.PrimaryWeapon || weapon == meta.SecondaryWeapon || (codex != null && codex.Get(VectorCodexIds.Weapon(weapon), CodexStats.Uses) > 0);
                if (used) data.Grant(ArenaChallenges.Reward(weapon));
            }
            foreach (ArenaLoadoutAbility ability in Enum.GetValues(typeof(ArenaLoadoutAbility)))
            {
                if (ArenaChallenges.IsStarter(ability)) continue;
                bool used = ability == meta.Ability || (codex != null && codex.Get(VectorCodexIds.Ability(ability), CodexStats.Uses) > 0);
                if (used) data.Grant(ArenaChallenges.Reward(ability));
            }
            return true;
        }

        /// <summary>Called once the other saves are loaded (ArenaMetaSystem, after the Codex).</summary>
        public static void Prepare(in ArenaMetaProgressionComponent meta)
        {
            if (Migrate(Data, meta, ArenaArcadeProgress.Data, VectorCodex.Log)) Persist();
            // A challenge-earned ship lives in vector_ships.json like a Story one: make sure a completed one is there.
            foreach (var ship in Enum.GetValues(typeof(ArenaShip)).Cast<ArenaShip>())
                if (ship != ArenaShip.Vector && Data.HasReward(ArenaChallenges.Book, ArenaChallenges.Reward(ship))) ArenaShipProgress.Unlock(ship);
        }

        public static void Persist()
        {
            ArenaChallengeSaveData data;
            lock (Gate) data = _data;
            if (data == null) return;
            string json;
            lock (data) json = data.ToJson();
            _store.Write(json);
        }
    }
}
