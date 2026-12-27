using System;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Which level-up cards actually change something for a loadout (balance pass 2026-12-27). Cards that only touch
    /// projectile rounds do nothing when neither weapon fires projectiles (RAY GUN + PULSE, LANCE + MINE LAYER...), and
    /// BLAST RADIUS only grows PULSE / MINE LAYER blasts and the BOMB. Those cards are no longer offered to such loadouts.
    /// The lists mirror ArenaWeaponSystem.FireWeapon (projectile branch) and ArenaShotUpgrades.ApplyToProjectile.
    /// </summary>
    internal static class ArenaUpgradeRelevance
    {
        /// <summary>Cards that only modify projectile rounds fired by the primary/secondary weapon.</summary>
        internal static readonly ArenaUpgradeKind[] ProjectileOnly =
        {
            ArenaUpgradeKind.SpreadShot, ArenaUpgradeKind.PiercingRounds, ArenaUpgradeKind.SwiftBolts, ArenaUpgradeKind.LargerShots,
            ArenaUpgradeKind.LongerRange, ArenaUpgradeKind.BouncingShots, ArenaUpgradeKind.CriticalShot, ArenaUpgradeKind.Execution,
            ArenaUpgradeKind.Momentum, ArenaUpgradeKind.CloseQuarters, ArenaUpgradeKind.Knockback, ArenaUpgradeKind.ExplosiveShots,
            ArenaUpgradeKind.HomingShots, ArenaUpgradeKind.SplittingShots, ArenaUpgradeKind.Crossfire
        };

        /// <summary>True when the weapon fires projectile rounds (not a ray, PULSE or MINE LAYER).</summary>
        internal static bool FiresProjectiles(ArenaLoadoutWeapon weapon) =>
            weapon != ArenaLoadoutWeapon.Pulse && weapon != ArenaLoadoutWeapon.MineLayer && !ArenaLoadouts.Weapon(weapon).IsRay;

        /// <summary>True when the weapon or ability makes a blast that BLAST RADIUS grows.</summary>
        internal static bool UsesBlastRadius(ArenaLoadoutComponent loadout) =>
            loadout.Primary == ArenaLoadoutWeapon.Pulse || loadout.Secondary == ArenaLoadoutWeapon.Pulse ||
            loadout.Primary == ArenaLoadoutWeapon.MineLayer || loadout.Secondary == ArenaLoadoutWeapon.MineLayer ||
            loadout.Ability == ArenaLoadoutAbility.Bomb;

        /// <summary>Does this card change anything for this loadout?</summary>
        internal static bool DoesSomething(ArenaUpgradeKind upgrade, ArenaLoadoutComponent loadout)
        {
            if (Array.IndexOf(ProjectileOnly, upgrade) >= 0)
                return FiresProjectiles(loadout.Primary) || FiresProjectiles(loadout.Secondary);
            if (upgrade == ArenaUpgradeKind.BlastRadius) return UsesBlastRadius(loadout);
            if (upgrade == ArenaUpgradeKind.RayCapacitor)
                return loadout.Primary == ArenaLoadoutWeapon.RayGun || loadout.Secondary == ArenaLoadoutWeapon.RayGun;
            return true;
        }
    }
}
