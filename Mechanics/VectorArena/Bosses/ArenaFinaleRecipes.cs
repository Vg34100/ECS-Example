using ECS_Base.Mechanics.Combat.Components;

namespace ECS_Base.Mechanics.VectorArena.Bosses
{
    /// <summary>
    /// The Arcade final bosses as BossPatternRecipes (vr2-finale). <c>twist</c> = loops already completed in the run: each
    /// loop adds steps or harder actions (the loop twist is data on the recipe). Actions <c>finale.*</c> are handled by
    /// <see cref="ArenaFinaleActions"/>; the multi-part bodies by ArenaArchitectSystem / ArenaFirewallSystem.
    /// </summary>
    public static class ArenaFinaleRecipes
    {
        // THE ARCHITECT
        public const string ArchRise = "finale.arch.rise", ArchSlam = "finale.arch.slam", ArchSweep = "finale.arch.sweep",
            ArchEyeOpen = "finale.arch.eyeopen", ArchRing = "finale.arch.ring", ArchSpiral = "finale.arch.spiral", ArchMinions = "finale.arch.minions",
            ArchCore = "finale.arch.core", ArchCross = "finale.arch.cross";
        public const string ArchHandsPhase = "HANDS", ArchEyePhase = "EYE", ArchCorePhase = "CORE";
        // THE FIREWALL
        public const string FwStart = "finale.fw.start", FwBeam = "finale.fw.beam", FwSpit = "finale.fw.spit",
            FwBreach = "finale.fw.breach", FwLockdown = "finale.fw.lockdown";
        public const string FwAdvancePhase = "ADVANCE", FwBreachPhase = "BREACH", FwLockdownPhase = "LOCKDOWN";
        // THE PRISM QUEEN
        public const string PqSpiral = "finale.pq.spiral", PqLances = "finale.pq.lances", PqDashTell = "finale.pq.dashtell",
            PqBurst = "finale.pq.burst", PqGrid = "finale.pq.grid", PqTrail = "finale.pq.trail", PqTwinSpiral = "finale.pq.twinspiral";
        public const string PqDawnPhase = "DAWN", PqNoonPhase = "NOON", PqDuskPhase = "DUSK";

        public static bool Handles(string actionId) => actionId != null && actionId.StartsWith("finale.", System.StringComparison.Ordinal);

        private static BossPatternStep Hold(float seconds, string action = null, float magnitude = 0f) =>
            new() { Kind = BossStepKind.Hold, Duration = seconds, ActionId = action, Magnitude = magnitude };

        /// <summary>
        /// THE ARCHITECT. RISE (once), then HANDS (slams and sweeps) until both hands are gone, EYE (rings, aimed fans, a
        /// spiral, minions) until the eye is gone, CORE (spirals, a beam cross, rings) while the walls fold in. ArenaArchitectSystem
        /// moves it on to the next phase when a part group falls (RequestedPhase). Twist 1: a third hand and double slams;
        /// twist 2: an extra spiral in the EYE phase.
        /// </summary>
        public static BossPatternRecipe Architect(int twist)
        {
            var handSteps = new System.Collections.Generic.List<BossPatternStep>
            {
                Hold(.9f),
                Hold(1.7f, ArchSlam, twist >= 1 ? 2 : 1),
                Hold(2.3f, ArchSweep),
                Hold(1.5f, ArchSlam, 1),
            };
            if (twist >= 1) handSteps.Add(Hold(1.9f, ArchSweep));
            var eyeSteps = new System.Collections.Generic.List<BossPatternStep>
            {
                Hold(.8f),
                Hold(1.2f, ArchRing),
                new() { Kind = BossStepKind.Hold, Duration = 1.4f, ShotCount = ArenaFinaleTuningRef.EyeFanShots, ShotSpread = .95f, FireInterval = .42f,
                    ShotSpeed = ArenaFinaleTuningRef.EyeShotSpeed },
                Hold(3.4f, ArchSpiral, 3f),
                Hold(.8f, ArchMinions, 3f),
            };
            if (twist >= 2) eyeSteps.Insert(2, Hold(2.6f, ArchSpiral, 2.4f));
            return new BossPatternRecipe
            {
                Name = twist > 0 ? $"THE ARCHITECT LOOP {twist + 1}" : "THE ARCHITECT",
                LoopFrom = 1,
                Phases = new[]
                {
                    new BossPatternPhase { Name = "RISE", Loops = 1, EnterActionId = ArchRise, Steps = new[] { Hold(ArenaFinaleTuningRef.RiseSeconds) } },
                    new BossPatternPhase { Name = ArchHandsPhase, Loops = 9999, Steps = handSteps.ToArray() },
                    new BossPatternPhase { Name = ArchEyePhase, Loops = 9999, EnterActionId = ArchEyeOpen, Steps = eyeSteps.ToArray() },
                    new BossPatternPhase
                    {
                        Name = ArchCorePhase, Loops = 9999, EnterActionId = ArchCore,
                        Steps = new[] { Hold(1.0f), Hold(4.2f, ArchSpiral, 4f), Hold(2.1f, ArchCross), Hold(1.3f, ArchRing), Hold(1.8f, ArchCross) },
                    },
                },
            };
        }

