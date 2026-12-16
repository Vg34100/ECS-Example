using System;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// "Reasons to dig" numbers in one place (2026-12-13, plan step 1b): ore pockets worth a detour, the new enemies,
    /// tremors (per-level pressure) and heavy pockets (hook 3). Tune here.
    /// </summary>
    public static class DigReasonsRules
    {
        // ---------------- pockets (DigPocketPlanner) ----------------
        /// <summary>Clearly-worth-it pockets per level: 2..4, off the guaranteed route.</summary>
        public const int MinPockets = 2, MaxPockets = 4;
        /// <summary>Pocket centre keeps this far from room edges (cells).</summary>
        public const int PocketMarginX = 44, PocketMarginY = 40;
        /// <summary>Gem core radius (cells) and the rich gold ring around it.</summary>
        public const int GemCoreMin = 2, GemCoreMax = 3, VeinRing = 3;
        /// <summary>Hard-rock shell thickness around a HARD SHELL pocket.</summary>
        public const int ShellThickness = 5;
        /// <summary>Pockets never sit closer than this to the spawn or the lift (px).</summary>
        public const float PocketClearance = 80f;
        /// <summary>A pocket worth less than this many gold cells gets a gem core added.</summary>
        public const int MinPocketValue = 90;
        /// <summary>Route ore is thinned to this share of the old scatter (pockets carry the value now).</summary>
        public const float RouteOreShare = 0.35f;

        // ---------------- glint ----------------
        /// <summary>Pocket glint radius and strength (DigGlowRenderSystem; faint so terrain still reads).</summary>
        public const float GlintRadius = 12f, GlintAlpha = 0.32f;

        // ---------------- enemies ----------------
        // Health and contact damage are multiplied by the level toughness (DigShiftFactory: sentence x (1 + 0.08 x level)).
        public const float GrubHealth = 4f, GrubWakeRadius = 26f, GrubDigWakeRadius = 40f, GrubLeash = 72f, GrubHopInterval = 1.0f;
        public const float ThiefHealth = 2f, ThiefNoticeRadius = 90f, ThiefSpeed = 30f, ThiefFleeSpeed = 36f, ThiefEscapeAfter = 7f;
        /// <summary>A pilferer takes this share of carried gold (plus <see cref="ThiefTakeFlat"/>), capped by what you carry.</summary>
        public const float ThiefTakeShare = 0.2f;
        public const int ThiefTakeFlat = 10;
        /// <summary>Pilferer routes (PixelNavField, 2026-12-15): it notices a miner whose route is at most
        /// <see cref="ThiefNoticeRoute"/> px long, chases while the route is under <see cref="ThiefChaseRoute"/> px, rebuilds the
        /// route every <see cref="ThiefRepath"/> s, gives up after <see cref="ThiefLoseRoute"/> s with no route, flees around
        /// the miner (never within <see cref="ThiefAvoidRadius"/> px) and can climb tunnel walls.</summary>
        public const float ThiefNoticeRoute = 170f, ThiefChaseRoute = 260f, ThiefRepath = 0.3f, ThiefLoseRoute = 1.5f, ThiefAvoidRadius = 26f;
        /// <summary>Cornered this long while fleeing (no way farther from the miner), it digs out early with the gold.</summary>
        public const float ThiefCorneredDigOut = 3.5f;
        public const float ThiefClimbSpeedShare = 0.7f;
        /// <summary>Straight-up leap from a floor into a shaft opening (px).</summary>
        public const float ThiefJump = 24f;
        /// <summary>Picking an escape, a spot this far (px) above where the miner can stand still counts as in reach (jump + swing).</summary>
        public const float ThiefMinerReach = 20f;
        public const float TickHealth = 2f, TickDropRange = 10f, TickDropDepth = 100f, TickHopInterval = 0.85f;
        public const float MimicHealth = 5f, MimicWakeRadius = 10f, MimicAwakeTime = 6f;
        /// <summary>A dead mimic pays this much gold (it was a vein after all).</summary>
        public const int MimicGold = 18;
        public const float SpitterHealth = 3f, SpitterMinRange = 50f, SpitterMaxRange = 120f, SpitterInterval = 2.2f, GlobGravity = 220f;
        public const float MoleHealth = 4f, MoleSpeed = 18f, MoleAggro = 120f, MoleRest = 8f, MoleCeilingAbove = 22f;
        /// <summary>Mole in the rock: its tunnel radius (px), the route lattice step (px) and how much solid rock (px) a
        /// route point needs on every side (so the tunnel never breaks into a cave on the way), how long it hollows,
        /// how often it sheds dirt, and the search margin (px) around start and goal.</summary>
        public const int MoleTunnelRadius = 2, MoleRouteStep = 3, MoleRouteMargin = 4, MoleRouteWindow = 30;
        public const float MoleHollowTime = 1.6f, MoleDirtEvery = 0.12f;
        /// <summary>Mole in the open: break-out hop (px/s), walk speed, seconds out before it digs back down, and how fast
        /// it sinks into the floor (px/s). It only surfaces at a miner within <see cref="MoleSurfaceReach"/> px of rock it can reach.</summary>
        public const float MolePopSpeed = 60f, MoleWalkSpeed = 22f, MoleExposedTime = 3.5f, MoleSinkSpeed = 10f, MoleSurfaceReach = 40f;
        public const float FireBatHealth = 2f, FireBatStalk = 52f, FireBatWindup = 0.55f, FireBatDiveSpeed = 125f, FireBatDiveTime = 0.8f, FireBatRecover = 1.4f, FireBatDamage = 2f;
        /// <summary>Rock dwellers (worm, burrower) stay in the ground: a point with no rock within
        /// <see cref="BurrowAirReach"/> px (square) is open cave, not a tunnel, so they turn along the rock instead of
        /// moving their centre there (the head can still poke that far out of a wall to bite).</summary>
        public const int BurrowAirReach = 4;
        public const float WormHealth = 8f, WormSpeed = 24f, WormDamage = 2f;
        /// <summary>How far each tool is heard (px): the drill is loud, the pickaxe quiet, bombs very loud (worm, hook 4 lite).</summary>
        public const float PickNoise = 70f, DrillNoise = 220f, BombNoise = 320f, NoiseLife = 1.5f;
        public const float SlugHealth = 5f, SlugSpeed = 7f, SlugTrailEvery = 0.45f, SlugTrailLife = 5f, SlugTrailDamage = 1f;
        /// <summary>Nests pay this much carried gold besides <see cref="DigShiftRules.NestIron"/> iron.</summary>
        public const int NestGold = 40;

        // ---------------- tremors (DigTremorPressure) ----------------
        /// <summary>Seconds on a level before the tremor warning (scenario <c>tremor:N</c> / <c>tremor:off</c>).</summary>
        public const float TremorStart = 90f;
        /// <summary>Shake and dust before the first rock falls.</summary>
        public const float TremorWarning = 4f;
        /// <summary>Time between drops: from <see cref="TremorIntervalStart"/> down to <see cref="TremorIntervalEnd"/> over <see cref="TremorRamp"/> s.</summary>
        public const float TremorIntervalStart = 6.5f, TremorIntervalEnd = 2.2f, TremorRamp = 120f;
        /// <summary>Each drop cracks and trickles this long before it lets go.</summary>
        public const float TremorDropWarning = 1.1f;
        /// <summary>Drop size (cells): from a crumb (w x h at the start) to a slab (at the end of the ramp).</summary>
        public const int TremorMinWidth = 4, TremorMaxWidth = 12, TremorMinHeight = 3, TremorMaxHeight = 6;
        /// <summary>Drops land within this many px of the player (sideways), never right inside their body.</summary>
        public const float TremorReach = 80f;

        public static float TremorInterval(float sinceStart) =>
            TremorIntervalStart + (TremorIntervalEnd - TremorIntervalStart) * Math.Clamp(sinceStart / TremorRamp, 0f, 1f);

        public static (int Width, int Height) TremorSize(float sinceStart)
        {
            float t = Math.Clamp(sinceStart / TremorRamp, 0f, 1f);
            return ((int)MathF.Round(TremorMinWidth + (TremorMaxWidth - TremorMinWidth) * t), (int)MathF.Round(TremorMinHeight + (TremorMaxHeight - TremorMinHeight) * t));
        }

        // ---------------- heavy pockets (hook 3) ----------------
        /// <summary>At a full satchel: walk speed -30%, jump height -30% (the curve is linear in the load).</summary>
        public const float HeavyMaxSlow = 0.30f, HeavyMaxJumpLoss = 0.30f;
        /// <summary>Iron weighs this much per unit against the satchel's gold capacity.</summary>
        public const float IronWeight = 1f;

        /// <summary>0..1: how full the satchel is by weight (gold + iron against the carry cap).</summary>
        public static float Load(in DigPlayerComponent player)
        {
            if (player.CarryCap <= 0) return 0f;
            return Math.Clamp((player.Gold + player.Iron * IronWeight) / player.CarryCap, 0f, 1f);
        }

        public static float SpeedFactor(float load) => 1f - HeavyMaxSlow * Math.Clamp(load, 0f, 1f);
        public static float JumpHeightFactor(float load) => 1f - HeavyMaxJumpLoss * Math.Clamp(load, 0f, 1f);
        /// <summary>Jump speed factor for a jump height factor (height grows with the square of the take-off speed).</summary>
        public static float JumpSpeedFactor(float load) => MathF.Sqrt(JumpHeightFactor(load));

        /// <summary>What CLOCK OUT at the next lift would bank right now: carried gold + depth bonus.</summary>
        public static int BankValue(int gold, int levelIndex) => gold + DigShiftRules.DepthBonus(gold, levelIndex + 1);
    }
}
