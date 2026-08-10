using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    public static class ArenaRules
    {
        public static int CalculateScore(int kills, float elapsedTime) => kills * 100 + (int)(elapsedTime * 8f);

        public static float GetSpawnInterval(float elapsedTime, float randomOffset)
        {
            float intensity = MathHelper.Clamp(elapsedTime / 180f, 0f, 1f);
            return MathHelper.Lerp(0.84f, 0.24f, intensity) + MathHelper.Clamp(randomOffset, 0f, 0.12f);
        }

        public static ArenaEnemyRole PickEnemyRole(float elapsedTime, float roll)
        {
            if (elapsedTime < 20f) return roll < .7f ? ArenaEnemyRole.Seeker : ArenaEnemyRole.Hunter;
            if (elapsedTime < 55f) return roll < .35f ? ArenaEnemyRole.Seeker : roll < .55f ? ArenaEnemyRole.Gunner : roll < .72f ? ArenaEnemyRole.Splitter : ArenaEnemyRole.Charger;
            if (elapsedTime < 110f) return roll < .16f ? ArenaEnemyRole.Turret : roll < .32f ? ArenaEnemyRole.Orbiter : roll < .48f ? ArenaEnemyRole.Bomber : roll < .64f ? ArenaEnemyRole.Shielder : roll < .82f ? ArenaEnemyRole.Gunner : ArenaEnemyRole.Tank;
            return roll < .10f ? ArenaEnemyRole.Sweeper : roll < .20f ? ArenaEnemyRole.Spikes : roll < .34f ? ArenaEnemyRole.Turret : roll < .49f ? ArenaEnemyRole.Orbiter : roll < .64f ? ArenaEnemyRole.Charger : roll < .79f ? ArenaEnemyRole.Splitter : ArenaEnemyRole.Tank;
        }

        public static void ApplyEnergy(ref ArenaEvolutionComponent evolution, ref ArenaWeaponComponent weapon, ArenaEnergyType type)
        {
            switch (type)
            {
                case ArenaEnergyType.Chaser:
                    if (++evolution.ChaserEnergy % 5 == 0) { evolution.ChaserLevel++; weapon.FireRateLevel++; }
                    break;
                case ArenaEnergyType.Shooter:
                    if (++evolution.ShooterEnergy % 5 == 0) { evolution.ShooterLevel++; weapon.SpreadLevel = 1; }
                    break;
                case ArenaEnergyType.Tank:
                    if (++evolution.TankEnergy % 4 == 0) { evolution.TankLevel++; weapon.PierceLevel++; }
                    break;
            }
        }
    }
}
