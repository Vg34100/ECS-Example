using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>What a boss pattern step does with the body while it runs. Executed by BossPatternSystem.</summary>
    public enum BossStepKind
    {
        /// <summary>Stand still (fire / emit overlays still apply).</summary>
        Hold,
        /// <summary>Stand still and visibly charge: drives an AttackWindupComponent if the entity has one.</summary>
        Windup,
        /// <summary>Travel from the current center to the aim point in exactly Duration seconds (a jump/hop).</summary>
        Hop,
        /// <summary>Move along the aim direction at Speed (a charge or swoop).</summary>
        Dash,
        /// <summary>Fly to the aim point at Speed; ends early on arrival.</summary>
        Reposition,
        /// <summary>Keep Distance from the target while circling it at Speed.</summary>
        Hover,
        /// <summary>
        /// Leave velocity alone: whatever the prototype's action handler or other movement systems set
        /// (a launched dash that keeps its momentum, a chase component) carries on. Timing and actions only.
        /// </summary>
        Coast
    }

    /// <summary>How a step picks its aim point / direction when it starts.</summary>
    public enum BossAimMode
    {
        /// <summary>Reuse the aim captured by an earlier step (a wind-up's locked landing spot or lane).</summary>
        Keep,
        /// <summary>The target's center, clamped to Distance (when &gt; 0) and to the movement bounds.</summary>
        Target,
        /// <summary>A horizontal lane at the target's height, starting at the bounds edge nearest the body and pointing across.</summary>
        LaneAcross
    }

    /// <summary>
    /// One step of a boss phase. Pure data: numbers plus optional action IDs the prototype adapter
    /// turns into telegraphs, spawns or sounds (via <see cref="BossActionRequestComponent"/>).
    /// </summary>
    public sealed class BossPatternStep
    {
        public BossStepKind Kind { get; init; }
        public BossAimMode Aim { get; init; }
        public float Duration { get; init; } = 1f;
        /// <summary>Random extra time in [0, DurationJitter) added each time the step starts.</summary>
        public float DurationJitter { get; init; }
        public float Speed { get; init; }
        /// <summary>Hop/aim clamp (max travel) or Hover keep-away distance.</summary>
        public float Distance { get; init; }
        /// <summary>Dash/Reposition: end the step once the body would leave the movement bounds.</summary>
        public bool StopAtBounds { get; init; } = true;

        /// <summary>Emitted when the step starts. Position = aim point, Direction = aim direction.</summary>
        public string ActionId { get; init; }
        /// <summary>Emitted when the step ends (e.g. a landing).</summary>
        public string EndActionId { get; init; }
        /// <summary>Request magnitude (spawn count etc). 0 sends the step Duration, so telegraphs can match it.</summary>
        public float Magnitude { get; init; }

        // Fire overlay: any step can shoot at the target while it runs.
        public int ShotCount { get; init; }
        /// <summary>Total fan angle in radians across ShotCount shots.</summary>
        public float ShotSpread { get; init; }
        public float ShotSpeed { get; init; } = 180f;
        public float ShotDamage { get; init; } = 1f;
        /// <summary>Seconds between volleys; 0 fires a single volley when the step starts.</summary>
        public float FireInterval { get; init; }
        /// <summary>Volleys aim at the target's current position (true) or along the locked aim (false).</summary>
        public bool TrackTarget { get; init; } = true;
    }

    /// <summary>A named group of steps repeated Loops times before the recipe moves on.</summary>
    public sealed class BossPatternPhase
    {
        public string Name { get; init; } = "";
        public int Loops { get; init; } = 1;
        public BossPatternStep[] Steps { get; init; } = System.Array.Empty<BossPatternStep>();
        /// <summary>Leave this phase (at the next step boundary) once health fraction drops below this. 0 = never.</summary>
        public float ExitBelowHealth { get; init; }
        /// <summary>With <see cref="ExitBelowHealth"/>: leave the moment health drops below it, abandoning the running step
        /// (its EndActionId is not emitted). For bosses whose next phase must start right at a health gate.</summary>
        public bool InterruptBelowHealth { get; init; }
        /// <summary>Emitted once every time the phase is entered, before its first step starts (spawn this phase's
        /// minions, change the look). Position = body center, Direction = aim, Magnitude = <see cref="EnterMagnitude"/>.</summary>
        public string EnterActionId { get; init; }
        public float EnterMagnitude { get; init; }
    }

    /// <summary>A boss as data: phases run in order; the recipe loops back to <see cref="LoopFrom"/> after the last one.</summary>
    public sealed class BossPatternRecipe
    {
        public string Name { get; init; } = "";
        public BossPatternPhase[] Phases { get; init; } = System.Array.Empty<BossPatternPhase>();
        /// <summary>Phase index the recipe wraps to after the last phase (lets an intro phase run once).</summary>
        public int LoopFrom { get; init; }
        /// <summary>
        /// Optional boss "rewrite finish" (Conversion/RewriteFinish): when &gt; 0, the boss is not killed at 0 health but
        /// pinned there (unhurtable, held) until a channel of this many seconds lands on it.
        /// </summary>
        public float RewriteFinishSeconds { get; init; }
        /// <summary>What the boss does while pinned (the runner switches to this phase alone; e.g. a final volley, no movement).</summary>
        public BossPatternPhase FinishPhase { get; init; }

        /// <summary>Index of the first phase called <paramref name="name"/>, or -1.</summary>
        public int PhaseIndex(string name) => System.Array.FindIndex(Phases, phase => phase.Name == name);
    }

    /// <summary>Runtime state for an entity executing a <see cref="BossPatternRecipe"/>.</summary>
    public struct BossPatternRunnerComponent
    {
        public BossPatternRecipe Recipe;
        /// <summary>Area the body may move in (lanes, hops and hovers are clamped to it).</summary>
        public Rectangle Bounds;
        public int PhaseIndex;
        public int StepIndex;
        public int Loop;
        public float StepTimer;
        public float FireTimer;
        public bool StepStarted;
        /// <summary>A prototype system may set this (&gt;= 0) to force a phase change at the next step boundary.</summary>
        public int RequestedPhase;
        /// <summary>With <see cref="RequestedPhase"/>: abandon the current step on the next update instead of
        /// letting it finish (its EndActionId is not emitted). For "the shield just broke" style switches.</summary>
        public bool InterruptStep;
        /// <summary>Total phases entered, for presentation and tests.</summary>
        public int PhasesEntered;
        public Vector2 AimPoint;
        public Vector2 AimDirection;
        public Vector2 StepOrigin;
        /// <summary>Initial delay before the first step.</summary>
        public float Delay;

        public BossPatternRunnerComponent(BossPatternRecipe recipe, Rectangle bounds, float delay = 0f)
        {
            Recipe = recipe; Bounds = bounds; PhaseIndex = 0; StepIndex = 0; Loop = 0; StepTimer = 0f; FireTimer = 0f;
            StepStarted = false; RequestedPhase = -1; InterruptStep = false; PhasesEntered = 1; AimPoint = Vector2.Zero; AimDirection = Vector2.UnitX;
            StepOrigin = Vector2.Zero; Delay = delay;
        }

        public BossPatternPhase CurrentPhase => Recipe != null && PhaseIndex >= 0 && PhaseIndex < Recipe.Phases.Length ? Recipe.Phases[PhaseIndex] : null;
        public BossPatternStep CurrentStep
        {
            get
            {
                var phase = CurrentPhase;
                return phase != null && StepIndex >= 0 && StepIndex < phase.Steps.Length ? phase.Steps[StepIndex] : null;
            }
        }
    }

    /// <summary>Emits a <see cref="BossActionRequestComponent"/> every Interval seconds (summons, hazards).</summary>
    public struct PeriodicBossActionComponent
    {
        public string ActionId;
        public float Interval;
        public float Timer;
        public float Magnitude;
        public PeriodicBossActionComponent(string actionId, float interval, float initialDelay, float magnitude = 0f)
        { ActionId = actionId; Interval = interval; Timer = initialDelay; Magnitude = magnitude; }
    }

    /// <summary>Shrinks (or grows) the collider with health: scale = lerp(MinScale, 1, health / max).</summary>
    public struct ScaleWithHealthComponent
    {
        public Vector2 BaseSize;
        public float MinScale;
        /// <summary>Last applied scale; presentation reads it.</summary>
        public float Scale;
        public ScaleWithHealthComponent(Vector2 baseSize, float minScale)
        { BaseSize = baseSize; MinScale = minScale; Scale = 1f; }
    }
}
