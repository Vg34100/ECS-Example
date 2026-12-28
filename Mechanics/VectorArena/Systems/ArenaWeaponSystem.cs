using System;
using ECS_Base.Mechanics.Input;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Combat.Data;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public class ArenaWeaponSystem
    {
        private InputSnapshot _previousInput;
        private GamePadState _previousGamePad;

        /// <summary>With the sandbox's NO COOLDOWNS on, the secondary still waits this long between shots (a Ray Gun
        /// every frame would flood the arena).</summary>
        internal const float NoCooldownSecondaryGap = .1f;

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world) || ArenaRunSystem.IsGameOver(world))
            {
                // Keep edge state current while a menu owns input, so a held button isn't a fresh press when it closes.
                _previousInput = InputSnapshot.Capture();
                _previousGamePad = InputDevices.GamePad();
                return;
            }
            var mouse = InputDevices.Mouse();
            var gamePad = InputDevices.GamePad();
            var keyboard = InputDevices.Keyboard();
            // Keyboard/mouse: rebindable actions (Settings > Controls). The controller layout is fixed.
            var bindings = VectorControls.Map;
            var input = new InputSnapshot(keyboard, mouse);
            // While the sandbox places enemies at the cursor, the click places instead of firing at them.
            bool primaryHeld = !ArenaSandboxTools.IsPlacing(world) && (bindings.IsDown(VectorControls.Fire, input) || (gamePad.IsConnected && gamePad.Triggers.Right > 0.20f));
            bool secondaryHeld = bindings.IsDown(VectorControls.Secondary, input) || (gamePad.IsConnected && gamePad.Triggers.Left > 0.20f);
            // Weapons are distinct commitments: holding both cannot become a free DPS stack.
            if (primaryHeld) secondaryHeld = false;
            bool abilityPressed = bindings.WasPressed(VectorControls.Ability, input, _previousInput) ||
                (gamePad.IsConnected && gamePad.Buttons.RightShoulder == ButtonState.Pressed && _previousGamePad.Buttons.RightShoulder == ButtonState.Released);
            Tick(world, deltaTime, primaryHeld, secondaryHeld, abilityPressed);
            _previousInput = input;
            _previousGamePad = gamePad;
        }

        /// <summary>Weapon, burst and ability logic for one step, given already-resolved trigger state (tests drive this directly).</summary>
        internal void Tick(World world, float deltaTime, bool primaryHeld, bool secondaryHeld, bool abilityPressed)
        {
            foreach (var entity in world.Query<ArenaWeaponComponent, ArenaAimComponent, PositionComponent>().ToList())
            {
                var weapon = world.GetComponent<ArenaWeaponComponent>(entity);
                var aim = world.GetComponent<ArenaAimComponent>(entity);
                weapon.FireCooldown = Math.Max(0f, weapon.FireCooldown - deltaTime);
                weapon.SecondaryCooldown = Math.Max(0f, weapon.SecondaryCooldown - deltaTime);
                weapon.AbilityCooldown = Math.Max(0f, weapon.AbilityCooldown - deltaTime);
                // SECOND CHARGE / ABILITY OVERFLOW: extra ability uses beside the base cooldown (ArenaMetaPerks).
                bool hasCharges = world.TryGetComponent<AbilityChargesComponent>(entity, out var charges);
                if (hasCharges)
                {
                    bool hadBonus = charges.Bank.Bonus;
                    charges.Bank.Tick(deltaTime, weapon.AbilityCooldown <= 0f);
                    if (!hadBonus && charges.Bank.Bonus) Console.WriteLine("[vector-meta] overflow bonus charge ready");
                }
                var loadout = world.TryGetComponent<ArenaLoadoutComponent>(entity, out var equipped)
                    ? equipped
                    : new ArenaLoadoutComponent(ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.RayGun, ArenaLoadoutAbility.Bomb);
                ArenaShotUpgrades.Tick(world, entity, deltaTime);
                ArenaRoundUpgrades.Tick(world, entity, deltaTime); // SURGE
                // A Burst Shot trigger pull finishes its burst even if the trigger is released mid-burst.
                var shotState = ArenaShotUpgrades.State(world, entity);
                bool primaryBursting = loadout.Primary == ArenaLoadoutWeapon.BurstShot && shotState.PrimaryBurstRemaining > 0;
                bool secondaryBursting = loadout.Secondary == ArenaLoadoutWeapon.BurstShot && shotState.SecondaryBurstRemaining > 0;
                if ((primaryHeld || primaryBursting) && aim.HasAim && weapon.FireCooldown <= 0f)
                {
                    var center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    float cooldown = FireWeapon(world, entity, center, aim.Direction, loadout.Primary, weapon);
                    Codex.VectorCodex.WeaponFired(loadout.Primary);
                    ECS_Base.Mechanics.Echoes.Systems.EchoSystem.MarkFire(world, entity, ArenaHookTuning.PrimarySlot); // ECHOES prototype (no-op unless recording)
                    if (loadout.Primary == ArenaLoadoutWeapon.BurstShot)
                    {
                        shotState = ArenaShotUpgrades.State(world, entity);
                        cooldown = ArenaShotUpgrades.AdvanceBurst(ref shotState.PrimaryBurstRemaining, cooldown);
                        world.AddComponent(entity, shotState);
                    }
                    weapon.FireCooldown = cooldown * (world.TryGetComponent<TimedCombatModifierComponent>(entity, out var modifier) ? modifier.FireRateMultiplier : 1f)
                        * (loadout.Primary == ArenaLoadoutWeapon.RayGun ? weapon.RayCooldownScale : 1f) * ArenaRoundUpgrades.PrimaryCooldownScale(world, entity);
                }
                if ((secondaryHeld || secondaryBursting) && !primaryBursting && aim.HasAim && weapon.SecondaryCooldown <= 0f)
                {
                    var center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    float cooldown = FireWeapon(world, entity, center, aim.Direction, loadout.Secondary, weapon);
                    Codex.VectorCodex.WeaponFired(loadout.Secondary);
                    ECS_Base.Mechanics.Echoes.Systems.EchoSystem.MarkFire(world, entity, ArenaHookTuning.SecondarySlot);
                    if (loadout.Secondary == ArenaLoadoutWeapon.BurstShot)
                    {
                        shotState = ArenaShotUpgrades.State(world, entity);
                        cooldown = ArenaShotUpgrades.AdvanceBurst(ref shotState.SecondaryBurstRemaining, cooldown);
                        world.AddComponent(entity, shotState);
                    }
                    weapon.SecondaryCooldown = CooldownOverride.Apply(world, cooldown * (world.TryGetComponent<TimedCombatModifierComponent>(entity, out var modifier) ? modifier.FireRateMultiplier : 1f)
                        * (loadout.Secondary == ArenaLoadoutWeapon.RayGun ? weapon.RayCooldownScale : 1f) * ArenaRoundUpgrades.SecondaryCooldownScale(world, entity), NoCooldownSecondaryGap);
                }
                if (abilityPressed && (weapon.AbilityCooldown <= 0f || (hasCharges && charges.Bank.Ready(false) > 0)))
                {
                    var center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    var definition = ArenaLoadouts.Ability(loadout.Ability);
                    if (loadout.Ability == ArenaLoadoutAbility.Bomb)
                    {
                        SpawnBombCluster(world, center, weapon.AreaRadiusBonus);
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Freeze)
                    {
                        var freeze = world.CreateEntity();
                        world.AddComponent(freeze, new ArenaFreezeFieldComponent(entity.Id));
                        world.AddComponent(freeze, new PositionComponent(center.X, center.Y));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Shield)
                    {
                        world.AddComponent(entity, new TimedDamageModifierComponent(0f, ArenaAbilityTuning.ShieldSeconds));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.BlackHole)
                    {
                        var hole = world.CreateEntity();
                        world.AddComponent(hole, new PositionComponent(center.X + aim.Direction.X * 88f, center.Y + aim.Direction.Y * 88f));
                        world.AddComponent(hole, new ArenaBlackHoleComponent(ArenaAbilityTuning.BlackHoleSeconds, ArenaAbilityTuning.BlackHoleRadius, ArenaAbilityTuning.BlackHolePull));
                        world.AddComponent(hole, new VortexForceComponent(ArenaAbilityTuning.BlackHoleSeconds, ArenaAbilityTuning.BlackHoleRadius, ArenaAbilityTuning.BlackHolePull, Faction.Enemy));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Blink && world.TryGetComponent<PositionComponent>(entity, out var position))
                    {
                        // Keep Blink readable and safe: a shorter, eased-feeling relocation with a visible departure/arrival burst.
                        var departure = world.CreateEntity();
                        world.AddComponent(departure, new PositionComponent(center.X, center.Y));
                        world.AddComponent(departure, new AreaEffectVisualComponent());
                        position.Value += aim.Direction * ArenaAbilityTuning.BlinkDistance;
                        world.AddComponent(entity, position);
                        InvulnerabilitySystem.Grant(world, entity, ArenaAbilityTuning.BlinkInvulnerable);
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.DashBurst && world.TryGetComponent<ArenaDashComponent>(entity, out var dashBurst))
                    {
                        dashBurst.Direction = aim.Direction;
                        dashBurst.ActiveTime = .34f;
                        world.AddComponent(entity, dashBurst);
                        InvulnerabilitySystem.Grant(world, entity, ArenaAbilityTuning.DashBurstInvulnerable);
                        var burst = world.CreateEntity();
                        world.AddComponent(burst, new PositionComponent(center.X, center.Y));
                        world.AddComponent(burst, new AreaEffectVisualComponent());
                        world.AddComponent(burst, new AreaDamageComponent(ArenaAbilityTuning.DashBurstRadius, ArenaAbilityTuning.DashBurstDamage, Faction.Enemy, 0f, .18f));
                        ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Tag(world, burst, "DashBurst");
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.PhaseDash && world.TryGetComponent<ArenaDashComponent>(entity, out var phaseDash))
                    {
                        phaseDash.Direction = aim.Direction;
                        phaseDash.ActiveTime = .56f;
                        world.AddComponent(entity, phaseDash);
                        InvulnerabilitySystem.Grant(world, entity, ArenaAbilityTuning.PhaseDashInvulnerable);
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Overdrive)
                        world.AddComponent(entity, new TimedCombatModifierComponent(ArenaAbilityTuning.OverdriveSeconds, ArenaAbilityTuning.OverdriveCooldownScale));
                    else if (loadout.Ability == ArenaLoadoutAbility.Repulse)
                    {
                        var impulse = world.CreateEntity();
                        world.AddComponent(impulse, new PositionComponent(center.X, center.Y));
                        world.AddComponent(impulse, new AreaEffectVisualComponent());
                        world.AddComponent(impulse, new RadialImpulseComponent(ArenaAbilityTuning.RepulseRadius, ArenaAbilityTuning.RepulseStrength, 7f, Faction.Enemy));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Decoy)
                    {
                        var decoy = world.CreateEntity();
                        Vector2 decoyPosition = center + aim.Direction * 110f;
                        world.AddComponent(decoy, new PositionComponent(decoyPosition.X - 11f, decoyPosition.Y - 11f));
                        world.AddComponent(decoy, new ColliderComponent(new Rectangle(0, 0, 22, 22), ColliderComponent.ColliderType.Dynamic));
                        world.AddComponent(decoy, new FactionComponent(Faction.Player));
                        world.AddComponent(decoy, new TargetableComponent());
                        world.AddComponent(decoy, new ExpireAfterComponent(ArenaAbilityTuning.DecoySeconds));
                        world.AddComponent(decoy, new ArenaVisualComponent(new Vector2(22, 22), new Color(178, 121, 235), Color.Black, 2f, ArenaGlyphType.Diamond));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.TimeSlow)
                    {
                        var slowField = world.CreateEntity();
                        world.AddComponent(slowField, new PositionComponent(center.X, center.Y));
                        world.AddComponent(slowField, new ArenaTimeSlowFieldComponent());
                        foreach (var enemy in world.Query<ArenaEnemyComponent>()) world.AddComponent(enemy, new ActionLockComponent(ArenaAbilityTuning.TimeSlowLockSeconds));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.MissileBarrage)
                    {
                        for (int missile = -ArenaAbilityTuning.MissileSide; missile <= ArenaAbilityTuning.MissileSide; missile++)
                        {
                            var shot = ArenaWorld.SpawnProjectile(world, center, Rotate(aim.Direction, missile * .075f), true, new Color(255, 150, 105), 6f, 365f, 2, 3.6f);
                            if (shot != null) { world.AddComponent(shot, new ChainOnHitComponent(1, 86f, .45f, Faction.Enemy)); ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Tag(world, shot, "MissileBarrage"); }
                        }
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Drone)
                    {
                        var drone = world.CreateEntity(); world.AddComponent(drone, new PositionComponent(center.X, center.Y));
                        world.AddComponent(drone, new OwnerAutoFireComponent(entity.Id, ArenaAbilityTuning.DroneSeconds, ArenaAbilityTuning.DroneInterval, ArenaAbilityTuning.DroneRange, ArenaAbilityTuning.DroneDamage, 340f, Faction.Enemy, Faction.Player, new Vector2(34f, -30f)));
                        world.AddComponent(drone, new ArenaVisualComponent(new Vector2(15, 15), new Color(135, 218, 255), Color.Black, 2f, ArenaGlyphType.Diamond));
                    }
                    float recharge = CooldownOverride.Apply(world, definition.Cooldown * weapon.AbilityCooldownScale);
                    if (hasCharges)
                    {
                        bool bonus = charges.Bank.Bonus;
                        int usesBefore = charges.Bank.Uses;
                        ChargeBank.TryConsume(ref weapon.AbilityCooldown, ref charges.Bank, recharge);
                        if (charges.Bank.Uses != usesBefore)
                            Console.WriteLine($"[vector-meta] ability {(bonus && !charges.Bank.Bonus ? "overflow bonus" : "stored charge")} used");
                    }
                    else weapon.AbilityCooldown = recharge;
                    ArenaShotUpgrades.OnAbilityUsed(world, entity);
                    ArenaRoundUpgrades.OnAbilityUsed(world, entity);
                    Codex.VectorCodex.AbilityUsed(loadout.Ability);
                }
                world.AddComponent(entity, weapon);
                if (hasCharges) world.AddComponent(entity, charges);
            }
        }

        /// <summary>Share of ProjectileDamage that Pulse / Mine Layer blasts and Ray Gun / Lance beams add (shots use ProjectileDamageShare).</summary>
        internal const float AreaDamageShare = .35f, RayDamageShare = .45f;
        /// <summary>Pulse blast radius, Mine Layer blast radius, Ray Gun / Lance reach and width.</summary>
        internal const float PulseRadius = 104f, MineRadius = 58f, RayRange = 355f, LanceRange = 620f, RayThickness = 24f, LanceThickness = 8f;

        /// <summary>Upgrade/firmware damage (ArenaWeaponComponent.ProjectileDamage) adds this fraction to every shot.</summary>
        internal const float ProjectileDamageShare = .20f;
        /// <summary>Each fire-rate level takes this off the weapon's cooldown, down to <see cref="MinFireCooldown"/>.</summary>
        internal const float FireRateStep = .025f, MinFireCooldown = .075f;
        /// <summary>
        /// Slow weapons take this share of their own cooldown off per fire-rate level instead, when it is more than
        /// <see cref="FireRateStep"/> (balance pass 2026-12-27: the flat step was worth 2-4% DPS on LANCE, PULSE, RAY GUN...).
        /// Weapons at 0.42 s or faster (SINGLE SHOT, ARC GUN...) keep the flat step, so their numbers are unchanged.
        /// </summary>
        internal const float FireRateShare = .06f;

        /// <summary>Seconds one fire-rate level takes off this weapon's cooldown.</summary>
        internal static float FireRateStepFor(ArenaWeaponDefinition definition) => Math.Max(FireRateStep, definition.Cooldown * FireRateShare);
        /// <summary>The player's starting ProjectileDamage (Arcade); Story adds firmware on top.</summary>
        internal const float BaseProjectileDamage = 2f;

        /// <summary>Damage of one round (before trigger bonuses like crits or Last Shot).</summary>
        internal static float ShotDamage(ArenaWeaponDefinition definition, float projectileDamage) => definition.Damage + projectileDamage * ProjectileDamageShare;

        /// <summary>Seconds between trigger pulls at <paramref name="fireRateLevel"/>.</summary>
        internal static float FireCooldown(ArenaWeaponDefinition definition, int fireRateLevel) => Math.Max(MinFireCooldown, definition.Cooldown - fireRateLevel * FireRateStepFor(definition));

        private static Vector2 Rotate(Vector2 vector, float angle)
        {
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            return new Vector2(vector.X * cos - vector.Y * sin, vector.X * sin + vector.Y * cos);
        }

        private static void SpawnBombCluster(World world, Vector2 center, float radiusBonus)
        {
            // A fast, overlapping cluster reads as a violent local detonation rather than one expanding polygon.
            const int count = ArenaAbilityTuning.BombBlasts;
            for (int i = 0; i < count; i++)
            {
                float angle = i * MathF.Tau / count + .21f;
                float distance = i == 0 ? 0f : 34f + (i % 2) * 22f;
                Vector2 offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                var bomb = world.CreateEntity();
                world.AddComponent(bomb, new PositionComponent(center.X + offset.X, center.Y + offset.Y));
                world.AddComponent(bomb, new AreaEffectVisualComponent());
                world.AddComponent(bomb, new AreaDamageComponent(ArenaAbilityTuning.BombRadius + radiusBonus * .52f, i == 0 ? ArenaAbilityTuning.BombCoreDamage : ArenaAbilityTuning.BombOuterDamage, Faction.Enemy, i * .05f, .32f));
                ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Tag(world, bomb, "Bomb");
            }
            VectorAudioService.PlayExplosion();
        }

        /// <summary>
        /// Fires one trigger pull of <paramref name="weapon"/> from <paramref name="owner"/>. <paramref name="damageScale"/>
        /// scales every round (ECHOES fire at half damage through here); <paramref name="quiet"/> skips the laser sound.
        /// </summary>
        internal static float FireWeapon(World world, Entity owner, Vector2 center, Vector2 direction, ArenaLoadoutWeapon weapon, ArenaWeaponComponent upgrades,
            float damageScale = 1f, bool quiet = false)
        {
            if (!quiet)
            {
                VectorAudioService.PlayLaser();
                ArenaMusicSystem.NotifyPlayerShot(world);
            }
            var definition = ArenaLoadouts.Weapon(weapon);
            var discharge = ArenaShotUpgrades.BeginDischarge(world, owner);
            // PRISM: its own weapon damage is cut (shots through allies win it back, ArenaPrism).
            float bonus = discharge.DamageMultiplier * damageScale * ArenaPrism.DirectDamageScale(world, owner) * ArenaRoundUpgrades.DamageScale(world, owner);
            if (weapon == ArenaLoadoutWeapon.Pulse)
            {
                var pulse = world.CreateEntity();
                world.AddComponent(pulse, new PositionComponent(center.X, center.Y));
                world.AddComponent(pulse, new AreaEffectVisualComponent());
                world.AddComponent(pulse, new AreaDamageComponent(PulseRadius + upgrades.AreaRadiusBonus, (definition.Damage + upgrades.ProjectileDamage * AreaDamageShare) * bonus, Faction.Enemy, 0f, .42f));
                world.AddComponent(pulse, new ArenaPrismBlastComponent()); // PRISM: allies inside fan it out (no-op without lenses)
                ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Tag(world, pulse, weapon.ToString()); // run log: kills by weapon
            }
            else if (weapon == ArenaLoadoutWeapon.MineLayer)
            {
                var mine = world.CreateEntity();
                world.AddComponent(mine, new PositionComponent(center.X + direction.X * 38f, center.Y + direction.Y * 38f));
                world.AddComponent(mine, new TimedProximityChargeComponent(.45f, 4f, MineRadius + upgrades.AreaRadiusBonus * .35f, (definition.Damage + upgrades.ProjectileDamage * AreaDamageShare) * bonus, Faction.Enemy));
                world.AddComponent(mine, new ArenaVisualComponent(new Vector2(18, 18), definition.Color, Color.Black, 2f, ArenaGlyphType.Octagon));
                world.AddComponent(mine, new ArenaPrismBlastComponent()); // kept when it detonates (the blast lands on the mine)
                ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Tag(world, mine, weapon.ToString());
            }
            else if (definition.IsRay)
            {
                var ray = world.CreateEntity();
                world.AddComponent(ray, new PositionComponent(center.X, center.Y));
                float range = weapon == ArenaLoadoutWeapon.Lance ? LanceRange : RayRange;
                float thickness = weapon == ArenaLoadoutWeapon.Lance ? LanceThickness : RayThickness;
                float rayDamage = (definition.Damage + upgrades.ProjectileDamage * RayDamageShare) * bonus;
                world.AddComponent(ray, new ArenaRayComponent(direction, range, rayDamage, definition.Lifetime));
                world.AddComponent(ray, new LineDamageComponent(direction, range, thickness, rayDamage, Faction.Enemy));
                ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Tag(world, ray, weapon.ToString());
            }
            else
            {
                int projectileCount = definition.Projectiles + upgrades.SpreadLevel;
                int middle = (projectileCount - 1) / 2;
                float spread = definition.Spread > 0f ? definition.Spread : .11f;
                for (int i = 0; i < projectileCount; i++)
                {
                    Vector2 shotDirection = Rotate(direction, (i - middle) * spread);
                    var spawned = ArenaWorld.SpawnProjectile(world, center, shotDirection, true, definition.Color, ShotDamage(definition, upgrades.ProjectileDamage) * bonus, definition.Speed + upgrades.ProjectileSpeedBonus, definition.Pierces + upgrades.PierceLevel, definition.Lifetime);
                    if (spawned == null) continue;
                    ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Tag(world, spawned, weapon.ToString());
                    ArenaShotUpgrades.ApplyToProjectile(world, owner, spawned, weapon, discharge.Empowered);
                    if (weapon == ArenaLoadoutWeapon.Ricochet)
                    {
                        world.AddComponent(spawned, new BoundsBounceComponent(3));
                    }
                    if (weapon == ArenaLoadoutWeapon.Boomerang)
                    {
                        world.AddComponent(spawned, new ReturnToOwnerComponent(owner.Id));
                    }
                    if (weapon == ArenaLoadoutWeapon.OrbitShot)
                    {
                        world.AddComponent(spawned, new OrbitOwnerComponent(owner.Id, i == 0 ? 0f : MathF.PI));
                    }
                    if (weapon == ArenaLoadoutWeapon.ArcGun)
                        world.AddComponent(spawned, new ChainOnHitComponent(2, 112f, .62f, Faction.Enemy));
                }
                if (discharge.Crossfire)
                {
                    // Crossfire: one plain-trajectory round straight back, carrying the same modifiers.
                    var back = ArenaWorld.SpawnProjectile(world, center, -direction, true, definition.Color, ShotDamage(definition, upgrades.ProjectileDamage) * bonus, definition.Speed + upgrades.ProjectileSpeedBonus, definition.Pierces + upgrades.PierceLevel, definition.Lifetime);
                    ArenaShotUpgrades.ApplyToProjectile(world, owner, back, weapon, discharge.Empowered);
                    ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Tag(world, back, weapon.ToString());
                }
            }
            if (world.TryGetComponent<ArenaVisualComponent>(owner, out var visual)) { visual.RecoilTimer = .10f; world.AddComponent(owner, visual); }
            var flash = world.CreateEntity();
            world.AddComponent(flash, new PositionComponent(center.X + direction.X * 10f, center.Y + direction.Y * 10f));
            world.AddComponent(flash, new ArenaMuzzleFlashComponent(direction));
            return FireCooldown(definition, upgrades.FireRateLevel);
        }
    }
}
