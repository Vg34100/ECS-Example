using System;
using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// The Arcade finish line (vr2-finale, approved 2026-12-27): the final wave, which bosses can be the final fight, the
    /// secret fight's condition, the payouts and which modes have a finale. Run logic: <see cref="Systems.ArenaFinale"/>.
    /// </summary>
    public static class ArenaFinaleRules
    {
        /// <summary>
        /// THE final wave (one pass of the boss rotation, then the final fight). Must be a boss wave (a multiple of 5). Read
        /// it through <see cref="Systems.ArenaFinaleHooks.FinalWave"/>, never this constant, so the rotation owner can move it.
        /// </summary>
        public const int FinalWave = ArenaBossRotation.FinalWave; // vr2-sectors owns the number (loop length)

        /// <summary>
        /// Which final boss is the SECRET harder fight (pending the user's pick: one flag). The other two are the random
        /// final fight.
        /// </summary>
        public static ArenaBossKind SecretBoss = ArenaBossKind.PrismQueen;

        /// <summary>The three final bosses, in Codex order.</summary>
        public static readonly ArenaBossKind[] FinalBosses = { ArenaBossKind.Architect, ArenaBossKind.Firewall, ArenaBossKind.PrismQueen };

        /// <summary>The random final fight: every final boss but the secret one.</summary>
        public static ArenaBossKind[] RandomPool() => Array.FindAll(FinalBosses, kind => kind != SecretBoss);

        public static bool IsFinalBoss(ArenaBossKind kind) => Array.IndexOf(FinalBosses, kind) >= 0;

        /// <summary>CORE for each final boss beaten in a run (before the CORE multiplier and the VOLTAGE scale).</summary>
        public const int CompletionCore = 120;

        /// <summary>The secret fight's health over a normal final fight (it is the harder one).</summary>
        public const float SecretHealthScale = 1.25f;

        /// <summary>Extra final boss health per loop already completed, on top of vr2-upgrades' endless scaling (which
        /// already grows boss health per wave and per run loop). 0: the endless curve alone; the twists add the difficulty.</summary>
        public const float HealthPerLoop = 0f;

        /// <summary>The radio hint plays at the start of this loop-local wave while the secret condition holds.</summary>
        public const int HintWave = 30;

        /// <summary>The secret condition needs this many waves of the loop really played (a warp to the final wave never counts).</summary>
        public const int SecretMinWavesPlayed = 20;

        /// <summary>Seconds between the final boss going down and the RUN COMPLETE panel (the boss wreck plays out).</summary>
        public const float VictoryDelay = 2.6f;

        /// <summary>Seconds the FINAL WAVE / LOOP banners stay up.</summary>
        public const float BannerSeconds = 3.5f;

        /// <summary>Plain-text radio hint for the secret fight (Star Fox-style radio).</summary>
        public const string HintSpeaker = "NOVA";
        public const string HintLine = "Something bright on the far scope. It only shows itself to a hull that was never patched.";

        /// <summary>Codex hint for the secret entry while it is locked.</summary>
        public const string SecretCodexHint = "An unknown signal. Reach the last wave of a loop without picking up a repair capsule.";

        /// <summary>Which modes end at a final fight. BOSS RUSH ends on its own rule and BLITZ on the clock: no finale.</summary>
        public static bool ModeHasFinale(ArenaMode mode) => mode == ArenaMode.Arcade || mode == ArenaMode.Daily;

        /// <summary>The secret fight needs repair capsules to exist in the mode (DAILY has none).</summary>
        public static bool ModeHasSecret(ArenaMode mode) => mode == ArenaMode.Arcade;

        /// <summary>One loop's twist line per final boss (shown on the LOOP banner; loop 1 = the first return).</summary>
        public static string TwistLine(ArenaBossKind kind, int loopsCompleted) => (kind, Math.Min(loopsCompleted, 3)) switch
        {
            (ArenaBossKind.Architect, 1) => "A third hand joins the fight.",
            (ArenaBossKind.Architect, 2) => "The eye learns a spiral.",
            (ArenaBossKind.Architect, _) when loopsCompleted >= 3 => "More arms on every spiral.",
            (ArenaBossKind.Firewall, 1) => "The wall moves faster and spits more.",
            (ArenaBossKind.Firewall, 2) => "The second wall comes early.",
            (ArenaBossKind.Firewall, _) when loopsCompleted >= 3 => "A third eye opens.",
            (ArenaBossKind.PrismQueen, 1) => "Two more spiral arms.",
            (ArenaBossKind.PrismQueen, 2) => "More lances, longer dashes.",
            (ArenaBossKind.PrismQueen, _) when loopsCompleted >= 3 => "Every pattern doubles back.",
            _ => "",
        };
    }

    /// <summary>Numbers for the three final bosses (health per part, speeds, pattern sizes). Untuned first pass.</summary>
    public static class ArenaFinaleTuning
    {
        // THE ARCHITECT: two hands, an eye, a core (one bar over all parts).
        public const float ArchitectHandHealth = 260f, ArchitectEyeHealth = 380f, ArchitectCoreHealth = 520f;
        public const float ArchitectTotalHealth = ArchitectHandHealth * 2f + ArchitectEyeHealth + ArchitectCoreHealth;
        public const float ArchitectRiseSeconds = 2.4f;
        public const float HandSize = 58f, EyeSize = 70f, CoreSize = 62f;
        public const float SlamTell = .95f, SlamTravel = .16f, SlamReturn = .55f;
        public const float SlamRingReach = 130f, SlamRingSpeed = 250f;
        public const float SweepCharge = 1.05f, SweepGap = .32f, SweepOffset = 72f;
        public const float SeveredHandSeconds = 9f, SeveredHandHealth = 40f, SeveredHandSize = 44f;
        public const int EyeRingShots = 20, EyeFanShots = 7;
        public const float EyeShotSpeed = 150f, SpiralShotSpeed = 135f;
        /// <summary>CORE phase: the arena folds in (ShrinkingBounds): step inset, interval, telegraph, close time, smallest area.</summary>
        public const int FoldStepX = 60, FoldStepY = 34, FoldMinWidth = 420, FoldMinHeight = 260;
        public const float FoldInterval = 4.5f, FoldWarning = 1.3f, FoldClose = .9f, FoldFirstDelay = 1.6f;

        // THE FIREWALL: two eyes and a mouth on an advancing wall; turrets are extra (not in the bar).
        public const float FirewallEyeHealth = 300f, FirewallMouthHealth = 600f;
        public const float FirewallTotalHealth = FirewallEyeHealth * 2f + FirewallMouthHealth;
        public const float WallDepth = 96f, WallContactDamage = 1f;
        public const float WallSpeed1 = 6f, WallSpeed2 = 9f, WallSpeed3 = 7f;
        /// <summary>The first wall stops this far into the arena (the second wall, at LOCKDOWN, stops WallPairGap past it).</summary>
        public const float WallFirstLimit = 430f;
        /// <summary>Space the wall always leaves before the far edge (one wall), and the gap between two walls.</summary>
        public const float WallFarGap = 300f, WallPairGap = 270f;
        public const float FirewallBeamCharge = 1.1f, FirewallBeamWidth = 13f;
        public const float TurretHealth = 34f, TurretInterval = 2.2f, TurretShotSpeed = 165f, TurretSize = 26f;
        public const int FirewallMinionCap = 6;

        // THE PRISM QUEEN: one fast body.
        public const float PrismHealth = 1500f;
        public const float PrismDashSpeed = 640f, PrismLanceCharge = 1.0f, PrismLanceLength = 560f, PrismLanceRadius = 270f;
        public const int PrismLances = 8, PrismBurstShots = 24;
        public const float PrismShotSpeed = 145f;

        /// <summary>Rainbow for the PRISM QUEEN's shots (by arm / volley) and the code-wall accent.</summary>
        public static readonly Color[] Rainbow =
        {
            new(255, 92, 110), new(255, 168, 72), new(255, 232, 96), new(108, 236, 138), new(96, 206, 255), new(150, 128, 255), new(236, 112, 230),
        };
    }
}
