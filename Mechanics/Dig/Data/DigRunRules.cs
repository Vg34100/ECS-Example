using System;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// The loop's rules as plain functions (no graphics, no input), so tests can drive them directly.
    /// Carried vs banked: ore goes into the satchel (gold capped by <see cref="DigPlayerComponent.CarryCap"/>, iron
    /// uncapped). A terminal banks it: gold pays the debt at the terminal's rate (surface lift 100%, relays 75%,
    /// RELAY LINK raises that), iron goes to the hub at 100%. Dying loses everything carried, never what was banked.
    /// EXTRACT (the surface lift) banks at 100% and pays the objective reward.
    /// </summary>
    public static class DigRunRules
    {
        public const float SurfaceRate = 1f;
        public const float BaseRelayRate = 0.75f;

        public struct DepositResult
        {
            public int GoldIn;
            public int DebtPaid;
            public int IronIn;
        }

        /// <summary>Adds mined gold to the satchel up to its cap; returns what fit (the rest spills and is lost).</summary>
        public static int CollectGold(ref DigPlayerComponent player, int amount)
        {
            if (amount <= 0) return 0;
            int room = Math.Max(0, player.CarryCap - player.Gold);
            int kept = Math.Min(room, amount);
            player.Gold += kept;
            return kept;
        }

        public static void CollectIron(ref DigPlayerComponent player, int amount)
        {
            if (amount > 0) player.Iron += amount;
        }

        /// <summary>Gold banked from <paramref name="carried"/> at <paramref name="rate"/> (at least 1 for any gold).</summary>
        public static int Banked(int carried, float rate) => carried <= 0 ? 0 : Math.Max(1, (int)MathF.Floor(carried * rate));

        /// <summary>Banks what the player carries at a terminal paying <paramref name="rate"/>.</summary>
        public static DepositResult Deposit(DigMetaState meta, ref DigPlayerComponent player, ref DigRunComponent run, float rate)
        {
            var result = new DepositResult { GoldIn = player.Gold, IronIn = player.Iron };
            int banked = Banked(player.Gold, rate);
            if (run.Mode == DigMode.Main && meta != null)
            {
                int paid = Math.Min(banked, meta.DebtRemaining);
                meta.DebtPaid += paid;
                meta.Iron += player.Iron;
                result.DebtPaid = paid;
                if (meta.DebtRemaining == 0) meta.SentenceServed = true;
            }
            else
            {
                result.DebtPaid = banked;
            }
            run.GoldBanked += banked;
            run.IronBanked += player.Iron;
            player.Gold = 0;
            player.Iron = 0;
            return result;
        }

        /// <summary>Death: carried gold, iron and relic are gone; banked gold (debt paid) and hub iron stay.</summary>
        public static void Die(DigMetaState meta, ref DigPlayerComponent player, ref DigRunComponent run, string cause)
        {
            if (run.Ended) return;
            run.GoldLost += player.Gold;
            player.Gold = 0;
            player.Iron = 0;
            player.Gems = 0;
            player.CarryingRelic = false;
            run.Outcome = DigRunOutcome.Died;
            run.Cause = string.IsNullOrEmpty(cause) ? run.LastHurtCause : cause;
            if (meta != null)
            {
                meta.Runs++;
                meta.Deaths++;
            }
        }

        /// <summary>Surface lift: bank everything at 100% and collect the objective reward.</summary>
        public static DepositResult Extract(DigMetaState meta, ref DigPlayerComponent player, ref DigRunComponent run)
        {
            if (run.Objective == DigObjectiveType.Relic && player.CarryingRelic) run.ObjectiveDone = true;
            var result = Deposit(meta, ref player, ref run, SurfaceRate);
            if (run.ObjectiveDone && !run.ObjectiveRewarded && run.Mode == DigMode.Main)
            {
                run.ObjectiveRewarded = true;
                int iron = ObjectiveIron(run.Objective);
                run.IronBanked += iron;
                if (run.Objective == DigObjectiveType.Relic) run.RelicsBanked++;
                if (meta != null)
                {
                    meta.Iron += iron;
                    if (run.Objective == DigObjectiveType.Relic) meta.Relics++;
                    if (run.Objective == DigObjectiveType.Depth)
                    {
                        int bonus = Math.Min(DepthGoldBonus, meta.DebtRemaining);
                        meta.DebtPaid += bonus;
                        run.GoldBanked += bonus;
                        if (meta.DebtRemaining == 0) meta.SentenceServed = true;
                    }
                }
            }
            player.CarryingRelic = false;
            run.Outcome = DigRunOutcome.Extracted;
            run.Cause = string.Empty;
            if (meta != null)
            {
                meta.Runs++;
                meta.Extractions++;
            }
            return result;
        }

        public const int DepthGoldBonus = 60;

        /// <summary>Falls shorter than this (about 10 body heights, half a room) cost nothing.</summary>
        public const float FallSafeHeight = 96f;
        /// <summary>Each further drop of this much (a room height, 176 px) costs 1 more HP.</summary>
        public const float FallHpStep = 176f;

        /// <summary>
        /// Fall damage for a drop of <paramref name="distance"/> pixels: 0 under <paramref name="safeHeight"/>, then 1 HP,
        /// +1 per further <paramref name="step"/> pixels. With the defaults a drop of 96-271 px costs 1 HP (every
        /// straight drop on a shift's guaranteed route is under that, DigShiftTests), 272-447 px costs 2. A wall slide or
        /// the grapple breaks a fall (DigPlayerMotion resets the fall start).
        /// </summary>
        public static int FallDamage(float distance, float safeHeight = FallSafeHeight, float step = FallHpStep)
        {
            if (distance < safeHeight || safeHeight <= 0f) return 0;
            return 1 + (step > 0f ? (int)((distance - safeHeight) / step) : 0);
        }

        public static int ObjectiveIron(DigObjectiveType type) => type switch
        {
            DigObjectiveType.Relic => 30,
            DigObjectiveType.NestHeart => 50,
            DigObjectiveType.Depth => 30,
            _ => 0,
        };

        public static string ObjectiveName(DigObjectiveType type) => type switch
        {
            DigObjectiveType.Relic => "RECOVER THE RELIC",
            DigObjectiveType.NestHeart => "DESTROY THE NEST HEART",
            DigObjectiveType.Depth => "REACH THE TARGET DEPTH",
            _ => "SURVIVE",
        };

        public static string ObjectiveReward(DigObjectiveType type) => type switch
        {
            DigObjectiveType.Relic => "+1 RELIC  +30 IRON",
            DigObjectiveType.NestHeart => "+50 IRON",
            DigObjectiveType.Depth => $"+30 IRON  +{DepthGoldBonus} DEBT PAID",
            _ => string.Empty,
        };

        /// <summary>Deterministic objective for a seed (the hub previews it before the run).</summary>
        public static DigObjectiveType PickObjective(int seed)
        {
            uint h = unchecked((uint)seed * 2654435761u);
            return ((h >> 7) % 3) switch { 0 => DigObjectiveType.Relic, 1 => DigObjectiveType.NestHeart, _ => DigObjectiveType.Depth };
        }

        /// <summary>Buys the next rank of an upgrade. False if maxed or unaffordable.</summary>
        public static bool BuyUpgrade(DigMetaState meta, string id)
        {
            var upgrade = DigUpgrades.Get(id);
            if (meta == null || upgrade == null) return false;
            if (!DigLicenses.Has(meta, upgrade.License)) return false; // shown locked on the hub
            int rank = meta.RankOf(id);
            if (rank >= upgrade.MaxRank) return false;
            var mode = DigEconomy.GemModeOf(meta);
            var currency = DigEconomy.CurrencyOf(upgrade, mode); // gems:resource prices some lines in gems
            int cost = DigEconomy.CostOf(upgrade, rank, mode);
            if (DigEconomy.Balance(meta, currency) < cost) return false;
            DigEconomy.Spend(meta, currency, cost);
            meta.Ranks[id] = rank + 1;
            return true;
        }

        public static int NextCost(DigMetaState meta, DigUpgrade upgrade)
        {
            int rank = meta?.RankOf(upgrade.Id) ?? 0;
            return rank >= upgrade.MaxRank ? -1 : DigEconomy.CostOf(upgrade, rank, DigEconomy.GemModeOf(meta));
        }

        /// <summary>The currency <paramref name="upgrade"/>'s next rank costs for this save (gem mode aware).</summary>
        public static DigCurrency NextCurrency(DigMetaState meta, DigUpgrade upgrade) => DigEconomy.CurrencyOf(upgrade, DigEconomy.GemModeOf(meta));

        /// <summary>NG+: a longer sentence. Upgrades and iron carry over; the debt resets to a bigger total.</summary>
        public static void StartNextSentence(DigMetaState meta)
        {
            meta.Sentence++;
            meta.DebtTotal = (int)(MathF.Round(meta.DebtTotal * DigMetaState.NextSentenceDebtFactor / 50f) * 50f);
            meta.DebtPaid = 0;
            meta.SentenceServed = false;
        }

        /// <summary>Enemy toughness for the current sentence (NG+): health and speed scale.</summary>
        public static float SentenceScale(int sentence) => 1f + 0.25f * Math.Max(0, sentence - 1);

        public static void ApplyLoadout(ref DigPlayerComponent player, ref StatsComponent stats, DigLoadout loadout)
        {
            stats.MaxHealth = loadout.MaxHealth;
            stats.Health = loadout.MaxHealth;
            player.MiningRadius = loadout.MiningRadius;
            player.SwingInterval = loadout.SwingInterval;
            player.DrillInterval = loadout.DrillInterval;
            player.DrillRadius = loadout.DrillRadius;
            player.DrillCutsStone = loadout.DrillCutsStone;
            player.LanternRadius = loadout.LanternRadius;
            ApplyGrapple(ref player, DigToolTuning.GrappleAt(loadout.GrappleRank));
            ApplyScanner(ref player, DigToolTuning.ScannerAt(loadout.ScannerRank));
            player.CarryCap = loadout.CarryCap;
            ApplyBombs(ref player, DigToolTuning.BombAt(loadout.BombRank));
            player.RelayRate = loadout.RelayRate;
            player.SecondWind = loadout.SecondWind;
        }

        public static void ApplyBombs(ref DigPlayerComponent player, DigBombTier tier)
        {
            player.Bombs = tier.Charges;
            player.BombRadius = tier.Radius;
            player.BombDamage = tier.Damage;
        }

        public static void ApplyGrapple(ref DigPlayerComponent player, DigGrappleTier tier)
        {
            player.GrappleRange = tier.Range;
            player.GrappleReelSpeed = tier.ReelSpeed;
            player.GrappleSwingAcceleration = tier.SwingAcceleration;
            player.GrappleMaxSpeed = tier.MaxSpeed;
            player.GrappleCooldownTime = tier.Cooldown;
        }

        public static void ApplyScanner(ref DigPlayerComponent player, DigScannerTier tier)
        {
            player.ScanRange = tier.Range;
            player.ScanDuration = tier.Duration;
            player.ScanCooldownTime = tier.Cooldown;
            player.ScanCompass = tier.Compass;
        }

        public static DigRunReport Report(DigRunComponent run, int surfaceY)
        {
            int metres = DigBiomes.Metres(run.MaxDepth);
            return new DigRunReport
            {
                Mode = run.Mode.ToString(),
                Outcome = run.Outcome switch
                {
                    DigRunOutcome.Extracted => "EXTRACTED",
                    DigRunOutcome.Died => "DIED",
                    DigRunOutcome.Abandoned => "ABANDONED",
                    DigRunOutcome.TimeUp => "TIME UP",
                    _ => "-",
                },
                Cause = run.Cause ?? string.Empty,
                GoldBanked = run.GoldBanked,
                GoldLost = run.GoldLost,
                IronBanked = run.IronBanked,
                RelicsBanked = run.RelicsBanked,
                DepthMetres = metres,
                Seconds = run.Time,
                Objective = run.Mode != DigMode.Main ? string.Empty : run.Objective == DigObjectiveType.None ? "SHIFT" : ObjectiveName(run.Objective),
                ObjectiveDone = run.ObjectiveDone,
                LevelsDescended = run.LevelsDescended,
                DepthBonus = run.DepthBonusGold,
                Score = run.Mode == DigMode.Dive ? metres : run.Mode == DigMode.Contract ? run.ContractLevel : run.GoldBanked,
            };
        }
    }
}