        /// <summary>
        /// THE FIREWALL. ADVANCE to 60% (beams, spit), BREACH to 30% (faster wall, fresh turrets, double beams), LOCKDOWN
        /// (a second wall from the other side, the arena wraps top to bottom). Twist 1: shorter gaps and more spit; twist 2:
        /// the second wall comes at BREACH (handled by the action); twist 3: a third eye.
        /// </summary>
        public static BossPatternRecipe Firewall(int twist)
        {
            float pace = twist >= 1 ? .8f : 1f;
            return new BossPatternRecipe
            {
                Name = twist > 0 ? $"THE FIREWALL LOOP {twist + 1}" : "THE FIREWALL",
                LoopFrom = 2,
                Phases = new[]
                {
                    new BossPatternPhase
                    {
                        Name = FwAdvancePhase, Loops = 9999, ExitBelowHealth = .6f, InterruptBelowHealth = true, EnterActionId = FwStart,
                        Steps = new[] { Hold(1.6f), Hold(2.8f * pace, FwBeam, 1), Hold(2.3f * pace, FwSpit, twist >= 1 ? 3 : 2), Hold(2.6f * pace, FwBeam, 1) },
                    },
                    new BossPatternPhase
                    {
                        Name = FwBreachPhase, Loops = 9999, ExitBelowHealth = .3f, InterruptBelowHealth = true, EnterActionId = FwBreach,
                        Steps = new[] { Hold(1.0f), Hold(2.4f * pace, FwBeam, 2), Hold(2.0f * pace, FwSpit, twist >= 1 ? 3 : 2), Hold(2.2f * pace, FwBeam, 2) },
                    },
                    new BossPatternPhase
                    {
                        Name = FwLockdownPhase, Loops = 9999, EnterActionId = FwLockdown,
                        Steps = new[] { Hold(1.4f), Hold(2.2f * pace, FwBeam, 2), Hold(1.8f * pace, FwSpit, twist >= 1 ? 2 : 1), Hold(2.0f * pace, FwBeam, 3) },
                    },
                },
            };
        }

