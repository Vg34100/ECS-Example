using System;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// XP needed for each Arcade level-up (vr2-upgrades, 2026-12-27). Until then it was <c>6 + 3 x level</c> all run, and a
    /// wave of <c>4 + 2 x wave</c> enemies drops about that much XP, so a run gained one level per wave forever (the user's
    /// wave-80 run reached level 76 and maxed every card). The early game is kept exactly (levels up to
    /// <see cref="SteepFrom"/>, about wave 15); after that a quadratic term makes each level cost more, so a wave-80 run
    /// ends around level 47 and maxing the whole pool does not happen in a normal run.
    /// </summary>
    public static class ArenaXpCurve
    {
        /// <summary>The old curve: <c>Base + PerLevel x level</c>.</summary>
        public const int Base = 6, PerLevel = 3;
        /// <summary>From this level on, <see cref="Steepness"/> x (level - SteepFrom)^2 is added.</summary>
        public const int SteepFrom = 15;
        public const float Steepness = .5f;

        /// <summary>Simulator only (<c>--classic-balance</c>, before/after reports): the pre-2026-12-27 curve and no endless
        /// scaling. Never set by the game.</summary>
        public static bool Classic;

        /// <summary>XP needed to go from <paramref name="level"/> (0-based, levels already gained) to the next one.</summary>
        public static int Required(int level)
        {
            level = Math.Max(0, level);
            if (Classic) return Base + PerLevel * level;
            int over = Math.Max(0, level - SteepFrom);
            return Base + PerLevel * level + (int)MathF.Round(Steepness * over * over);
        }

        /// <summary>XP needed to reach <paramref name="level"/> from a fresh run.</summary>
        public static int Total(int level)
        {
            int total = 0;
            for (int i = 0; i < level; i++) total += Required(i);
            return total;
        }

        /// <summary>The level a run has after gaining <paramref name="xp"/> XP in total.</summary>
        public static int LevelFor(int xp)
        {
            int level = 0;
            while (xp >= Required(level)) { xp -= Required(level); level++; }
            return level;
        }
    }
}
