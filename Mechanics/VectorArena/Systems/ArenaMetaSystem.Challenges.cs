using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Challenges.Data;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Arcade challenges in the menus: the CHALLENGES button on the Arcade loadout (entry 12, bottom right), the
    /// CHALLENGES list (screen 24), and the locks on the weapon / ability / ship cards (a lock, the challenge and its
    /// progress as segmented pips). Locked items cannot be equipped in the Arcade; Story keeps its printer rules.
    /// </summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>The CHALLENGES list. Check findings.md before taking a screen number.</summary>
        public const int ChallengeScreen = 24;
        /// <summary>Arcade loadout: the CHALLENGES button (not part of the menu's Entries: drawn as the loadout's corner button).</summary>
        public const int LoadoutChallengesEntry = 12;

        /// <summary>Challenges in list order: by band, then table order.</summary>
        internal static ChallengeDefinition[] ChallengeList() =>
            ArenaChallenges.Book.All.Select((c, i) => (c, i)).OrderBy(p => p.c.Band).ThenBy(p => p.i).Select(p => p.c).ToArray();

        internal static int ChallengeCount => ArenaChallenges.Book.Count;

        /// <summary>Challenges whose reward is still locked.</summary>
        internal static int ChallengesLeft()
        {
            return ArenaChallenges.Book.All.Count(c => !ChallengeDone(c));
        }

        /// <summary>A challenge is done: its toy is owned, or (a CORE goal) it is completed.</summary>
        internal static bool ChallengeDone(ChallengeDefinition challenge) =>
            ArenaChallenges.IsCoreReward(challenge.RewardId) ? ArenaChallengeProgress.Data.IsCompleted(challenge.Id) : RewardOwned(challenge.RewardId);

        /// <summary>The reward is in hand: its challenge is done, it was granted, or (a ship) it is unlocked another way (Story).</summary>
        internal static bool RewardOwned(string rewardId)
        {
            if (ArenaChallengeProgress.Data.HasReward(ArenaChallenges.Book, rewardId)) return true;
            return ArenaChallenges.TryDecode(rewardId, out _, out _, out var ship) && ship.HasValue && ArenaShipProgress.Data.IsUnlocked(ship.Value);
        }

        /// <summary>A reward's colour (cards, toast).</summary>
        internal static Color RewardColor(string rewardId)
        {
            if (ArenaModes.TryDecodeReward(rewardId, out var mode)) return ArenaModes.Get(mode).Accent;
            if (!ArenaChallenges.TryDecode(rewardId, out var weapon, out var ability, out var ship)) return new Color(255, 204, 92);
            if (weapon.HasValue) return ArenaLoadouts.Weapon(weapon.Value).Color;
            if (ability.HasValue) return AbilityColor(ability.Value);
            return ArenaShips.Get(ship.Value).Accent;
        }

        private static UIPreviewShape RewardShape(string rewardId)
        {
            if (!ArenaChallenges.TryDecode(rewardId, out var weapon, out var ability, out var ship)) return UIPreviewShape.Star;
            if (weapon.HasValue) return WeaponPreview(weapon.Value);
            if (ability.HasValue) return AbilityPreview(ability.Value);
            return ship == ArenaShip.Vector ? UIPreviewShape.RoundedSquare : UIPreviewShape.None;
        }

        private static Vector2[] RewardOutline(string rewardId) =>
            ArenaChallenges.TryDecode(rewardId, out _, out _, out var ship) && ship.HasValue && ship != ArenaShip.Vector ? ArenaShips.Get(ship.Value).Outline : null;

        /// <summary>Segmented progress (filled, total) for a challenge as the menus show it (best run so far for run challenges).</summary>
        internal static (int filled, int total) ChallengePips(ChallengeDefinition challenge) =>
            ChallengeTracker.Pips(ArenaChallengeProgress.Progress(challenge), challenge.Target, ArenaChallenges.MaxPips);

        private static readonly Color LockedTint = new Color(84, 92, 110);

        /// <summary>Screen 24: one row per challenge (reward, what to do, progress pips, LOCKED / UNLOCKED).</summary>
        private static void FillChallengeMenu(ref UISelectionMenuComponent menu)
        {
            var list = ChallengeList();
            menu.Title = "CHALLENGES";
            menu.Kicker = "ARCADE";
            menu.UseUpgradeTableLayout = true;
            menu.Entries = list.Select(c => ArenaModes.RewardName(c.RewardId)).ToArray();
            menu.EntryKickers = list.Select(c => $"{ArenaChallenges.BandNames[Math.Clamp(c.Band, 0, ArenaChallenges.BandNames.Length - 1)]}  ·  {ArenaModes.RewardKind(c.RewardId)}").ToArray();
            menu.Details = list.Select(ChallengeLine).ToArray();
            menu.EntryPreviewShapes = list.Select(c => RewardShape(c.RewardId)).ToArray();
            menu.EntryPreviewColors = list.Select(c => ChallengeDone(c) ? RewardColor(c.RewardId) : Color.Lerp(RewardColor(c.RewardId), LockedTint, .55f)).ToArray();
            menu.EntryOutlines = list.Select(c => RewardOutline(c.RewardId)).ToArray();
            menu.EntryBadges = list.Select(c => ArenaChallenges.IsCoreReward(c.RewardId) ? (ChallengeDone(c) ? "DONE" : "GOAL") : ChallengeDone(c) ? "UNLOCKED" : "LOCKED").ToArray();
            var pips = list.Select(c => ChallengeDone(c) ? (ChallengePips(c).total, ChallengePips(c).total) : ChallengePips(c)).ToArray();
            menu.EntryCurrentRanks = pips.Select(p => p.Item1).ToArray();
            menu.EntryMaxRanks = pips.Select(p => p.Item2).ToArray();
            menu.Footnote = "Challenges count in ranked Arcade runs only, never in the sandbox. Run challenges show your best run.";
            menu.Hints = new[] { UIKeyHints.Vertical("BROWSE"), UIKeyHints.Back() };
        }

        /// <summary>The challenge text, plus the Story route for a ship.</summary>
        private static string ChallengeLine(ChallengeDefinition challenge)
        {
            if (!ArenaChallenges.TryDecode(challenge.RewardId, out _, out _, out var ship) || !ship.HasValue) return challenge.Text;
            int index = -1;
            foreach (var (storyShip, missionId) in ArenaShipProgress.StoryUnlocks)
                if (storyShip == ship.Value) index = Story.StoryProgress.Campaign.IndexOf(missionId);
            if (ship.Value == ArenaShipProgress.CampaignShip) return $"{challenge.Text} Or finish the Story.";
            return index >= 0 ? $"{challenge.Text} Or capture it in Story mission {index + 1}." : challenge.Text;
        }

        /// <summary>Locked-card data for an inventory grid: name stays, the detail is the challenge, a lock badge and progress pips.</summary>
        private static void ApplyArcadeLocks(ref UISelectionMenuComponent menu, string[] rewards, Func<int, bool> unlocked)
        {
            int count = rewards.Length;
            var badges = new string[count];
            var current = new int[count];
            var max = new int[count];
            var details = (string[])menu.Details.Clone();
            var colors = (Color[])menu.EntryPreviewColors.Clone();
            for (int i = 0; i < count; i++)
            {
                if (unlocked(i)) { badges[i] = string.Empty; continue; }
                var challenge = ArenaChallenges.Book.ForReward(rewards[i]);
                badges[i] = "LOCKED";
                if (challenge != null)
                {
                    details[i] = challenge.Text;
                    (current[i], max[i]) = ChallengePips(challenge);
                }
                if (i < colors.Length) colors[i] = Color.Lerp(colors[i], LockedTint, .6f);
            }
            menu.EntryBadges = badges;
            menu.Details = details;
            menu.EntryPreviewColors = colors;
            menu.EntryCurrentRanks = current;
            menu.EntryMaxRanks = max;
        }

        /// <summary>
        /// Inventory confirm (screen 2): equips <paramref name="weapon"/> in the open slot and closes the screen, unless it is
        /// locked (Story: not printed; Arcade: its challenge not done). False when refused.
        /// </summary>
        internal static bool TryEquip(World world, ref ArenaMetaProgressionComponent meta, ArenaLoadoutWeapon weapon, bool isStory)
        {
            if (isStory ? TryGetStory(world, out var story) && !IsStoryUnlocked(story, weapon) : !ArenaChallengeProgress.IsUnlocked(weapon)) return false;
            if (meta.InventorySlot == 0) meta.PrimaryWeapon = weapon; else meta.SecondaryWeapon = weapon;
            ApplyToPlayer(world, meta);
            PopMenuScreen(ref meta);
            return true;
        }

        /// <summary>Inventory confirm (screen 3): as <see cref="TryEquip(World, ref ArenaMetaProgressionComponent, ArenaLoadoutWeapon, bool)"/>.</summary>
        internal static bool TryEquip(World world, ref ArenaMetaProgressionComponent meta, ArenaLoadoutAbility ability, bool isStory)
        {
            if (isStory ? TryGetStory(world, out var story) && !IsStoryUnlocked(story, ability) : !ArenaChallengeProgress.IsUnlocked(ability)) return false;
            meta.Ability = ability;
            ApplyToPlayer(world, meta);
            PopMenuScreen(ref meta);
            return true;
        }

        /// <summary>The loadout corner button: CHALLENGES and how many unlocks are left (or ALL DONE).</summary>
        private static void FillLoadoutChallenges(ref UISelectionMenuComponent menu)
        {
            int left = ChallengesLeft();
            menu.LoadoutCornerLabel = "CHALLENGES";
            menu.LoadoutCornerDetail = left == 0 ? "ALL UNLOCKED" : $"{left} TO UNLOCK";
            menu.LoadoutCornerIndex = LoadoutChallengesEntry;
        }

        /// <summary>The game-over banner line for the challenges completed this run (null when none).</summary>
        internal static string ChallengeBanner(string[] completed)
        {
            if (completed == null || completed.Length == 0) return null;
            var done = completed.Select(id => ArenaChallenges.Book.Get(id)).Where(c => c != null).ToArray();
            int core = done.Sum(c => ArenaChallenges.CoreOf(c.RewardId));
            var names = done.Where(c => !ArenaChallenges.IsCoreReward(c.RewardId)).Select(c => ArenaModes.RewardName(c.RewardId)).ToArray();
            if (names.Length == 0) return core > 0 ? $"GOALS COMPLETE  +{core} CORE" : null;
            return names.Length == 1 ? $"{names[0]} UNLOCKED" : $"UNLOCKED {string.Join(", ", names)}";
        }
    }
}
