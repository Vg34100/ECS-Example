using System;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Echoes.Components;
using ECS_Base.Mechanics.Echoes.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// ECHOES, Vector side (the ECHO ship's rule: EARNED echoes), plus the live-play gate and centring helpers the
    /// features and REWRITE share. The generic half is <see cref="EchoSystem"/>; the per-frame sync is
    /// <see cref="ArenaHookSystem"/>, the drawing ArenaHookPresentationSystem. Tuning: <see cref="ArenaHookTuning"/>.
    /// The cut prototypes (CLOSE THE SHAPE, ECHOES WAKE / CLASSIC, the loadout hook toggle) were removed 2026-12-12.
    /// </summary>
    public static class ArenaHooks
    {
        /// <summary>ECHOES: the ECHO ship's rule (EARNED), in the Arcade, the sandbox and Story alike.</summary>
        public static bool IsEchoesOn(World world) => ArenaShips.Is(world, ArenaShip.Echo);

        /// <summary>
        /// The generic spawner EARNED uses: no timer (a full <see cref="EchoChargeComponent"/> spawns it), shooting,
        /// loops until shattered.
        /// </summary>
        public static EchoSpawnerComponent EarnedSpawner() =>
            new EchoSpawnerComponent(0f, ArenaHookTuning.EarnedMaxEchoes, 0, ArenaHookTuning.EchoDamage) { ReplaySeconds = ArenaHookTuning.EarnedReplaySeconds };

        /// <summary>Echoes, features and REWRITE only run over live play (the same gate as the weapons).</summary>
        public static bool IsSuspended(World world) =>
            ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world) || ArenaRunSystem.IsGameOver(world);

        internal static Vector2 Center(World world, Entity entity)
        {
            var position = world.GetComponent<PositionComponent>(entity).Value;
            if (world.TryGetComponent<ArenaEchoComponent>(entity, out var echo)) return position + echo.HalfSize;
            return ArenaWorld.GetCenter(world, entity, position);
        }

        internal static Vector2 WorldToScreen(World world, Vector2 point)
        {
            foreach (var entity in world.Query<CameraComponent>())
            {
                var camera = world.GetComponent<CameraComponent>(entity);
                return (point - camera.Position) * camera.Zoom;
            }
            return point;
        }

        // ---------------- ECHOES ----------------

        /// <summary>The player's aim (recorded each step).</summary>
        public static Vector2 AimOf(World world, Entity entity) =>
            world.TryGetComponent<ArenaAimComponent>(entity, out var aim) && aim.HasAim ? aim.Direction : Vector2.Zero;

        /// <summary>A new echo: Vector's echo marker, centred like the ship it copies.</summary>
        public static void OnEchoSpawned(World world, Entity echo, Entity source)
        {
            Vector2 half = new Vector2(14f);
            if (world.TryGetComponent<ColliderComponent>(source, out var collider)) half = new Vector2(collider.Bounds.Width, collider.Bounds.Height) * .5f;
            world.AddComponent(echo, new ArenaEchoComponent(half));
            VectorAudioService.PlayRadioChirp();
        }

        /// <summary>
        /// EARNED, each frame: kills since last frame charge the meter (<see cref="EchoSystem.AddCharge"/>); a drop in the
        /// player's health shatters the echo and empties the meter. Returns true when a hit broke the chain.
        /// </summary>
        public static bool TrackEarned(World world, Entity player)
        {
            if (!world.HasComponent<EchoChargeComponent>(player)) { world.RemoveComponent<ArenaEchoWatchComponent>(player); return false; }
            int kills = 0;
            foreach (var run in world.Query<ArenaRunComponent>()) { kills = world.GetComponent<ArenaRunComponent>(run).Kills; break; }
            float health = world.TryGetComponent<StatsComponent>(player, out var stats) ? stats.Health : 0f;
            if (!world.TryGetComponent<ArenaEchoWatchComponent>(player, out var watch))
            {
                world.AddComponent(player, new ArenaEchoWatchComponent { LastKills = kills, LastHealth = health });
                return false;
            }
            bool shattered = false;
            if (health < watch.LastHealth - .001f)
            {
                var centers = world.Query<EchoPlaybackComponent>()
                    .Where(e => world.GetComponent<EchoPlaybackComponent>(e).SourceId == player.Id).Select(e => Center(world, e)).ToList();
                EchoSystem.Shatter(world, player);
                foreach (var center in centers)
                {
                    var shatter = world.CreateEntity();
                    world.AddComponent(shatter, new ArenaEchoShatterComponent { Center = center, Duration = ArenaHookTuning.EchoShatterSeconds });
                }
                if (centers.Count > 0) VectorAudioService.PlayUplinkPulse();
                shattered = true;
            }
            else if (kills > watch.LastKills) EchoSystem.AddCharge(world, player, kills - watch.LastKills);
            watch.LastKills = kills;
            watch.LastHealth = health;
            world.AddComponent(player, watch);
            return shattered;
        }

        /// <summary>
        /// An echo fires: the player's current weapons, through the same weapon code as the player
        /// (<see cref="ArenaWeaponSystem.FireWeapon"/>) at <paramref name="damageMultiplier"/> damage, silently, without
        /// the player's trigger upgrades (Last Shot, crit, homing... live on the player, not the echo).
        /// </summary>
        public static void FireEcho(World world, Entity echo, RecordedFrame frame, float damageMultiplier)
        {
            if (frame.Aim.LengthSquared() < .0001f) return;
            if (!ArenaWorld.TryGetPlayer(world, out var player, out _)) return;
            var loadout = world.TryGetComponent<ArenaLoadoutComponent>(player, out var equipped)
                ? equipped : new ArenaLoadoutComponent(ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.RayGun, ArenaLoadoutAbility.Bomb);
            var weapon = world.TryGetComponent<ArenaWeaponComponent>(player, out var w) ? w : new ArenaWeaponComponent();
            Vector2 center = Center(world, echo);
            if ((frame.FireMask & (1 << ArenaHookTuning.PrimarySlot)) != 0)
                ArenaWeaponSystem.FireWeapon(world, echo, center, frame.Aim, loadout.Primary, weapon, damageMultiplier, quiet: true);
            if ((frame.FireMask & (1 << ArenaHookTuning.SecondarySlot)) != 0)
                ArenaWeaponSystem.FireWeapon(world, echo, center, frame.Aim, loadout.Secondary, weapon, damageMultiplier, quiet: true);
        }
    }
}
