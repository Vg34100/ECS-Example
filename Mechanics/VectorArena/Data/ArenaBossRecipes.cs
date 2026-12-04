using System;
using ECS_Base.Mechanics.Combat.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Data-driven boss patterns (run by the shared BossPatternSystem). A boss is a list of phases;
    /// each phase is a list of steps with numbers. Action IDs ("king-*", "insect-*") are turned into
    /// telegraphs and spawns by ArenaBossPatternActions. Watcher/Divider/False Mind still use their
    /// older code paths; see ecs-migration.md for how they map onto this format.
    /// </summary>
    public static class ArenaBossRecipes
    {
        // Action IDs handled by ArenaBossPatternActions.
        public const string KingHopTell = "king-hop-tell";
        public const string KingLand = "king-land";
        public const string KingCharge = "king-charge";
        public const string KingShooters = "king-shooters";
        public const string InsectLane = "insect-lane";
        public const string InsectSeekers = "insect-seekers";
        public const string InsectSwoop = "insect-swoop";
        public const string MindConfuse = "mind-confuse";
        public const string WormBrood = "worm-brood";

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
    }
}
