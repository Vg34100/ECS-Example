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
        // THE CHORUS (Act III final boss), handled by ArenaBossPatternActions + ArenaChorusSystem.
        public const string ChorusRing = "chorus-ring";
        public const string ChorusDash = "chorus-dash";
        public const string ChorusSplit = "chorus-split";
        public const string ChorusRelease = "chorus-release";
        public const string ChorusChoir = "chorus-choir";
        public const string ChorusBlinkTell = "chorus-blink-tell";
        public const string ChorusBlink = "chorus-blink";
        public const string ChorusWaveTell = "chorus-wave-tell";
        public const string ChorusShockwave = "chorus-shockwave";
        public const string ChorusRingPhase = "RING";
        public const string ChorusSplitPhase = "SPLIT";
        public const string ChorusChoirPhase = "CHOIR";
        /// <summary>The Chorus pinned at 0 (Story M15's rewrite finish).</summary>
        public const string ChorusPinnedPhase = "PINNED";
        /// <summary>Health fractions where the Chorus moves to SPLIT and to CHOIR.</summary>
        public const float ChorusSplitAt = .66f, ChorusChoirAt = .33f;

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
        /// CLONES: chase (ChaseTargetComponent) for 2.2 s, then forever: freeze on a .72 s wind-up (every cell the body
        /// and its ghosts will appear on is marked) and split into the body plus three ghosts, chase 3.1-3.85 s.
        /// </summary>
        public static BossPatternRecipe FalseMind()
        {
            var shielded = new BossPatternPhase
            {
                Name = MindShieldedPhase,
                Loops = int.MaxValue,
                Steps = new[]
                {
                    // The tell is a Windup (the body glows, facing the player) while the destination is marked; the drift is
                    // a Coast because it is a position nudge (see ArenaBrainSystem).
                    new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Duration = .72f, ActionId = MindTeleportTell, EndActionId = MindTeleport },
                    new BossPatternStep { Kind = BossStepKind.Coast, Duration = 4.0f, DurationJitter = .8f, ActionId = MindDrift }
                }
            };
            var clonesOpening = new BossPatternPhase
            {
                Name = MindClonesPhase,
                Steps = new[]
                {
                    new BossPatternStep { Kind = BossStepKind.Coast, Duration = 2.2f },
                    new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Duration = .72f, ActionId = MindCloneTell, EndActionId = MindClones }
                }
            };
            var clones = new BossPatternPhase
            {
                Name = MindClonesPhase,
                Steps = new[]
                {
                    new BossPatternStep { Kind = BossStepKind.Coast, Duration = 3.1f, DurationJitter = .75f },
                    new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Duration = .72f, ActionId = MindCloneTell, EndActionId = MindClones }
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

        /// <summary>
        /// THE CHORUS: a white core in a slowly turning ring of magenta fragments; the core is shielded while any fragment
        /// lives (LinkedShieldComponent). Three phases remix the earlier bosses, each entered at a health gate (the gate
        /// interrupts the running step, and the phase's EnterActionId spawns its fragments):
        /// RING (100-66%): six fragments; one at a time breaks off for a Watcher-style chain of three telegraphed dashes
        /// while the core hovers and fires aimed volleys.
        /// SPLIT (66-33%): four heavy fragments; one at a time is released to chase, and each splits into two small chasers
        /// when destroyed (Divider-style). The core fires wide fans.
        /// CHOIR (33-0%): no shield. False-Mind-style: telegraphed blink next to the player and three ghost cores, then
        /// King-style shockwave rings with a gap (dash through or use the gap).
        /// </summary>
        public static BossPatternRecipe Chorus(bool hard)
        {
            var ring = new BossPatternPhase
            {
                Name = ChorusRingPhase,
                Loops = int.MaxValue,
                ExitBelowHealth = ChorusSplitAt,
                InterruptBelowHealth = true,
                EnterActionId = ChorusRing,
                EnterMagnitude = hard ? 8 : 6,
                Steps = new[]
                {
                    new BossPatternStep { Kind = BossStepKind.Hover, Distance = 300f, Speed = 55f, Duration = 2.0f, ShotCount = 3, ShotSpread = .5f, ShotSpeed = 185f, FireInterval = 1.0f },
                    new BossPatternStep { Kind = BossStepKind.Hold, Duration = .5f, ActionId = ChorusDash, Magnitude = 3 },
                    new BossPatternStep { Kind = BossStepKind.Hover, Distance = 300f, Speed = 55f, Duration = 2.6f, ShotCount = 1, ShotSpeed = 215f, FireInterval = .55f }
                }
            };
            var split = new BossPatternPhase
            {
                Name = ChorusSplitPhase,
                Loops = int.MaxValue,
                ExitBelowHealth = ChorusChoirAt,
                InterruptBelowHealth = true,
                EnterActionId = ChorusSplit,
                EnterMagnitude = hard ? 5 : 4,
                Steps = new[]
                {
                    new BossPatternStep { Kind = BossStepKind.Hover, Distance = 260f, Speed = 70f, Duration = 1.6f },
                    new BossPatternStep { Kind = BossStepKind.Hold, Duration = .6f, ActionId = ChorusRelease },
                    new BossPatternStep { Kind = BossStepKind.Hover, Distance = 260f, Speed = 70f, Duration = 2.4f, ShotCount = 5, ShotSpread = 1.0f, ShotSpeed = 170f, FireInterval = 1.15f }
                }
            };
            var choir = new BossPatternPhase
            {
                Name = ChorusChoirPhase,
                Loops = int.MaxValue,
                EnterActionId = ChorusChoir,
                Steps = new[]
                {
                    new BossPatternStep { Kind = BossStepKind.Coast, Duration = .75f, ActionId = ChorusBlinkTell, EndActionId = ChorusBlink },
                    new BossPatternStep { Kind = BossStepKind.Hover, Distance = 240f, Speed = 80f, Duration = 1.4f },
                    new BossPatternStep { Kind = BossStepKind.Windup, Duration = .8f, ActionId = ChorusWaveTell, EndActionId = ChorusShockwave, Magnitude = 0f },
                    new BossPatternStep { Kind = BossStepKind.Hover, Distance = 240f, Speed = 80f, Duration = 2.0f, ShotCount = 3, ShotSpread = .6f, ShotSpeed = 190f, FireInterval = .9f },
                    new BossPatternStep { Kind = BossStepKind.Windup, Duration = .8f, ActionId = ChorusWaveTell, EndActionId = ChorusShockwave, Magnitude = 0f },
                    new BossPatternStep { Kind = BossStepKind.Hover, Distance = 240f, Speed = 80f, Duration = 1.6f }
                }
            };
            return new BossPatternRecipe
            {
                Name = hard ? "THE CHORUS // HARD" : "THE CHORUS", Phases = new[] { ring, split, choir }, LoopFrom = 2,
                // Story M15 (approved revision): the last hit is a long REWRITE on the core. Only the Story mission adds the
                // finish component (the Arcade warp still kills it with damage). Pinned, it sings its last song: rings of
                // force with a gap and slow fans, while you hold REWRITE inside its reach.
                RewriteFinishSeconds = ArenaRewriteTuning.ChorusFinishSeconds,
                FinishPhase = new BossPatternPhase
                {
                    Name = ChorusPinnedPhase,
                    Loops = int.MaxValue,
                    Steps = new[]
                    {
                        // No shockwaves while pinned: a ring shoves the ship out of channel range, and the finish
                        // is a 5 s hold. Slow aimed fans keep it a fight (sidestep while holding).
                        new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Duration = .9f },
                        new BossPatternStep { Kind = BossStepKind.Hold, Duration = .3f, ShotCount = 3, ShotSpread = 1.2f, ShotSpeed = 130f, TrackTarget = false },
                        new BossPatternStep { Kind = BossStepKind.Hold, Duration = 1.6f },
                    }
                }
            };
        }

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
            LoopFrom = 1,
            // Story M8 (approved revision): damage alone cannot win. At 0 ECHO is pinned (Conversion RewriteFinish): it
            // stops moving and keeps a final volley going while you hold REWRITE on it for this long.
            RewriteFinishSeconds = ArenaRewriteTuning.EchoFinishSeconds,
            FinishPhase = new BossPatternPhase
            {
                Name = EchoPinnedPhase,
                Loops = int.MaxValue,
                Steps = new[]
                {
                    // Three slow shots on a glow, then a breath: strafe inside the channel's reach to slip them.
                    new BossPatternStep { Kind = BossStepKind.Windup, Aim = BossAimMode.Target, Duration = .7f },
                    new BossPatternStep { Kind = BossStepKind.Hold, Duration = .25f, ShotCount = 3, ShotSpread = .5f, ShotSpeed = 170f, TrackTarget = false },
                    new BossPatternStep { Kind = BossStepKind.Hold, Duration = 1.0f },
                }
            }
        };

        /// <summary>ECHO's pinned phase (the rewrite finish).</summary>
        public const string EchoPinnedPhase = "PINNED";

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
