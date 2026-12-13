using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Echoes.Components;
using ECS_Base.Mechanics.Echoes.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.TrailLoop.Components;
using ECS_Base.Mechanics.TrailLoop.Data;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// PROTOTYPE hooks, Vector side: which are on, what a closed shape does, how an echo fires. The generic halves are
    /// <see cref="TrailLoop.Systems.TrailLoopSystem"/> and <see cref="EchoSystem"/>; the per-frame sync is
    /// <see cref="ArenaHookSystem"/>, the drawing ArenaHookPresentationSystem. Tuning: <see cref="ArenaHookTuning"/>.
    /// </summary>
    public static class ArenaHooks
    {
        /// <summary>Arcade loadout choice for this session (not saved): 0 off, 1 shape, 2 echoes, 3 both, 4 rewrite. Copied into
        /// each new world by the config; gameplay reads the world's <see cref="ArenaHooksComponent"/> only.</summary>
        public static int SessionArcadeChoice;
        public static readonly string[] ChoiceNames = { "OFF", "CLOSE THE SHAPE", "ECHOES", "BOTH", "REWRITE" };
        /// <summary>The REWRITE entry of <see cref="ChoiceNames"/> (REWRITE runs alone on the loadout cycle).</summary>
        public const int RewriteChoice = 4;

        public static ArenaHooksComponent FromChoice(int choice) => choice == RewriteChoice
            ? new ArenaHooksComponent { ArcadeRewrite = true }
            : new ArenaHooksComponent { ArcadeShape = (choice & 1) != 0, ArcadeEchoes = (choice & 2) != 0 };
        public static int Choice(ArenaHooksComponent hooks) => hooks.ArcadeRewrite ? RewriteChoice : (hooks.ArcadeShape ? 1 : 0) | (hooks.ArcadeEchoes ? 2 : 0);

        /// <summary>The Arcade loadout's hint chip: "H  PROTOTYPE: ECHOES" (Y on a controller).</summary>
        public static UIKeyHint LoadoutHint(World world)
        {
            int choice = TryGet(world, out _, out var hooks) ? Choice(hooks) : 0;
            return UI.Systems.UIKeyHints.Key("H", "Y", "PROTOTYPE: " + ChoiceNames[choice]);
        }

        internal static bool TryGet(World world, out Entity entity, out ArenaHooksComponent hooks)
        {
            foreach (var candidate in world.Query<ArenaHooksComponent>())
            {
                entity = candidate;
                hooks = world.GetComponent<ArenaHooksComponent>(candidate);
                return true;
            }
            entity = null;
            hooks = default;
            return false;
        }

        /// <summary>Changes the hook state (creates the holder entity when the world has none).</summary>
        public static void Set(World world, Func<ArenaHooksComponent, ArenaHooksComponent> change)
        {
            if (!TryGet(world, out var entity, out var hooks)) entity = world.CreateEntity();
            world.AddComponent(entity, change(hooks));
        }

        public static bool IsShapeOn(World world)
        {
            if (!TryGet(world, out _, out var hooks) || ArenaStorySystem.IsInStoryRun(world)) return false;
            return ArenaSandboxTools.IsActive(world) ? hooks.SandboxShape : hooks.ArcadeShape;
        }

        /// <summary>ECHOES: the switch (never in Story) or the ECHO ship's rule (EARNED).</summary>
        public static bool IsEchoesOn(World world) => IsEchoesSwitchOn(world) || ArenaShips.Is(world, ArenaShip.Echo);

        private static bool IsEchoesSwitchOn(World world)
        {
            if (!TryGet(world, out _, out var hooks) || ArenaStorySystem.IsInStoryRun(world)) return false;
            return ArenaSandboxTools.IsActive(world) ? hooks.SandboxEchoes : hooks.ArcadeEchoes;
        }

        public static float EchoInterval(World world)
        {
            if (!TryGet(world, out _, out var hooks)) return ArenaHookTuning.DefaultEchoInterval;
            if (hooks.EchoIntervalOverride > 0f) return hooks.EchoIntervalOverride;
            if (ArenaSandboxTools.IsActive(world))
                return ArenaHookTuning.EchoIntervals[Math.Clamp(hooks.SandboxEchoIntervalIndex, 0, ArenaHookTuning.EchoIntervals.Length - 1)];
            return ArenaHookTuning.DefaultEchoInterval;
        }

        /// <summary>The ECHOES variant in this world (EARNED when none was chosen).</summary>
        /// <remarks>The ECHO ship flies EARNED unless the ECHOES switch is on too (then the switch's mode: the two never stack).</remarks>
        public static ArenaEchoMode EchoMode(World world)
        {
            if (!IsEchoesSwitchOn(world) && ArenaShips.Is(world, ArenaShip.Echo)) return ArenaEchoMode.Earned;
            return TryGet(world, out _, out var hooks) ? hooks.EchoMode : ArenaEchoMode.Earned;
        }

        /// <summary>
        /// The generic spawner each variant uses. WAKE: timed, silent, one replay. EARNED: no timer (a full
        /// <see cref="EchoChargeComponent"/> spawns it), shooting, loops until shattered. CLASSIC: the original.
        /// </summary>
        public static EchoSpawnerComponent EchoSpawnerFor(ArenaEchoMode mode, float classicInterval) => mode switch
        {
            ArenaEchoMode.Wake => new EchoSpawnerComponent(ArenaHookTuning.WakeInterval, ArenaHookTuning.WakeMaxEchoes, 1, 0f)
            { ReplaySeconds = ArenaHookTuning.WakeReplaySeconds, Silent = true },
            ArenaEchoMode.Earned => new EchoSpawnerComponent(0f, ArenaHookTuning.EarnedMaxEchoes, 0, ArenaHookTuning.EchoDamage)
            { ReplaySeconds = ArenaHookTuning.EarnedReplaySeconds },
            _ => new EchoSpawnerComponent(classicInterval, ArenaHookTuning.MaxEchoes, ArenaHookTuning.EchoLoops, ArenaHookTuning.EchoDamage)
        };

        /// <summary>Hooks only run over live play (the same gate as the weapons).</summary>
        public static bool IsSuspended(World world) =>
            ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world) || ArenaRunSystem.IsGameOver(world);

        internal static Vector2 Center(World world, Entity entity)
        {
            var position = world.GetComponent<PositionComponent>(entity).Value;
            if (world.TryGetComponent<ArenaEchoComponent>(entity, out var echo)) return position + echo.HalfSize;
            return ArenaWorld.GetCenter(world, entity, position);
        }

        // ---------------- CLOSE THE SHAPE ----------------

        /// <summary>What a loop can enclose: living enemies and bosses, and enemy shots.</summary>
        public static IEnumerable<Entity> ShapeCandidates(World world)
        {
            foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(enemy, out var stats) && stats.IsDead) continue;
                yield return enemy;
            }
            foreach (var shot in world.Query<ArenaProjectileComponent, PositionComponent>())
                if (!world.GetComponent<ArenaProjectileComponent>(shot).IsPlayerOwned) yield return shot;
        }

        /// <summary>Taking damage breaks the trail: no drawing a loop through the crowd while being hit.</summary>
        public static bool ShouldBreakTrail(World world, Entity player) => world.HasComponent<ArenaHurtFeedbackComponent>(player);

        /// <summary>Result of one closed shape (returned for tests).</summary>
        public struct ShapeResult
        {
            public int Kills, Bosses, ShotsErased, Multiplier, BonusScore;
        }

        /// <summary>
        /// A closed shape: enemies inside are destroyed (kill credit through ArenaDeathSystem, which runs later this frame),
        /// bosses take <see cref="ArenaHookTuning.BossDamageFraction"/> of their max health, enemy shots inside vanish.
        /// Bonus score goes into the style chain; feedback is a flash, a hit-stop, a shake and a "x3 SHAPE" popup.
        /// </summary>
        public static ShapeResult OnLoopClosed(World world, TrailLoopClosed loop, StatsSystem statsSystem)
        {
            var result = new ShapeResult();
            foreach (var entity in loop.Contained)
            {
                if (!world.GetEntities().Contains(entity)) continue;
                if (world.TryGetComponent<ArenaProjectileComponent>(entity, out var shot))
                {
                    if (!shot.IsPlayerOwned) { world.RemoveEntity(entity); result.ShotsErased++; }
                    continue;
                }
                if (!world.TryGetComponent<StatsComponent>(entity, out var stats) || stats.IsDead) continue;
                if (world.HasComponent<ArenaBossComponent>(entity))
                {
                    float damage = Math.Max(ArenaHookTuning.BossDamageMin, stats.MaxHealth * ArenaHookTuning.BossDamageFraction);
                    if (statsSystem != null) statsSystem.ApplyDamage(world, entity, damage);
                    else { stats.TakeDamage(damage); world.AddComponent(entity, stats); }
                    result.Bosses++;
                    continue;
                }
                float lethal = stats.Health + stats.MaxHealth + 1f;
                if (statsSystem != null) statsSystem.ApplyDamage(world, entity, lethal);
                else { stats.TakeDamage(lethal); world.AddComponent(entity, stats); }
                if (world.GetComponent<StatsComponent>(entity).IsDead) result.Kills++;
            }
            result.Multiplier = ArenaHookTuning.Multiplier(result.Kills + result.Bosses, loop.Area);
            result.BonusScore = result.Kills * ArenaHookTuning.ScorePerEnemyStep * (result.Multiplier - 1) + result.Bosses * ArenaHookTuning.ScorePerBoss;
            if (result.BonusScore > 0)
                foreach (var entity in world.Query<ArenaStyleChainComponent>().ToList())
                {
                    var chain = world.GetComponent<ArenaStyleChainComponent>(entity);
                    chain.BonusScore += result.BonusScore;
                    world.AddComponent(entity, chain);
                    break;
                }

            var flash = world.CreateEntity();
            world.AddComponent(flash, new ArenaShapeFlashComponent { Polygon = loop.Polygon, Duration = ArenaHookTuning.FlashSeconds });
            bool scored = result.Kills + result.Bosses > 0;
            if (scored)
            {
                HitStop.Trigger(world, Math.Min(.12f, .05f + .012f * result.Kills), .2f);
                ArenaImpactFeedback.Shake(world, Math.Min(.7f, .3f + .06f * result.Kills));
                VectorAudioService.PlayUplinkComplete();
                string text = result.Multiplier > 1 ? $"x{result.Multiplier} SHAPE" : "SHAPE";
                SpawnPopup(world, TrailLoopGeometry.Centroid(loop.Polygon), text, ArenaHookTuning.ShapeColor);
            }
            else if (result.ShotsErased > 0) VectorAudioService.PlayUplinkPulse();
            return result;
        }

        private static void SpawnPopup(World world, Vector2 at, string text, Color color)
        {
            var popup = world.CreateEntity();
            world.AddComponent(popup, new ArenaShapePopupComponent { WorldPosition = at, Duration = ArenaHookTuning.PopupSeconds, Color = color });
            world.AddComponent(popup, new UITextComponent(null, text, WorldToScreen(world, at)) { Color = color, Scale = 1.3f, Alignment = TextAlignment.Center });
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
            if (world.TryGetComponent<EchoPlaybackComponent>(echo, out var playback) && playback.Silent)
                world.AddComponent(echo, EchoHullComponent.Create(ArenaHookTuning.WakeHullRadius, ArenaHookTuning.WakeDamage, ArenaHookTuning.WakeTickSeconds, half));
            VectorAudioService.PlayRadioChirp();
        }

        /// <summary>What a WAKE hull can touch: living enemies and bosses, and (if <see cref="ArenaHookTuning.WakeErasesShots"/>) enemy shots.</summary>
        public static IEnumerable<Entity> HullCandidates(World world)
        {
            foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(enemy, out var stats) && stats.IsDead) continue;
                yield return enemy;
            }
            if (!ArenaHookTuning.WakeErasesShots) yield break;
            foreach (var shot in world.Query<ArenaProjectileComponent, PositionComponent>())
                if (!world.GetComponent<ArenaProjectileComponent>(shot).IsPlayerOwned) yield return shot;
        }

        /// <summary>
        /// A WAKE hull touched something: enemy shots vanish, enemies take the hull damage (bosses
        /// <see cref="ArenaHookTuning.WakeBossDamageScale"/> of it). Kill credit goes through ArenaDeathSystem later this frame.
        /// </summary>
        public static void OnHullTouch(World world, Entity hull, Entity target, float damage, StatsSystem statsSystem)
        {
            if (world.TryGetComponent<ArenaProjectileComponent>(target, out var shot))
            {
                if (!shot.IsPlayerOwned) world.RemoveEntity(target);
            }
            else
            {
                if (!world.TryGetComponent<StatsComponent>(target, out var stats) || stats.IsDead) return;
                if (world.HasComponent<ArenaBossComponent>(target)) damage *= ArenaHookTuning.WakeBossDamageScale;
                if (statsSystem != null) statsSystem.ApplyDamage(world, target, damage, hull);
                else { stats.TakeDamage(damage); world.AddComponent(target, stats); }
            }
            if (world.TryGetComponent<ArenaEchoComponent>(hull, out var echo))
            {
                echo.HitFlash = 1f;
                world.AddComponent(hull, echo);
            }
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
