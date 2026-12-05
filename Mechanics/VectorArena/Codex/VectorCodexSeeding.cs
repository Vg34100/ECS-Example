using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Codex.Data;
using ECS_Base.Mechanics.Economy.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Codex
{
    /// <summary>
    /// What the other saves prove the player has seen. <see cref="ApplyDerived"/> runs on every load and while the menus
    /// are open (it only ever adds); <see cref="SeedFirstLoad"/> runs once, when a player who had no codex yet starts the
    /// game, and adds what can only be estimated from history (enemies from the Arcade best score, bosses beaten in Story).
    /// </summary>
    public static class VectorCodexSeeding
    {
        /// <summary>The kit every pilot starts with: known from the start.</summary>
        public static readonly ArenaLoadoutWeapon[] StarterWeapons = { ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.SpreadShot };
        public static readonly ArenaLoadoutAbility[] StarterAbilities = { ArenaLoadoutAbility.Bomb };

        /// <summary>
        /// Arcade best score -> how far into the difficulty clock (seconds + 8 per wave, see ArenaRules.PickEnemyRole) the
        /// player has surely been. Conservative: a score needs that many kills plus time before the clock gets there.
        /// </summary>
        public static readonly (int Score, float Clock)[] ScoreClock =
        {
            (1, 15f), (2000, 50f), (5000, 100f), (8000, 155f),
        };

        /// <summary>
        /// Enemy roles every clear of a Story mission spawns, whatever the route (read off Story/Missions/*.cs; route-only
        /// waves are left out). Boss missions are covered by their boss.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, ArenaEnemyRole[]> StoryMissionEnemies = new Dictionary<string, ArenaEnemyRole[]>
        {
            ["signal-wake"] = new[] { ArenaEnemyRole.Chaser, ArenaEnemyRole.Shooter },
            ["debris-run"] = new[] { ArenaEnemyRole.Seeker, ArenaEnemyRole.Hunter },
            ["relay-siege"] = new[] { ArenaEnemyRole.Sprayer, ArenaEnemyRole.Shielder, ArenaEnemyRole.Turret },
            ["dark-sector"] = new[] { ArenaEnemyRole.Seeker, ArenaEnemyRole.Charger, ArenaEnemyRole.Bomber },
            ["courier"] = new[] { ArenaEnemyRole.Chaser, ArenaEnemyRole.Sprayer, ArenaEnemyRole.Shooter, ArenaEnemyRole.Shielder },
            ["collapse"] = new[] { ArenaEnemyRole.Turret },
            ["false-signal"] = new[] { ArenaEnemyRole.Seeker, ArenaEnemyRole.Chaser, ArenaEnemyRole.Shooter, ArenaEnemyRole.Sprayer },
            ["last-relay"] = new[] { ArenaEnemyRole.Shielder, ArenaEnemyRole.Rayer, ArenaEnemyRole.Turret, ArenaEnemyRole.Splitter, ArenaEnemyRole.Warder },
        };

        /// <summary>Roles the Arcade waves can spawn before the difficulty clock reaches <paramref name="clock"/> (sampled from ArenaRules).</summary>
        public static IEnumerable<ArenaEnemyRole> ArcadeRolesUpTo(float clock)
        {
            var roles = new HashSet<ArenaEnemyRole>();
            for (float t = 0f; t <= clock; t += 2.5f)
                for (int r = 0; r < 100; r++) roles.Add(ArenaRules.PickEnemyRole(t, r / 100f));
            return roles;
        }

        /// <summary>The Codex boss a Story mission fights (ECHO's duel uses the Brain body but is its own entry).</summary>
        public static VectorCodexBoss? StoryBoss(StoryMission mission)
        {
            if (mission?.Boss == null) return null;
            if (mission.Id == "echo") return VectorCodexBoss.Echo;
            return VectorCodexIds.BossFor(mission.Boss.Value);
        }

        public static void SeedFirstLoad(CodexLog log, in ArenaMetaProgressionComponent meta, VectorStorySaveData story)
        {
            if (log == null) return;
            // Arcade: the best score proves how deep into the waves the player has been.
            float clock = 0f;
            foreach (var (score, at) in ScoreClock) if (meta.BestScore >= score) clock = at;
            if (meta.BestScore > 0)
                foreach (var role in ArcadeRolesUpTo(clock)) log.Discover(VectorCodexIds.Enemy(role));

            // The loadouts they flew.
            log.Discover(VectorCodexIds.Weapon(meta.PrimaryWeapon));
            log.Discover(VectorCodexIds.Weapon(meta.SecondaryWeapon));
            log.Discover(VectorCodexIds.Ability(meta.Ability));

            if (story == null) return;
            var campaign = StoryProgress.Campaign;
            if (story.Missions != null && story.Missions.Count > 0)
            {
                if (Enum.IsDefined(typeof(ArenaLoadoutWeapon), story.PrimaryWeapon)) log.Discover(VectorCodexIds.Weapon((ArenaLoadoutWeapon)story.PrimaryWeapon));
                if (Enum.IsDefined(typeof(ArenaLoadoutAbility), story.Ability)) log.Discover(VectorCodexIds.Ability((ArenaLoadoutAbility)story.Ability));
            }
            for (int i = 0; i < campaign.Count; i++)
            {
                if (!StoryProgress.IsCompleted(story, campaign, i)) continue;
                var mission = campaign[i];
                if (StoryMissionEnemies.TryGetValue(mission.Id, out var roles))
                    foreach (var role in roles) log.Discover(VectorCodexIds.Enemy(role));
                // A cleared boss mission means that boss went down at least once.
                var boss = StoryBoss(mission);
                if (boss != null)
                {
                    string id = VectorCodexIds.Boss(boss.Value);
                    log.Discover(id);
                    log.SetAtLeast(id, CodexStats.Kills, 1);
                }
            }
        }

        /// <summary>Everything the saves prove right now; safe to run every frame (it only adds).</summary>
        public static void ApplyDerived(CodexLog log, in ArenaMetaProgressionComponent meta, VectorStorySaveData story)
        {
            if (log == null) return;
            foreach (var weapon in StarterWeapons) log.Discover(VectorCodexIds.Weapon(weapon));
            foreach (var ability in StarterAbilities) log.Discover(VectorCodexIds.Ability(ability));
            foreach (var lore in VectorCodexLore.All) if (lore.UnlockMission == null) log.Discover(lore.Id);

            // Arcade meta modules the player owns (bit 0 is owned by every save: RestoreSaved forces it).
            for (int i = 0; i < ArenaMetaModules.Count; i++)
                if (ArenaMetaModules.IsOwned(meta, i)) log.Discover(VectorCodexIds.Module(ArenaMetaModules.All[i].Kind));

            if (story == null) return;
            // Story printer: printed weapons, abilities and attachments; firmware ranks bought.
            var weapons = ArenaMetaSystem.StoryPrinterWeapons;
            for (int i = 0; i < weapons.Length; i++)
                if (ModifierFlags.Has(story.UnlockedWeaponsMask, i)) log.Discover(VectorCodexIds.Weapon(weapons[i]));
            var abilities = ArenaMetaSystem.StoryPrinterAbilities;
            for (int i = 0; i < abilities.Length; i++)
                if (ModifierFlags.Has(story.UnlockedAbilitiesMask, i)) log.Discover(VectorCodexIds.Ability(abilities[i]));
            for (int i = 0; i < StoryAttachments.Count; i++)
                if (ModifierFlags.Has(story.UnlockedAttachmentsMask, i)) log.Discover(VectorCodexIds.Attachment(i));
            if (story.ShipHullLevel > 0) log.Discover(VectorCodexIds.Firmware(StoryFirmware.Hull));
            if (story.PrimaryFirmwareLevel > 0) log.Discover(VectorCodexIds.Firmware(StoryFirmware.Primary));
            if (story.AbilityFirmwareLevel > 0) log.Discover(VectorCodexIds.Firmware(StoryFirmware.Ability));

            // Story lore unlocks as missions are cleared.
            var campaign = StoryProgress.Campaign;
            foreach (var lore in VectorCodexLore.All)
            {
                if (lore.UnlockMission == null) continue;
                int index = campaign.IndexOf(lore.UnlockMission);
                if (index >= 0 && StoryProgress.IsCompleted(story, campaign, index)) log.Discover(lore.Id);
            }
        }
    }
}
