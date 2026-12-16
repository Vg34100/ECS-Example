using System;
using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Combat.Data;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Progression.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>The QUICK START card shown over the first seconds of the run (seconds shown so far).</summary>
    public struct ArenaQuickStartCardComponent
    {
        public float Time;
    }

    /// <summary>QUICK START: random rank-1 round upgrades still to give when the run goes live.</summary>
    public struct ArenaQuickStartComponent
    {
        public int Upgrades;
        public ArenaQuickStartComponent(int upgrades) { Upgrades = upgrades; }
    }
}

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// The 2026-12-16 Arcade meta modules (SECOND CHARGE, LONG DASH, DASH CHARGE, DASH CANCEL, EMERGENCY DASH, ABILITY OVERFLOW,
    /// QUICK START, REROLL, BANISH): turns the equipped modules' resolved stats into the shared components
    /// (<see cref="AbilityChargesComponent"/>, <see cref="DashModifiersComponent"/>, <see cref="OfferTokensComponent"/>) and a
    /// QUICK START marker. Arcade only: Story calls <see cref="Clear"/>, DAILY has no modules (ArenaModeRun.EffectiveMeta).
    /// Numbers are in <see cref="ArenaMetaModules"/>.
    /// </summary>
    public static class ArenaMetaPerks
    {
        public readonly struct Perks
        {
            public readonly int AbilityCharges, DashCharges, QuickStart, Rerolls, Banishes;
            public readonly float DashDistance, EmergencyCooldown, OverflowSeconds;
            public readonly bool DashCancel;

            public Perks(int abilityCharges, int dashCharges, int quickStart, int rerolls, int banishes, float dashDistance, float emergencyCooldown, float overflowSeconds, bool dashCancel)
            {
                AbilityCharges = abilityCharges; DashCharges = dashCharges; QuickStart = quickStart; Rerolls = rerolls; Banishes = banishes;
                DashDistance = dashDistance; EmergencyCooldown = emergencyCooldown; OverflowSeconds = overflowSeconds; DashCancel = dashCancel;
            }

            public bool AnyDash => DashCharges > 0 || DashDistance != 1f || DashCancel || EmergencyCooldown > 0f;
            public bool AnyAbility => AbilityCharges > 0 || OverflowSeconds > 0f;
        }

        /// <summary>The equipped modules' perks at their ranks (<paramref name="ranks"/>: vector_arcade.json's module ranks).</summary>
        public static Perks Resolve(in ArenaMetaProgressionComponent equipped, int[] ranks)
        {
            var meta = equipped;
            float Stat(string id, float baseValue) => ArenaMetaModules.Resolve(meta, ranks, id, baseValue);
            return new Perks(
                (int)MathF.Round(Stat(ArenaMetaStats.AbilityCharges, 0f)),
                (int)MathF.Round(Stat(ArenaMetaStats.DashCharges, 0f)),
                (int)MathF.Round(Stat(ArenaMetaStats.QuickStartUpgrades, 0f)),
                (int)MathF.Round(Stat(ArenaMetaStats.Rerolls, 0f)),
                (int)MathF.Round(Stat(ArenaMetaStats.Banishes, 0f)),
                Stat(ArenaMetaStats.DashDistance, 1f),
                Stat(ArenaMetaStats.EmergencyDashCooldown, 0f),
                Stat(ArenaMetaStats.AbilityOverflowSeconds, 0f),
                Stat(ArenaMetaStats.DashCancel, 0f) >= 1f);
        }

        /// <summary>Gives the player the perks of <paramref name="meta"/>'s equipped modules (and removes those it no longer has).</summary>
        public static void Apply(World world, Entity player, in ArenaMetaProgressionComponent meta) => Apply(world, player, Resolve(meta, ArenaArcadeProgress.Data.ModuleRanks));

        public static void Apply(World world, Entity player, Perks perks)
        {
            if (perks.AnyAbility) world.AddComponent(player, new AbilityChargesComponent(new ChargeBank(perks.AbilityCharges, perks.OverflowSeconds)));
            else if (world.HasComponent<AbilityChargesComponent>(player)) world.RemoveComponent<AbilityChargesComponent>(player);
            if (perks.AnyDash) world.AddComponent(player, new DashModifiersComponent(perks.DashCharges, perks.DashDistance, perks.DashCancel, perks.EmergencyCooldown));
            else if (world.HasComponent<DashModifiersComponent>(player)) world.RemoveComponent<DashModifiersComponent>(player);
            if (perks.Rerolls > 0 || perks.Banishes > 0) world.AddComponent(player, new OfferTokensComponent(perks.Rerolls, perks.Banishes));
            else if (world.HasComponent<OfferTokensComponent>(player)) world.RemoveComponent<OfferTokensComponent>(player);
            if (perks.QuickStart > 0) world.AddComponent(player, new ArenaQuickStartComponent(perks.QuickStart));
            else if (world.HasComponent<ArenaQuickStartComponent>(player)) world.RemoveComponent<ArenaQuickStartComponent>(player);
        }

        /// <summary>No meta perks (Story missions keep firmware only).</summary>
        public static void Clear(World world, Entity player) => Apply(world, player, None);

        public static readonly Perks None = new Perks(0, 0, 0, 0, 0, 1f, 0f, 0f, false);

        /// <summary>
        /// QUICK START: <paramref name="count"/> random round upgrades the player does not have yet, at rank 1 (never the
        /// REINFORCED HULL repair, which does nothing at full health). Returns what was given.
        /// </summary>
        public static ArenaUpgradeKind[] GrantQuickStart(World world, Entity player, int count, Random random)
        {
            var given = new System.Collections.Generic.List<ArenaUpgradeKind>();
            for (int i = 0; i < count; i++)
            {
                ArenaUpgradeKind? pick = null;
                // A few draws: each offers three, so one of them is nearly always new.
                for (int draw = 0; draw < 8 && pick == null; draw++)
                    foreach (var upgrade in ArenaProgressionSystem.AvailableUpgrades(world, player, random))
                        if (upgrade != ArenaUpgradeKind.ReinforcedHull && ArenaProgressionSystem.UpgradeRank(world, player, upgrade) == 0) { pick = upgrade; break; }
                if (pick == null) break;
                ArenaProgressionSystem.ApplyUpgrade(world, player, pick.Value);
                given.Add(pick.Value);
            }
            return given.ToArray();
        }
    }

    /// <summary>
    /// Runs the meta perks that need the live run: QUICK START's upgrades on the first live Arcade frame (never Story or
    /// the sandbox), and ABILITY OVERFLOW's bonus charge lost when the wave changes. After ArenaRunSystem.
    /// </summary>
    public class ArenaMetaPerkSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaMetaSystem.IsHomeOpen(world) || ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            bool story = ArenaStorySystem.IsInStoryRun(world) || ArenaStorySystem.IsActive(world);
            int wave = 0;
            bool hasRun = false;
            foreach (var runEntity in world.Query<ArenaRunComponent>()) { var run = world.GetComponent<ArenaRunComponent>(runEntity); wave = run.Wave; hasRun = !run.IsGameOver; break; }
            foreach (var player in world.Query<PlayerComponent, ArenaQuickStartComponent>().ToList())
            {
                if (story || ArenaSandboxTools.IsActive(world)) { world.RemoveComponent<ArenaQuickStartComponent>(player); continue; }
                if (!hasRun) continue;
                int count = world.GetComponent<ArenaQuickStartComponent>(player).Upgrades;
                world.RemoveComponent<ArenaQuickStartComponent>(player);
                var random = ArenaModeRun.UpgradeRandom(world) ?? WorldRandom.Get(world);
                var given = ArenaMetaPerks.GrantQuickStart(world, player, count, random);
                foreach (var upgrade in given) Codex.VectorCodex.UpgradePicked(upgrade);
                if (given.Length > 0)
                {
                    ShowQuickStartCard(world, given);
                    Console.WriteLine($"[vector-meta] quick start: {string.Join(", ", given)}");
                }
            }
            foreach (var entity in world.Query<ArenaQuickStartCardComponent, UITitleCardComponent>().ToList())
            {
                var timer = world.GetComponent<ArenaQuickStartCardComponent>(entity);
                timer.Time += deltaTime;
                if (timer.Time >= ArenaChallengeSystem.ToastSeconds) { world.RemoveEntity(entity); continue; }
                var card = world.GetComponent<UITitleCardComponent>(entity);
                card.Alpha = ArenaChallengeSystem.ToastAlpha(timer.Time);
                card.Visible = !story;
                world.AddComponent(entity, timer);
                world.AddComponent(entity, card);
            }
            foreach (var player in world.Query<PlayerComponent, AbilityChargesComponent>().ToList())
            {
                var charges = world.GetComponent<AbilityChargesComponent>(player);
                bool had = charges.Bank.Bonus;
                AbilityChargesComponent.KeepBonusFor(ref charges, wave);
                if (had && !charges.Bank.Bonus) Console.WriteLine($"[vector-meta] overflow bonus lost at wave {wave}");
                world.AddComponent(player, charges);
            }
        }

        /// <summary>The QUICK START card (where challenge toasts show): the upgrade(s) given, with their icons.</summary>
        private static void ShowQuickStartCard(World world, ArenaUpgradeKind[] given)
        {
            var entity = world.CreateEntity();
            var card = new UITitleCardComponent(VectorHudLayout.ChallengeToast)
            {
                Kicker = "QUICK START",
                Title = string.Join("  \u00B7  ", given.Select(ArenaProgressionSystem.UpgradeName)),
                Subtitle = given.Length == 1 ? ArenaProgressionSystem.UpgradeDescription(given[0]) : "Round upgrades at level 1.",
                Accent = ArenaMetaModules.All[(int)ArenaMetaUpgrade.QuickStart].Color,
                Icons = given.Select(ArenaProgressionSystem.UpgradePreview).ToArray(),
                IconColors = given.Select(ArenaProgressionSystem.UpgradeColor).ToArray(),
                Alpha = 0f,
                Visible = true,
            };
            world.AddComponent(entity, card);
            world.AddComponent(entity, new ArenaQuickStartCardComponent());
        }
    }
}