        /// <summary>
        /// THE PRISM QUEEN. DAWN to 65% (rainbow spiral while circling, converging lances, a dash across), NOON to 30%
        /// (faster spiral, prism bursts, a lance grid, dash), DUSK (counter-rotating spirals, dash chains that leave lances).
        /// Twist 1: two more spiral arms; twist 2: more lances and one more dash in each chain.
        /// </summary>
        public static BossPatternRecipe PrismQueen(int twist)
        {
            int extraDash = twist >= 2 ? 1 : 0;
            BossPatternStep[] Dash(float windup, int chain)
            {
                var steps = new System.Collections.Generic.List<BossPatternStep>();
                for (int i = 0; i < chain; i++)
                {
                    steps.Add(new BossPatternStep { Kind = BossStepKind.Reposition, Aim = BossAimMode.LaneAcross, Speed = 520f, Duration = 1.2f });
                    steps.Add(new BossPatternStep { Kind = BossStepKind.Windup, Duration = windup, ActionId = PqDashTell, Magnitude = windup });
                    steps.Add(new BossPatternStep { Kind = BossStepKind.Dash, Speed = ArenaFinaleTuningRef.PrismDashSpeed, Duration = 2.2f, EndActionId = PqTrail });
                }
                steps.Add(Hold(.35f));
                return steps.ToArray();
            }
            BossPatternStep Circle(float seconds, string action = null, float magnitude = 0f) =>
                new() { Kind = BossStepKind.Hover, Distance = 230f, Speed = 150f, Duration = seconds, ActionId = action, Magnitude = magnitude };

            var dawn = new System.Collections.Generic.List<BossPatternStep> { Circle(2.8f, PqSpiral, 2.6f), Circle(.4f), Hold(1.6f, PqLances, 1f) };
            dawn.AddRange(Dash(.75f, 1 + extraDash));
            var noon = new System.Collections.Generic.List<BossPatternStep> { Circle(2.4f, PqSpiral, 2.3f), Hold(1.3f, PqBurst), Circle(.5f), Hold(2.0f, PqGrid), Hold(1.4f, PqLances, 1f) };
            noon.AddRange(Dash(.6f, 1 + extraDash));
            var dusk = new System.Collections.Generic.List<BossPatternStep> { Circle(3.0f, PqTwinSpiral, 2.8f), Hold(1.2f, PqBurst), Hold(1.5f, PqLances, 1f) };
            dusk.AddRange(Dash(.55f, 2 + extraDash));
            dusk.Add(Hold(1.8f, PqGrid));
            return new BossPatternRecipe
            {
                Name = twist > 0 ? $"THE PRISM QUEEN LOOP {twist + 1}" : "THE PRISM QUEEN",
                LoopFrom = 2,
                Phases = new[]
                {
                    new BossPatternPhase { Name = PqDawnPhase, Loops = 9999, ExitBelowHealth = .65f, InterruptBelowHealth = true, Steps = dawn.ToArray() },
                    new BossPatternPhase { Name = PqNoonPhase, Loops = 9999, ExitBelowHealth = .3f, InterruptBelowHealth = true, Steps = noon.ToArray() },
                    new BossPatternPhase { Name = PqDuskPhase, Loops = 9999, Steps = dusk.ToArray() },
                },
            };
        }

        /// <summary>Recipe for a final boss kind (Codex, tests).</summary>
        public static BossPatternRecipe For(ECS_Base.Mechanics.VectorArena.Components.ArenaBossKind kind, int twist) => kind switch
        {
            ECS_Base.Mechanics.VectorArena.Components.ArenaBossKind.Architect => Architect(twist),
            ECS_Base.Mechanics.VectorArena.Components.ArenaBossKind.Firewall => Firewall(twist),
            _ => PrismQueen(twist),
        };

        /// <summary>Tuning the recipes read (aliases, so the recipe file stays data only).</summary>
        private static class ArenaFinaleTuningRef
        {
            public const int EyeFanShots = Data.ArenaFinaleTuning.EyeFanShots;
            public const float EyeShotSpeed = Data.ArenaFinaleTuning.EyeShotSpeed;
            public const float RiseSeconds = Data.ArenaFinaleTuning.ArchitectRiseSeconds;
            public const float PrismDashSpeed = Data.ArenaFinaleTuning.PrismDashSpeed;
        }
    }
}
