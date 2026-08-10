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
            if (elapsedTime < 18f) return ArenaEnemyRole.Chaser;
            if (elapsedTime < 48f) return roll < 0.73f ? ArenaEnemyRole.Chaser : ArenaEnemyRole.Shooter;
            return roll < 0.50f ? ArenaEnemyRole.Chaser : roll < 0.78f ? ArenaEnemyRole.Shooter : ArenaEnemyRole.Tank;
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
