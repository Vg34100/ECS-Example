using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Content-owned weapon recipes. ArenaWeaponSystem only consumes these values and emits reusable combat components.</summary>
    public readonly struct ArenaWeaponDefinition
    {
        public readonly string Name, Description;
        public readonly float Cooldown, Damage, Speed, Lifetime;
        public readonly int Projectiles, Pierces;
        public readonly float Spread;
        public readonly Color Color;
        public readonly bool IsRay;
        public ArenaWeaponDefinition(string name, string description, float cooldown, float damage, float speed, float lifetime, int projectiles, float spread, int pierces, Color color, bool isRay = false)
        { Name = name; Description = description; Cooldown = cooldown; Damage = damage; Speed = speed; Lifetime = lifetime; Projectiles = projectiles; Spread = spread; Pierces = pierces; Color = color; IsRay = isRay; }
    }

    public readonly struct ArenaAbilityDefinition
    {
        public readonly string Name, Description;
        public readonly float Cooldown;
        public ArenaAbilityDefinition(string name, string description, float cooldown) { Name = name; Description = description; Cooldown = cooldown; }
    }

    public static class ArenaLoadouts
    {
        public static ArenaWeaponDefinition Weapon(ArenaLoadoutWeapon weapon) => weapon switch
        {
            ArenaLoadoutWeapon.SingleShot => new("SINGLE SHOT", "Accurate rapid bolts.", .20f, 2f, 360f, 2.9f, 1, 0f, 0, Color.White),
            ArenaLoadoutWeapon.SpreadShot => new("SPREAD SHOT", "Three short-range rounds in a broad cone.", .60f, 1.25f, 275f, .82f, 3, .18f, 0, new Color(176, 239, 213)),
            ArenaLoadoutWeapon.RayGun => new("RAY GUN", "A high-damage piercing beam with a deliberate reload.", 1.15f, 6f, 0f, .18f, 1, 0f, 0, new Color(244, 219, 145), true),
            ArenaLoadoutWeapon.Piercer => new("PIERCER", "Slow, narrow shots that pass through several enemies.", .68f, 5f, 255f, 3.6f, 1, 0f, 3, new Color(146, 218, 246)),
            ArenaLoadoutWeapon.Pulse => new("PULSE", "An expanding close-range wave for crowded escapes.", .92f, 4f, 0f, .42f, 1, 0f, 0, new Color(205, 164, 245)),
            ArenaLoadoutWeapon.Ricochet => new("RICOCHET", "Hard bolts built to rebound around the arena.", .52f, 3f, 330f, 3.8f, 1, 0f, 2, new Color(255, 177, 98)),
            ArenaLoadoutWeapon.MineLayer => new("MINE LAYER", "Deploy slow armed charges into enemy paths.", .78f, 5f, 110f, 3.2f, 1, 0f, 0, new Color(255, 123, 140)),
            ArenaLoadoutWeapon.ArcGun => new("ARC GUN", "Three linked bolts cover a narrow forward arc.", .55f, 2.2f, 340f, 2.5f, 3, .13f, 1, new Color(113, 220, 246)),
            ArenaLoadoutWeapon.Lance => new("LANCE", "A long, narrow piercing beam with deliberate cadence.", 1.35f, 8f, 0f, .22f, 1, 0f, 0, new Color(245, 232, 175), true),
            ArenaLoadoutWeapon.Boomerang => new("BOOMERANG", "A heavy curved shot that returns through targets.", .82f, 4f, 285f, 2.6f, 1, 0f, 3, new Color(150, 239, 190)),
            ArenaLoadoutWeapon.OrbitShot => new("ORBIT SHOT", "A compact pair of close defensive orbiters.", .95f, 3f, 195f, 3.1f, 2, .28f, 2, new Color(198, 158, 246)),
            _ => Weapon(ArenaLoadoutWeapon.SingleShot)
        };

        public static ArenaAbilityDefinition Ability(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => new("BOMB", "Detonates a close-range area blast.", 8f),
            ArenaLoadoutAbility.Freeze => new("FREEZE", "Stops hostile movement and attacks briefly.", 11f),
            ArenaLoadoutAbility.Shield => new("SHIELD", "Blocks all damage for a short time.", 13f),
            ArenaLoadoutAbility.BlackHole => new("BLACK HOLE", "Pulls enemies into a temporary gravity well.", 12f),
            ArenaLoadoutAbility.Blink => new("BLINK", "Instantly relocates toward your aim direction.", 5f),
            ArenaLoadoutAbility.DashBurst => new("DASH BURST", "Dash through danger with brief invulnerability; the departure point detonates.", 7f),
            ArenaLoadoutAbility.PhaseDash => new("PHASE DASH", "A long dash with extended invulnerability.", 9f),
            ArenaLoadoutAbility.Overdrive => new("OVERDRIVE", "Temporarily accelerates every weapon system.", 14f),
            ArenaLoadoutAbility.Repulse => new("REPULSE", "Forces nearby enemies away in a defensive shockwave.", 10f),
            ArenaLoadoutAbility.Decoy => new("DECOY", "Deploy a temporary false target that draws pressure.", 12f),
            ArenaLoadoutAbility.TimeSlow => new("TIME SLOW", "Briefly slows hostile movement and attacks.", 15f),
            ArenaLoadoutAbility.Drone => new("DRONE", "Deploy an orbiting automatic defense drone.", 16f),
            ArenaLoadoutAbility.MissileBarrage => new("MISSILE BARRAGE", "Launch a short volley toward your aim.", 13f),
            _ => Ability(ArenaLoadoutAbility.Bomb)
        };
    }
}
