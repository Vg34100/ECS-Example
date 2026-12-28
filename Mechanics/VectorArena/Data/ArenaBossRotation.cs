using System;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// The Arcade boss rotation as data (vr2). One LOOP = <see cref="FinalWave"/> waves: a boss closes every 5th wave,
    /// the seven rotation bosses on waves 5-35 (Watcher, Divider, False Mind, King, Insect, ECHO, THE CHORUS), and the
    /// loop's last wave (<see cref="FinalWave"/>, 40) is reserved for the Arcade FINAL BOSS (user decision 2026-12-27:
    /// a finish line, then CASH OUT or LOOP). The final boss is built elsewhere: it plugs in through
    /// <see cref="RegisterFinal"/>; until then the final wave is a plain wave. Every boss after the first loop fights
    /// with its HARD MODE pattern. Change the finish line here only (e.g. FinalWave = 50 with more rotation slots or a
    /// boss every 5 waves repeating): every rule (hard loop, waves, DAILY, music) reads it from this class.
    /// </summary>
    public static class ArenaBossRotation
    {
        public const int WavesPerBoss = 5;
        /// <summary>The loop's finish line: the final boss's wave (also the loop length).</summary>
        public const int FinalWave = 40;
        public static readonly ArenaBossKind[] Rotation = { ArenaBossKind.Eye, ArenaBossKind.Worm, ArenaBossKind.Brain, ArenaBossKind.King, ArenaBossKind.Insect, ArenaBossKind.Echo, ArenaBossKind.Chorus };

        /// <summary>The Arcade final boss (null = none registered: the final wave has no boss). Set by the finale code.</summary>
        public static ArenaBossKind? FinalBoss { get; private set; } = ArenaBossKind.Architect; // vr2-finale: the final wave's slot; ArenaFinale.PickFinal picks the run's real final boss (pool or secret)

        /// <summary>Hook for the finale: the boss <paramref name="kind"/> closes every loop on <see cref="FinalWave"/>
        /// (ArenaBossSystem.SpawnBoss must know how to spawn it). Null unregisters.</summary>
        public static void RegisterFinal(ArenaBossKind? kind) => FinalBoss = kind;

        public static int LoopWaves => FinalWave;
        /// <summary>The wave in its loop, 1..<see cref="FinalWave"/>.</summary>
        public static int WaveInLoop(int wave) => (Math.Max(1, wave) - 1) % FinalWave + 1;
        /// <summary>0-based slot of a boss wave in its loop (0 = wave 5); -1 when the wave is not a 5th wave. Slots past the
        /// rotation (the final wave, or waves 40/45 if FinalWave becomes 50) are not rotation bosses.</summary>
        public static int Slot(int wave) => WaveInLoop(wave) % WavesPerBoss == 0 ? WaveInLoop(wave) / WavesPerBoss - 1 : -1;
        public static bool IsFinalWave(int wave) => wave >= FinalWave && WaveInLoop(wave) == FinalWave;

        /// <summary>Does this wave end with a boss? Every 5th wave, except a final wave with no final boss registered.</summary>
        public static bool HasBoss(int wave) => wave >= WavesPerBoss && Slot(wave) >= 0
            && (IsFinalWave(wave) ? FinalBoss.HasValue : Slot(wave) < Rotation.Length);

        /// <summary>The boss of a boss wave (any other wave answers with the boss of the next boss wave).</summary>
        public static ArenaBossKind ForWave(int wave)
        {
            int w = WaveInLoop(Math.Max(WavesPerBoss, wave));
            int slot = Math.Min(w / WavesPerBoss, FinalWave / WavesPerBoss) - 1;
            if (w % WavesPerBoss != 0) slot = Math.Min(slot + 1, FinalWave / WavesPerBoss - 1);
            if (slot >= Rotation.Length) return FinalBoss ?? Rotation[^1];
            return Rotation[Math.Max(0, slot)];
        }

        /// <summary>0 for waves 1-40 (the first loop), then 1, 2...</summary>
        public static int LoopForWave(int wave) => (Math.Max(1, wave) - 1) / FinalWave;

        /// <summary>The last boss wave of a loop: the final wave when a final boss is registered, else the last rotation slot.</summary>
        public static int LastBossWave(int loop = 0) => loop * FinalWave + (FinalBoss.HasValue ? FinalWave : Rotation.Length * WavesPerBoss);

        public static bool InRotation(ArenaBossKind kind) => Array.IndexOf(Rotation, kind) >= 0 || FinalBoss == kind;

        /// <summary>The wave that schedules <paramref name="kind"/> in loop <paramref name="loop"/> (-1 when it is not in the rotation).</summary>
        public static int WaveFor(ArenaBossKind kind, int loop)
        {
            int index = Array.IndexOf(Rotation, kind);
            int inLoop = index >= 0 ? (index + 1) * WavesPerBoss : FinalBoss == kind ? FinalWave : -1;
            return inLoop < 0 ? -1 : Math.Max(0, loop) * FinalWave + inLoop;
        }
    }
}
