using System;

namespace ECS_Base.Mechanics.Difficulty.Data
{
    /// <summary>
    /// A multiplier that is exactly 1 up to <see cref="FlatUntil"/>, then compounds by <see cref="PerStep"/> for every step
    /// after it, times <see cref="PerLoop"/> for every loop (a loop is whatever the game repeats: a boss rotation, a lap).
    /// Capped at <see cref="Max"/>. Pure data: the game decides what a step and a loop are.
    /// </summary>
    public readonly struct EndlessCurve
    {
        public readonly int FlatUntil;
        public readonly float PerStep, PerLoop, Max;
        /// <summary>Loops before this one are free (loop 0 never multiplies).</summary>
        public readonly int LoopFrom;

        public EndlessCurve(int flatUntil, float perStep, float perLoop = 1f, int loopFrom = 1, float max = 1000f)
        { FlatUntil = flatUntil; PerStep = perStep; PerLoop = perLoop; LoopFrom = Math.Max(1, loopFrom); Max = max; }

        public float At(int step, int loop = 0)
        {
            if (step <= FlatUntil) return 1f;
            float value = MathF.Pow(PerStep, step - FlatUntil);
            int loops = Math.Max(0, loop - LoopFrom + 1);
            if (loops > 0) value *= MathF.Pow(PerLoop, loops);
            return Math.Clamp(value, 1f, Max);
        }
    }
}
