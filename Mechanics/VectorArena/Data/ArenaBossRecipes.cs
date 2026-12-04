using System;
using ECS_Base.Mechanics.Combat.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Data-driven boss patterns (run by the shared BossPatternSystem). A boss is a list of phases;
    /// each phase is a list of steps with numbers. Action IDs ("eye-*", "mind-*", "king-*", "insect-*") are
    /// turned into telegraphs, velocities and spawns by ArenaBossPatternActions. The Divider needs no runner:
    /// its body is segments (a shared HealthPool) and its Hard Mode brood is a PeriodicBossActionComponent.
    /// </summary>
    public static class ArenaBossRecipes
    {
        // Action IDs handled by ArenaBossPatternActions.
        public const string EyeTell = "eye-tell";
        public const string EyeDash = "eye-dash";
        public const string EyeRecover = "eye-recover";
        public const string MindTeleportTell = "mind-teleport-tell";
        public const string MindTeleport = "mind-teleport";
        public const string MindDrift = "mind-drift";
        public const string MindCloneTell = "mind-clone-tell";
        public const string MindClones = "mind-clones";
        public const string MindShieldedPhase = "SHIELDED";
        public const string MindClonesPhase = "CLONES";
        public const string KingHopTell = "king-hop-tell";
        public const string KingLand = "king-land";
        public const string KingCharge = "king-charge";
        public const string KingShooters = "king-shooters";
        public const string InsectLane = "insect-lane";
        public const string InsectSeekers = "insect-seekers";
        public const string InsectSwoop = "insect-swoop";
        public const string MindConfuse = "mind-confuse";
        public const string WormBrood = "worm-brood";
        public const string EchoDashTell = "echo-dash-tell";
        public const string EchoRay = "echo-ray";
        public const string EchoDuelPhase = "DUEL", EchoFrenzyPhase = "FRENZY";

        /// <summary>
        /// The Watcher: tell, dash, tell, dash, tell, dash, recover. Steps coast: the eye-* actions launch the
        /// body (nav-routed toward the player) and it keeps that momentum, bent along walls by NavigationAssist.
        /// </summary>
        public static BossPatternRecipe Watcher() => WatcherChain("THE WATCHER", .28f, .42f, .20f, .42f, .20f, .42f, 1.25f);

        /// <summary>A Watcher dash chain: durations alternate tell, dash, tell, dash...; the last one is the recover.</summary>
        public static BossPatternRecipe WatcherChain(string name, params float[] tellDashThenRecover)
        {
            var steps = new BossPatternStep[tellDashThenRecover.Length];
            for (int i = 0; i < steps.Length; i++)
            {
                string action = i == steps.Length - 1 ? EyeRecover : i % 2 == 0 ? EyeTell : EyeDash;
                steps[i] = new BossPatternStep { Kind = BossStepKind.Coast, Duration = tellDashThenRecover[i], ActionId = action };
            }
            return new BossPatternRecipe { Name = name, Phases = new[] { new BossPatternPhase { Name = "DASHES", Steps = steps } } };
        }

        /// <summary>
        /// The False Mind. SHIELDED (until ArenaBrainSystem sees every creeper dead and requests CLONES), starting at once:
        /// telegraph a teleport near the player, blink there, drift toward the player for 4-4.8 s.
        /// CLONES: chase (ChaseTargetComponent) for 2.2 s, then forever: freeze on a .72 s telegraph and split into
        /// the body plus three ghosts, chase 3.1-3.85 s.
        /// </summary>
        public static BossPatternRecipe FalseMind()
        {
            var shielded = new BossPatternPhase
            {
                Name = MindShieldedPhase,
                Loops = int.MaxValue,
                Steps = new[]
                {
                    // Coasts: the body is not moving here, and the drift is a position nudge (see ArenaBrainSystem).
                    new BossPatternStep { Kind = BossStepKind.Coast, Duration = .72f, ActionId = MindTeleportTell, EndActionId = MindTeleport },
                    new BossPatternStep { Kind = BossStepKind.Coast, Duration = 4.0f, DurationJitter = .8f, ActionId = MindDrift }
                }
            };
            var clonesOpening = new BossPatternPhase
            {
                Name = MindClonesPhase,
                Steps = new[]
                {
                    new BossPatternStep { Kind = BossStepKind.Coast, Duration = 2.2f },
                    new BossPatternStep { Kind = BossStepKind.Hold, Duration = .72f, ActionId = MindCloneTell, EndActionId = MindClones }
                }
            };
            var clones = new BossPatternPhase
            {
                Name = MindClonesPhase,
                Steps = new[]
                {
                    new BossPatternStep { Kind = BossStepKind.Coast, Duration = 3.1f, DurationJitter = .75f },
                    new BossPatternStep { Kind = BossStepKind.Hold, Duration = .72f, ActionId = MindCloneTell, EndActionId = MindClones }
                }
            };
            return new BossPatternRecipe { Name = "THE FALSE MIND", Phases = new[] { shielded, clonesOpening, clones }, LoopFrom = 2 };
        }

        /// <summary>The King: endless telegraphed hops at the player. Hard: Shooter summons and a six-shot charged spread.</summary>
        public static BossPatternRecipe King(bool hard)
        {
            var hops = new BossPatternPhase { Name = "HOPS", Loops = hard ? 3 : 1, Steps = KingHop() };
            if (!hard) return new BossPatternRecipe { Name = "THE KING", Phases = new[] { hops } };
            var volley = new BossPatternPhase
            {
                Name = "VOLLEY",
                Steps = new[]
                {
                    new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Duration = .95f, ActionId = KingCharge },
                    new BossPatternStep { Kind = BossStepKind.Hold, Duration = .45f, ShotCount = 6, ShotSpread = 1.25f, ShotSpeed = 165f, TrackTarget = false }
                }
            };
            var summon = new BossPatternPhase
            {
                Name = "SUMMON",
                Steps = new[] { new BossPatternStep { Kind = BossStepKind.Hold, Duration = .7f, ActionId = KingShooters, Magnitude = 2 } }
            };
            return new BossPatternRecipe { Name = "THE KING // HARD", Phases = new[] { hops, volley, hops, summon, volley } };
        }

        private static BossPatternStep[] KingHop() => new[]
        {
            // Wind-up locks the landing spot (clamped to 175 px) and the telegraph shows it for the whole wind-up.
            new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Distance = 175f, Duration = .62f, ActionId = KingHopTell },
            new BossPatternStep { Kind = BossStepKind.Hop, Duration = .42f, EndActionId = KingLand },
            new BossPatternStep { Kind = BossStepKind.Hold, Duration = .32f }
        };

        /// <summary>The Insect: (a) lane charges, (b) hover + Seeker spawns, (c) rapid fire while hovering and swooping.</summary>
        public static BossPatternRecipe Insect(bool hard)
        {
            var charges = new BossPatternPhase
            {
                Name = "CHARGES",
                Loops = hard ? 5 : 3,
                Steps = new[]
                {
                    new BossPatternStep { Kind = BossStepKind.Reposition, Aim = BossAimMode.LaneAcross, Speed = 430f, Duration = 1.8f },
                    new BossPatternStep { Kind = BossStepKind.Windup, Duration = .7f, ActionId = InsectLane },
                    new BossPatternStep { Kind = BossStepKind.Dash, Speed = 560f, Duration = 2.4f },
                    new BossPatternStep { Kind = BossStepKind.Hold, Duration = .25f }
                }
            };
            var brood = new BossPatternPhase
            {
                Name = "BROOD",
                Loops = hard ? 3 : 2,
                Steps = new[]
                {
                    new BossPatternStep { Kind = BossStepKind.Hover, Distance = 240f, Speed = 85f, Duration = 1.0f, ActionId = InsectSeekers, Magnitude = hard ? 5 : 3 },
                    new BossPatternStep { Kind = BossStepKind.Hover, Distance = 240f, Speed = 85f, Duration = 2.2f }
                }
            };
            var strafe = new BossPatternPhase
            {
                Name = "STRAFE",
                Loops = 3,
                Steps = new[]
                {
                    new BossPatternStep { Kind = BossStepKind.Hover, Distance = 220f, Speed = 115f, Duration = 1.7f, ShotCount = 1, FireInterval = .24f, ShotSpeed = 210f },
                    new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Duration = .45f, ActionId = InsectSwoop },
                    new BossPatternStep { Kind = BossStepKind.Dash, Speed = 440f, Duration = .5f },
                    new BossPatternStep { Kind = BossStepKind.Hold, Duration = .3f }
                }
            };
            return new BossPatternRecipe { Name = hard ? "THE INSECT // HARD" : "THE INSECT", Phases = new[] { charges, brood, strafe } };
        }
    
        /// <summary>
        /// ECHO (Story M08), a rival VECTOR unit flying the player's arsenal in a loop: strafe, SPREAD SHOT (wind-up, 5-shot fan),
        /// telegraphed dash, PIERCER (wind-up, three fast shots), RAY GUN (the beam line shows for the whole wind-up, then fires).
        /// Every attack has a tell. DUEL runs until 50% health, then FRENZY: the same loop with ~25% shorter tells and strafes.
        /// The Story mission adds the Seekers at 50%.
        /// </summary>
        public static BossPatternRecipe Echo() => new BossPatternRecipe
        {
            Name = "ECHO // UNIT 01",
            Phases = new[] { EchoLoop(EchoDuelPhase, 1f, .5f), EchoLoop(EchoFrenzyPhase, .75f, 0f) },
            LoopFrom = 1
        };

        private static BossPatternPhase EchoLoop(string name, float tempo, float exitBelowHealth) => new BossPatternPhase
        {
            Name = name,
            Loops = int.MaxValue,
            ExitBelowHealth = exitBelowHealth,
            Steps = new[]
            {
                new BossPatternStep { Kind = BossStepKind.Hover, Distance = 300f, Speed = 175f, Duration = 1.3f * tempo },
                // SPREAD SHOT
                new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Duration = .55f * tempo },
                new BossPatternStep { Kind = BossStepKind.Hold, Duration = .3f, ShotCount = 5, ShotSpread = .8f, ShotSpeed = 230f, TrackTarget = false },
                // Dash: arrow telegraph along the locked aim, then a short burst
                new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Duration = .45f * tempo, ActionId = EchoDashTell },
                new BossPatternStep { Kind = BossStepKind.Dash, Speed = 520f, Duration = .38f },
                new BossPatternStep { Kind = BossStepKind.Hover, Distance = 260f, Speed = 175f, Duration = 1f * tempo },
                // PIERCER
                new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Duration = .5f * tempo },
                new BossPatternStep { Kind = BossStepKind.Hold, Duration = .62f, ShotCount = 1, ShotSpeed = 380f, FireInterval = .2f },
                new BossPatternStep { Kind = BossStepKind.Hover, Distance = 320f, Speed = 175f, Duration = 1.1f * tempo },
                // RAY GUN
                new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Duration = .9f * tempo, ActionId = EchoRay },
                new BossPatternStep { Kind = BossStepKind.Hold, Duration = .35f },
            }
        };
}
}
