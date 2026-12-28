using System.Collections.Generic;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>What ArenaChallengeSystem saw last frame (to turn run state into counter deltas). On the run entity.</summary>
    public sealed class ArenaChallengeWatch
    {
        public int Kills, Wave, Grazes;
        public float Health = -1f, AbilityCooldown, DashActive;
        public bool HitThisWave, HitThisRun, BossUp, Ended;
        public int UnhitKills;
        /// <summary>The kind of the boss that was up (the final wave picks its boss per run, so the wave alone can't tell).</summary>
        public ArenaBossKind? LastBossKind;
        /// <summary>Uses taken from the ability's extra charges (SECOND CHARGE / ABILITY OVERFLOW), which leave the base cooldown alone.</summary>
        public int AbilityExtraUses;
        public float SinceSave;
        public readonly HashSet<int> Rewritten = new();
        /// <summary>vr2: the run has been counted (runs), seconds not yet reported.</summary>
        public bool RunCounted;
        public float Seconds;
    }

    public struct ArenaChallengeWatchComponent
    {
        public ArenaChallengeWatch Watch;
        public ArenaChallengeWatchComponent(ArenaChallengeWatch watch) { Watch = watch; }
    }

    /// <summary>The "CHALLENGE COMPLETE" toast: challenge ids waiting to show, and how long the current one has been up.</summary>
    public sealed class ArenaChallengeToastQueue
    {
        public readonly Queue<string> Pending = new();
        public string Current;
        public float Time;
    }

    public struct ArenaChallengeToastComponent
    {
        public ArenaChallengeToastQueue Queue;
        public ArenaChallengeToastComponent(ArenaChallengeToastQueue queue) { Queue = queue; }
    }
}
