using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Progression.Components;
using ECS_Base.Mechanics.Progression.Data;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// REROLL and BANISH on the level-up cards (meta modules, tokens in the shared <see cref="OfferTokensComponent"/>):
    /// which buttons show, their keys and uses left, and what a use does to the offered cards. REROLL draws the normal
    /// cards again (avoiding the ones on screen while others are left; an EVOLVED card stays). BANISH takes the focused
    /// card's upgrade out of the run's pool and draws a new card in its place (not on an EVOLVED card).
    /// Keys: R / pad Y = REROLL, X / pad X = BANISH (ArenaProgressionSystem); the buttons can be clicked too.
    /// </summary>
    public static class ArenaOfferActions
    {
        public const int None = 0, Reroll = 1, Banish = 2;
        /// <summary>Seconds the cards ignore input after a reroll or banish (no accidental pick on the new cards).</summary>
        public const float LockoutAfterUse = .25f;

        public static string KeyLabel(int action) => action == Reroll ? (UIKeyHints.Gamepad ? "Y" : "R") : "X";

        private static bool TryTokens(World world, Entity player, out OfferTokensComponent tokens)
        {
            tokens = default;
            return player != null && world.TryGetComponent(player, out tokens) && (tokens.RerollsMax > 0 || tokens.BanishesMax > 0);
        }

        /// <summary>The actions this run has, in button order (REROLL then BANISH).</summary>
        public static int[] Actions(World world, Entity player)
        {
            if (!TryTokens(world, player, out var tokens)) return Array.Empty<int>();
            var actions = new List<int>(2);
            if (tokens.RerollsMax > 0) actions.Add(Reroll);
            if (tokens.BanishesMax > 0) actions.Add(Banish);
            return actions.ToArray();
        }

        public static int Count(World world, Entity player) => Actions(world, player).Length;

        /// <summary>The action of button <paramref name="index"/>, or <see cref="None"/>.</summary>
        public static int At(World world, Entity player, int index)
        {
            var actions = Actions(world, player);
            return index >= 0 && index < actions.Length ? actions[index] : None;
        }

        /// <summary>The buttons under the cards: key, label, uses left as pips.</summary>
        public static UICardAction[] Buttons(World world, Entity player, ArenaExperienceComponent experience)
        {
            if (!TryTokens(world, player, out var tokens)) return Array.Empty<UICardAction>();
            var cards = ArenaProgressionSystem.Cards(world, experience);
            int selected = Math.Clamp(experience.SelectedIndex, 0, Math.Max(0, cards.Length - 1));
            bool canBanish = cards.Length > 0 && !cards[selected].Evolution.HasValue;
            return Actions(world, player).Select(action => action == Reroll
                ? new UICardAction(KeyLabel(Reroll), "REROLL", tokens.Rerolls, tokens.RerollsMax, tokens.Rerolls > 0)
                : new UICardAction(KeyLabel(Banish), "BANISH CARD", tokens.Banishes, tokens.BanishesMax, tokens.Banishes > 0 && canBanish)).ToArray();
        }

        /// <summary>
        /// Uses <paramref name="action"/> on the open level-up (cards in <paramref name="experience"/>). False when it is not
        /// owned, no use is left, or (BANISH) the focused card is EVOLVED; nothing changes then.
        /// </summary>
        public static bool TryUse(World world, Entity player, ref ArenaExperienceComponent experience, int action, Random random)
        {
            if (!experience.Choosing || !TryTokens(world, player, out var tokens)) return false;
            var shown = new List<ArenaUpgradeKind> { experience.First, experience.Second, experience.Third };
            if (action == Reroll)
            {
                if (!OfferTokens.TryReroll(ref tokens)) return false;
                world.AddComponent(player, tokens);
                var draw = ArenaProgressionSystem.AvailableUpgrades(world, player, random, shown);
                experience.First = draw[0]; experience.Second = draw[1]; experience.Third = draw[2];
                Console.WriteLine($"[vector-meta] reroll: {string.Join(", ", shown)} -> {string.Join(", ", draw)} ({tokens.Rerolls} left)");
                return true;
            }
            if (action != Banish) return false;
            var cards = ArenaProgressionSystem.Cards(world, experience);
            int selected = Math.Clamp(experience.SelectedIndex, 0, Math.Max(0, cards.Length - 1));
            if (cards.Length == 0 || cards[selected].Evolution.HasValue) return false;
            var banished = cards[selected].Upgrade;
            if (!OfferTokens.TryBanish(ref tokens, (int)banished)) return false;
            world.AddComponent(player, tokens);
            int slot = selected - (experience.EvolutionOffered ? 1 : 0);
            var fresh = ArenaProgressionSystem.AvailableUpgrades(world, player, random, shown);
            var replacement = fresh.Where(upgrade => !shown.Contains(upgrade)).Cast<ArenaUpgradeKind?>().FirstOrDefault() ?? ArenaUpgradeKind.ReinforcedHull;
            if (slot == 0) experience.First = replacement; else if (slot == 1) experience.Second = replacement; else experience.Third = replacement;
            Console.WriteLine($"[vector-meta] banish: {banished} -> {replacement} ({tokens.Banishes} left)");
            return true;
        }
    }
}
