using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Upgrade evolutions (table in <see cref="ArenaEvolutions"/>): recipe detection, the level-up offer, granting and
    /// removing (sandbox), and the per-shot hook. Arcade and sandbox only: nothing is offered during a Story run.
    /// </summary>
    public static class ArenaEvolutionRules
    {
        public static bool Has(World world, Entity owner, ArenaEvolutionKind kind) =>
            owner != null && world.TryGetComponent<ArenaEvolutionsComponent>(owner, out var owned) && owned.Has(kind);

        /// <summary>Evolutions the player has taken, in table order.</summary>
        public static IEnumerable<ArenaEvolutionDefinition> Owned(World world, Entity owner)
        {
            if (owner == null || !world.TryGetComponent<ArenaEvolutionsComponent>(owner, out var owned) || owned.Mask == 0) yield break;
            foreach (var definition in ArenaEvolutions.All)
                if (owned.Has(definition.Kind)) yield return definition;
        }

        /// <summary>The base upgrade is at max rank (an evolution needs that first).</summary>
        public static bool BaseReady(World world, Entity player, ArenaEvolutionDefinition definition) =>
            ArenaProgressionSystem.UpgradeRank(world, player, definition.Base) >= ArenaProgressionSystem.UpgradeMaxRank(definition.Base);

        public static bool CatalystMet(World world, Entity player, ArenaEvolutionCatalyst catalyst)
        {
            if (catalyst.Upgrade.HasValue) return ArenaProgressionSystem.UpgradeRank(world, player, catalyst.Upgrade.Value) >= catalyst.MinRank;
            if (!world.TryGetComponent<ArenaLoadoutComponent>(player, out var loadout)) return false;
            if (catalyst.Weapon.HasValue) return loadout.Primary == catalyst.Weapon.Value || loadout.Secondary == catalyst.Weapon.Value;
            if (catalyst.Ability.HasValue) return loadout.Ability == catalyst.Ability.Value;
            return false;
        }

        /// <summary>The first catalyst the player has, or null.</summary>
        public static ArenaEvolutionCatalyst? MetCatalyst(World world, Entity player, ArenaEvolutionDefinition definition)
        {
            foreach (var catalyst in definition.Catalysts)
                if (CatalystMet(world, player, catalyst)) return catalyst;
            return null;
        }

        /// <summary>Base at max rank, a catalyst met, not taken yet, and not a Story run.</summary>
        public static bool RecipeMet(World world, Entity player, ArenaEvolutionDefinition definition) =>
            player != null && !ArenaStorySystem.IsInStoryRun(world) && !Has(world, player, definition.Kind) &&
            BaseReady(world, player, definition) && MetCatalyst(world, player, definition).HasValue;

        public static List<ArenaEvolutionDefinition> Available(World world, Entity player) =>
            ArenaEvolutions.All.Where(definition => RecipeMet(world, player, definition)).ToList();

        /// <summary>At most one evolution per level-up: a random one whose recipe is met.</summary>
        public static bool TryOffer(World world, Entity player, out ArenaEvolutionKind kind, Random random = null)
        {
            var available = Available(world, player);
            kind = default;
            if (available.Count == 0) return false;
            random ??= WorldRandom.Get(world);
            kind = available[random.Next(available.Count)].Kind;
            return true;
        }

        /// <summary>Takes <paramref name="kind"/>: sets its bit and applies its stat change (once).</summary>
        public static void Grant(World world, Entity player, ArenaEvolutionKind kind)
        {
            if (player == null || Has(world, player, kind)) return;
            var owned = world.TryGetComponent<ArenaEvolutionsComponent>(player, out var existing) ? existing : new ArenaEvolutionsComponent();
            owned.Mask |= 1 << (int)kind;
            world.AddComponent(player, owned);
            ArenaEvolutions.Get(kind).OnGain?.Invoke(world, player);
        }

        /// <summary>Sandbox: takes an evolution away again (undoes its stat change; the base upgrade stays as it is).</summary>
        public static void Remove(World world, Entity player, ArenaEvolutionKind kind)
        {
            if (!Has(world, player, kind)) return;
            var owned = world.GetComponent<ArenaEvolutionsComponent>(player);
            owned.Mask &= ~(1 << (int)kind);
            world.AddComponent(player, owned);
            ArenaEvolutions.Get(kind).OnLose?.Invoke(world, player);
        }

        /// <summary>
        /// Footage/sandbox: meets the recipe the cheapest way (base to max rank, the first upgrade catalyst to its rank,
        /// or the loadout already has a weapon/ability catalyst). Returns false if only a loadout catalyst exists and it is missing.
        /// </summary>
        public static bool ForceRecipe(World world, Entity player, ArenaEvolutionKind kind)
        {
            var definition = ArenaEvolutions.Get(kind);
            while (!BaseReady(world, player, definition) &&
                   ArenaProgressionSystem.UpgradeRank(world, player, definition.Base) < ArenaProgressionSystem.UpgradeMaxRank(definition.Base))
                ArenaProgressionSystem.ApplyUpgrade(world, player, definition.Base);
            if (MetCatalyst(world, player, definition).HasValue) return true;
            foreach (var catalyst in definition.Catalysts)
            {
                if (!catalyst.Upgrade.HasValue) continue;
                for (int guard = 0; guard < 8 && !CatalystMet(world, player, catalyst); guard++)
                    ArenaProgressionSystem.ApplyUpgrade(world, player, catalyst.Upgrade.Value);
                if (CatalystMet(world, player, catalyst)) return true;
            }
            return false;
        }

        /// <summary>Sandbox/footage: base to max rank and the evolution taken, recipe or not.</summary>
        public static void GrantForTesting(World world, Entity player, ArenaEvolutionKind kind)
        {
            var definition = ArenaEvolutions.Get(kind);
            for (int guard = 0; guard < 8 && !BaseReady(world, player, definition); guard++)
                ArenaProgressionSystem.ApplyUpgrade(world, player, definition.Base);
            Grant(world, player, kind);
        }

        /// <summary>Per-shot hook: every owned evolution's projectile change, after the base upgrades.</summary>
        internal static void ApplyToShot(World world, Entity owner, Entity projectile)
        {
            if (projectile == null) return;
            foreach (var definition in Owned(world, owner))
                definition.OnShot?.Invoke(world, owner, projectile);
        }

        // ---------------------------------------------------------------- text

        public static string CatalystName(ArenaEvolutionCatalyst catalyst)
        {
            if (catalyst.Upgrade.HasValue)
            {
                string name = ArenaProgressionSystem.UpgradeName(catalyst.Upgrade.Value);
                return catalyst.MinRank > 1 ? $"{name} {catalyst.MinRank}" : name;
            }
            if (catalyst.Weapon.HasValue) return ArenaLoadouts.Weapon(catalyst.Weapon.Value).Name;
            if (catalyst.Ability.HasValue) return ArenaLoadouts.Ability(catalyst.Ability.Value).Name;
            return "";
        }

        /// <summary>"HOMING SHOTS + SWIFT BOLTS": the base and the catalyst this player met (or the first one).</summary>
        public static string FromText(World world, Entity player, ArenaEvolutionDefinition definition)
        {
            var catalyst = player != null ? MetCatalyst(world, player, definition) : null;
            catalyst ??= definition.Catalysts.Length > 0 ? definition.Catalysts[0] : null;
            string baseName = ArenaProgressionSystem.UpgradeName(definition.Base);
            return catalyst.HasValue ? $"{baseName} + {CatalystName(catalyst.Value)}" : baseName;
        }

        /// <summary>The whole recipe: "HOMING SHOTS MAX + SWIFT BOLTS or PIERCER".</summary>
        public static string RecipeText(ArenaEvolutionDefinition definition) =>
            $"{ArenaProgressionSystem.UpgradeName(definition.Base)} MAX + {string.Join(" or ", definition.Catalysts.Select(CatalystName))}";

        /// <summary>Card text: what it does, then where it came from.</summary>
        public static string CardText(World world, Entity player, ArenaEvolutionDefinition definition) =>
            $"{definition.Text} Evolved from {FromText(world, player, definition)}.";
    }
}
