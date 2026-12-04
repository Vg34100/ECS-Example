using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    public static class ArenaRules
    {
        public static int CalculateScore(int kills, float elapsedTime, float styleBonus = 0f) => kills * 100 + (int)(elapsedTime * 8f + styleBonus);

        public static ArenaEnemyRole PickEnemyRole(float elapsedTime, float roll)
        {
            if (elapsedTime < 20f) return roll < .7f ? ArenaEnemyRole.Seeker : ArenaEnemyRole.Hunter;
            if (elapsedTime < 55f) return roll < .35f ? ArenaEnemyRole.Seeker : roll < .55f ? ArenaEnemyRole.Sprayer : roll < .72f ? ArenaEnemyRole.Splitter : ArenaEnemyRole.Charger;
            if (elapsedTime < 110f) return roll < .14f ? ArenaEnemyRole.Turret : roll < .28f ? ArenaEnemyRole.Orbiter : roll < .42f ? ArenaEnemyRole.Bomber : roll < .56f ? ArenaEnemyRole.Shielder : roll < .72f ? ArenaEnemyRole.Hunter : roll < .88f ? ArenaEnemyRole.Sprayer : ArenaEnemyRole.Tank;
            // Sweeper lanes split the arena, so they only join late in a run (difficulty clock 150+, roughly wave 6 on).
            if (elapsedTime >= 150f && roll >= .95f) return ArenaEnemyRole.Sweeper;
            return roll < .10f ? ArenaEnemyRole.Rayer : roll < .20f ? ArenaEnemyRole.Walls : roll < .30f ? ArenaEnemyRole.Spikes : roll < .40f ? ArenaEnemyRole.Warder : roll < .54f ? ArenaEnemyRole.Turret : roll < .67f ? ArenaEnemyRole.Orbiter : roll < .79f ? ArenaEnemyRole.Charger : roll < .89f ? ArenaEnemyRole.Splitter : ArenaEnemyRole.Tank;
        }

    }
}
