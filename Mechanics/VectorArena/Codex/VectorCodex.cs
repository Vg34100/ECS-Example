using System;
using System.Text;
using ECS_Base.Mechanics.Codex.Data;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Codex
{
    /// <summary>VECTOR's seven bosses as the Codex knows them (ECHO is a Story duel on the Brain body; it gets its own entry).</summary>
    public enum VectorCodexBoss { Watcher, Divider, FalseMind, King, Insect, Echo, Chorus, Architect, Firewall, PrismQueen } // append only (vr2-finale: the Arcade final bosses)

    /// <summary>Stable codex ids (save keys: never rename a shipped one).</summary>
    public static class VectorCodexIds
    {
        public const string Enemies = "enemies", Bosses = "bosses", Weapons = "weapons", Abilities = "abilities",
            Upgrades = "upgrades", Modules = "modules", Story = "story";

        public static string Enemy(ArenaEnemyRole role) => "enemy." + Slug(role.ToString());
        public static string Boss(VectorCodexBoss boss) => "boss." + Slug(boss.ToString());
        public static string Weapon(ArenaLoadoutWeapon weapon) => "weapon." + Slug(weapon.ToString());
        public static string Ability(ArenaLoadoutAbility ability) => "ability." + Slug(ability.ToString());
        public static string Upgrade(ArenaUpgradeKind upgrade) => "upgrade." + Slug(upgrade.ToString());
        public static string Evolution(ArenaEvolutionKind evolution) => "evolution." + Slug(evolution.ToString());
        public static string Module(ArenaMetaUpgrade module) => "module." + Slug(module.ToString());
        public static string Firmware(int track) => "firmware." + (track == StoryFirmware.Hull ? "hull" : track == StoryFirmware.Primary ? "primary" : "ability");
        public static string Attachment(int index) => "attachment." + Slug(StoryAttachments.Names[index].Replace(' ', '-').ToLowerInvariant());
        public static string Lore(string key) => "lore." + key;

        public static VectorCodexBoss BossFor(ArenaBossKind kind) => kind switch
        {
            ArenaBossKind.Eye => VectorCodexBoss.Watcher,
            ArenaBossKind.Worm => VectorCodexBoss.Divider,
            ArenaBossKind.Brain => VectorCodexBoss.FalseMind,
            ArenaBossKind.King => VectorCodexBoss.King,
            ArenaBossKind.Insect => VectorCodexBoss.Insect,
            ArenaBossKind.Echo => VectorCodexBoss.Echo,
            ArenaBossKind.Architect => VectorCodexBoss.Architect,
            ArenaBossKind.Firewall => VectorCodexBoss.Firewall,
            ArenaBossKind.PrismQueen => VectorCodexBoss.PrismQueen,
            _ => VectorCodexBoss.Chorus,
        };

        /// <summary>"FalseMind" -> "false-mind", "kinetic-thruster" stays.</summary>
        public static string Slug(string name)
        {
            var builder = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (char.IsUpper(c) && i > 0 && name[i - 1] != '-') builder.Append('-');
                builder.Append(char.ToLowerInvariant(c));
            }
            return builder.ToString();
        }
    }

    /// <summary>
    /// VECTOR's codex: the live <see cref="CodexLog"/>, where it is saved (vector_codex.json in the game, memory until
    /// the game installs the file store, so tests never touch real saves), seeding for existing players, and the
    /// gameplay hooks (weapon fired, ability used, upgrade picked). Kills and encounters come from CodexTrackingSystem.
    /// </summary>
    public static class VectorCodex
    {
        public const string FileName = "vector_codex.json";
        /// <summary>Enemies this close to the player are logged.</summary>
        public const float ObserverRadius = 360f;

        private static readonly object Gate = new();
        private static ICodexStore _store = new MemoryCodexStore();
        private static CodexLog _log;
        private static bool _needsFirstSeed;
        private static int _lastLoggedCount = -1;

        /// <summary>Where the codex is saved. Setting it drops the loaded log (the next access loads from the new store).</summary>
        public static ICodexStore Store
        {
            get => _store;
            set { lock (Gate) { _store = value ?? new MemoryCodexStore(); _log = null; } }
        }

        /// <summary>True when the log came from a save; false for a fresh log (it gets seeded on <see cref="Prepare"/>).</summary>
        public static bool LoadedFromSave { get; private set; }

        public static CodexLog Log
        {
            get
            {
                lock (Gate)
                {
                    if (_log != null) return _log;
                    if (_store.TryLoad(out var loaded) && loaded != null) { _log = loaded; LoadedFromSave = true; _needsFirstSeed = false; }
                    else { _log = new CodexLog(); _log.MarkDirty(); LoadedFromSave = false; _needsFirstSeed = true; }
                    return _log;
                }
            }
        }

        /// <summary>The game's store: vector_codex.json in the (possibly sandboxed) save folder. Idempotent across restarts.</summary>
        public static void UseGameSave()
        {
            if (_store is FileCodexStore) return;
            Store = new FileCodexStore(() => SaveLocation.File(FileName));
        }

        /// <summary>Forgets the loaded log (tests).</summary>
        public static void Reset() { lock (Gate) { _log = null; } }

        /// <summary>
        /// Brings the log up to date with the other saves: first-load seeding for players who had no codex yet, then
        /// everything the saves prove right now (owned modules, printed items, firmware, story lore).
        /// </summary>
        public static void Prepare(in ArenaMetaProgressionComponent meta, VectorStorySaveData story)
        {
            var log = Log;
            bool seed;
            lock (Gate) { seed = _needsFirstSeed; _needsFirstSeed = false; }
            if (seed) VectorCodexSeeding.SeedFirstLoad(log, meta, story);
            VectorCodexSeeding.ApplyDerived(log, meta, story);
        }

        public static void SaveIfDirty()
        {
            CodexLog log;
            lock (Gate) log = _log;
            if (log == null || !log.IsDirty) return;
            _store.Save(log);
            log.MarkClean();
            int discovered = log.DiscoveredIds().Length;
            if (_store is FileCodexStore && discovered != _lastLoggedCount) { _lastLoggedCount = discovered; Console.WriteLine($"[codex] saved: {discovered} entries discovered"); }
        }

        // ---- gameplay hooks ----
        public static void WeaponFired(ArenaLoadoutWeapon weapon) => Use(Log, VectorCodexIds.Weapon(weapon), CodexStats.Uses);
        public static void AbilityUsed(ArenaLoadoutAbility ability) => Use(Log, VectorCodexIds.Ability(ability), CodexStats.Uses);
        public static void UpgradePicked(ArenaUpgradeKind upgrade) => Use(Log, VectorCodexIds.Upgrade(upgrade), CodexStats.Picks);
        public static void EvolutionTaken(ArenaEvolutionKind evolution) => Use(Log, VectorCodexIds.Evolution(evolution), CodexStats.Picks);

        /// <summary>Discovers <paramref name="id"/> and adds one to <paramref name="stat"/>.</summary>
        public static void Use(CodexLog log, string id, string stat)
        {
            if (log == null) return;
            log.Discover(id);
            log.Add(id, stat);
        }
    }
}
