using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// What the sandbox tools do (the menu is <see cref="ArenaDebugSystem"/>). Toggles live on
    /// <see cref="ArenaDebugSandboxComponent"/> and are applied every frame by <see cref="Apply"/>, so what the menu and HUD
    /// show is what the world does; ending the sandbox (Active = false) undoes all of them. The reusable parts are generic:
    /// <see cref="StatsComponent.InvulnerableOverride"/>, <see cref="CooldownOverride"/>, the AI suspend gate
    /// (<see cref="ArenaEnemyAi.IsSuspended"/>) and <see cref="BossPatternSystem.SkipToNextPhase"/>.
    /// </summary>
    public static class ArenaSandboxTools
    {
        /// <summary>SPAWN COUNT choices.</summary>
        public static readonly int[] SpawnCounts = { 1, 5, 10 };
        /// <summary>The Arcade arena the sandbox plays in.</summary>
        public static readonly Rectangle Arena = new Rectangle(0, 0, 960, 540);
        public const int MinWave = 0, MaxWave = 99;
        /// <summary>A batch placed at the cursor spreads on a ring this wide (one enemy sits on the point).</summary>
        public const float CursorSpread = 46f;
        /// <summary>A controller has no cursor: it places this far ahead of the ship along the aim.</summary>
        public const float PadPlaceDistance = 170f;
        public const float StatusSeconds = 2.4f;

        internal static bool TryGet(World world, out Entity entity, out ArenaDebugSandboxComponent sandbox)
        {
            foreach (var candidate in world.Query<ArenaDebugSandboxComponent>())
            {
                entity = candidate;
                sandbox = world.GetComponent<ArenaDebugSandboxComponent>(candidate);
                return true;
            }
            entity = null;
            sandbox = default;
            return false;
        }

        public static bool IsActive(World world) => TryGet(world, out _, out var sandbox) && sandbox.Active;
        /// <summary>FREEZE ENEMIES is on (read by the enemy AI gate).</summary>
        public static bool IsAiFrozen(World world) => TryGet(world, out _, out var sandbox) && sandbox.Active && sandbox.FreezeEnemies;
        /// <summary>Placing an enemy at the cursor (the menu is closed; a click places instead of firing).</summary>
        public static bool IsPlacing(World world) => TryGet(world, out _, out var sandbox) && sandbox.Active && sandbox.Placing && !sandbox.MenuOpen;

        /// <summary>In the sandbox, its HARD MODE toggle decides boss variants. False outside the sandbox.</summary>
        public static bool TryGetHardMode(World world, out bool hard)
        {
            hard = false;
            if (!TryGet(world, out _, out var sandbox) || !sandbox.Active) return false;
            hard = sandbox.HardMode;
            return true;
        }

        public static int SpawnCount(ArenaDebugSandboxComponent sandbox) => SpawnCounts[Math.Clamp(sandbox.SpawnCountIndex, 0, SpawnCounts.Length - 1)];

        /// <summary>Every tool back to its default (the sandbox starts or ends).</summary>
        public static void ResetTools(ref ArenaDebugSandboxComponent sandbox)
        {
            sandbox.Invincible = false; sandbox.NoCooldowns = false; sandbox.FreezeEnemies = false;
            sandbox.SpawnCountIndex = 0; sandbox.SpawnAtCursor = false; sandbox.HardMode = false;
            sandbox.Placing = false; sandbox.PlacingIndex = 0;
            sandbox.Status = null; sandbox.StatusTime = 0f;
        }

        /// <summary>Starting the sandbox: tools reset, HARD MODE starts from the saved Arcade setting (never written back).</summary>
        public static void Begin(World world, ref ArenaDebugSandboxComponent sandbox)
        {
            ResetTools(ref sandbox);
            sandbox.HardMode = ArenaHardMode.IsEnabled(world);
        }

        internal static void SetStatus(ref ArenaDebugSandboxComponent sandbox, string status)
        {
            sandbox.Status = status;
            sandbox.StatusTime = StatusSeconds;
        }

        /// <summary>
        /// Keeps the world in step with the toggles: the player's invulnerability override, the global no-cooldown
        /// modifier, and frozen enemies (velocity parked while frozen, given back after). Off outside the sandbox.
        /// </summary>
        public static void Apply(World world, ArenaDebugSandboxComponent sandbox)
        {
            bool on = sandbox.Active;
            foreach (var player in world.Query<PlayerComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(player);
                bool invincible = on && sandbox.Invincible;
                if (stats.InvulnerableOverride == invincible) continue;
                stats.InvulnerableOverride = invincible;
                world.AddComponent(player, stats);
            }
            if (on || CooldownOverride.IsActive(world)) CooldownOverride.Set(world, on && sandbox.NoCooldowns);
            if (on && sandbox.FreezeEnemies)
            {
                // The AI systems already skip (ArenaEnemyAi.IsSuspended); this stops the motion they left behind.
                foreach (var enemy in world.Query<EnemyComponent, VelocityComponent>().ToList())
                {
                    if (world.HasComponent<PlayerComponent>(enemy)) continue;
                    var velocity = world.GetComponent<VelocityComponent>(enemy);
                    if (!world.HasComponent<ArenaSandboxFrozenComponent>(enemy))
                        world.AddComponent(enemy, new ArenaSandboxFrozenComponent(velocity.Value));
                    if (velocity.Value == Vector2.Zero) continue;
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(enemy, velocity);
                }
            }
            else
            {
                foreach (var enemy in world.Query<ArenaSandboxFrozenComponent>().ToList())
                {
                    var parked = world.GetComponent<ArenaSandboxFrozenComponent>(enemy);
                    if (world.TryGetComponent<VelocityComponent>(enemy, out var velocity)) { velocity.Value = parked.Velocity; world.AddComponent(enemy, velocity); }
                    world.RemoveComponent<ArenaSandboxFrozenComponent>(enemy);
                }
            }
        }

        public static void RefillHealth(World world)
        {
            foreach (var player in world.Query<PlayerComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(player);
                if (stats.IsDead) continue;
                stats.Health = stats.MaxHealth;
                world.AddComponent(player, stats);
            }
        }

        /// <summary>Secondary, ability and dash ready right now (the primary has no recharge worth skipping).</summary>
        public static void RechargeAll(World world)
        {
            foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent>().ToList())
            {
                var weapon = world.GetComponent<ArenaWeaponComponent>(player);
                weapon.SecondaryCooldown = 0f; weapon.AbilityCooldown = 0f;
                world.AddComponent(player, weapon);
                if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.Cooldown = 0f; world.AddComponent(player, dash); }
            }
        }

        /// <summary>
        /// Removes every hostile without kill credit: enemies, bosses and their parts, queued spawns, enemy shots,
        /// boss telegraphs and hazards aimed at the player. Returns how many enemies and bosses went.
        /// </summary>
        public static int ClearHostiles(World world)
        {
            var remove = new HashSet<Entity>();
            int hostiles = 0;
            foreach (var entity in world.GetEntities().ToList())
            {
                if (world.HasComponent<PlayerComponent>(entity)) continue;
                bool body = world.HasComponent<ArenaEnemyComponent>(entity) || world.HasComponent<ArenaBossComponent>(entity) || world.HasComponent<EnemyComponent>(entity) ||
                            world.HasComponent<ArenaBrainCreeperComponent>(entity) || world.HasComponent<ArenaBrainGhostComponent>(entity);
                if (body)
                {
                    if (world.HasComponent<ArenaEnemyComponent>(entity) || world.HasComponent<ArenaBossComponent>(entity)) hostiles++;
                    remove.Add(entity);
                    continue;
                }
                bool other = world.HasComponent<ArenaPendingSpawnComponent>(entity) || world.HasComponent<ArenaSpawnTelegraphComponent>(entity) ||
                             world.HasComponent<ArenaBossTelegraphComponent>(entity) || world.HasComponent<ArenaDashTelegraphComponent>(entity) ||
                             world.HasComponent<BossActionRequestComponent>(entity) || world.HasComponent<ConfusionZoneComponent>(entity) ||
                             (world.TryGetComponent<ArenaProjectileComponent>(entity, out var shot) && !shot.IsPlayerOwned) ||
                             (world.TryGetComponent<ProjectileSpawnRequestComponent>(entity, out var request) && request.OwnerFaction == Faction.Enemy) ||
                             (world.TryGetComponent<TelegraphedLineHazardComponent>(entity, out var line) && line.TargetFaction == Faction.Player) ||
                             (world.TryGetComponent<ShockwaveRingComponent>(entity, out var ring) && ring.TargetFaction == Faction.Player);
                if (other) remove.Add(entity);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
            return hostiles;
        }

        /// <summary>
        /// Spawns spawn-grid entry <paramref name="index"/>: an enemy design <see cref="SpawnCount"/> times (at
        /// <paramref name="at"/> when given, else away from the player like a wave spawn), or one boss at its usual entrance
        /// (Hard Mode from the sandbox toggle). Returns the status line.
        /// </summary>
        public static string Spawn(World world, ArenaDebugSandboxComponent sandbox, int index, Vector2? at)
        {
            int roleCount = Enum.GetValues(typeof(ArenaEnemyRole)).Length;
            if (index >= roleCount)
            {
                var kind = (ArenaBossKind)(index - roleCount);
                ArenaBossSystem.Summon(world, Arena, kind, sandbox.HardMode);
                return $"{ArenaBossArchetypes.Boss(kind).Name}{(sandbox.HardMode ? " (HARD MODE)" : "")} INCOMING";
            }
            var role = (ArenaEnemyRole)index;
            int count = SpawnCount(sandbox);
            Vector2 player = ArenaWorld.TryGetPlayer(world, out _, out var p) ? p : Arena.Center.ToVector2();
            for (int i = 0; i < count; i++)
            {
                // Sweepers are lanes between two edges: they always pick their lanes.
                if (at == null || role == ArenaEnemyRole.Sweeper) ArenaRunSystem.SpawnEnemy(world, Arena, role, player);
                else
                {
                    Vector2 spot = SpreadSpot(at.Value, i, count);
                    ArenaRunSystem.SpawnEnemyAt(world, role, spot);
                    var telegraph = world.CreateEntity();
                    world.AddComponent(telegraph, new PositionComponent(spot.X, spot.Y));
                    world.AddComponent(telegraph, new ArenaSpawnTelegraphComponent(.45f, ArenaArchetypes.Enemy(role).Size.Length() * .55f));
                }
            }
            return $"SPAWNED {count} {role.ToString().ToUpperInvariant()}";
        }

        /// <summary>Where enemy <paramref name="i"/> of a batch placed at <paramref name="center"/> goes (inside the arena).</summary>
        internal static Vector2 SpreadSpot(Vector2 center, int i, int count)
        {
            Vector2 spot = center;
            if (i > 0)
            {
                int ring = (i - 1) / 6 + 1;
                float angle = (i - 1) % 6 * MathF.Tau / 6f + ring * .5f;
                spot += new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * CursorSpread * ring;
            }
            return ClampToArena(spot);
        }

        internal static Vector2 ClampToArena(Vector2 point) =>
            new Vector2(MathHelper.Clamp(point.X, Arena.Left + 24, Arena.Right - 24), MathHelper.Clamp(point.Y, Arena.Top + 24, Arena.Bottom - 24));

        /// <summary>The placement point: the mouse in world space, or (controller) a spot ahead of the ship along its aim.</summary>
        internal static Vector2 PlacementPoint(World world, Point mouse, bool controller)
        {
            if (controller && ArenaWorld.TryGetPlayer(world, out var player, out var self))
            {
                Vector2 aim = world.TryGetComponent<ArenaAimComponent>(player, out var a) && a.Direction.LengthSquared() > .001f ? Vector2.Normalize(a.Direction) : Vector2.UnitX;
                return ClampToArena(self + aim * PadPlaceDistance);
            }
            Vector2 point = mouse.ToVector2();
            foreach (var cameraEntity in world.Query<CameraComponent>())
            {
                var camera = world.GetComponent<CameraComponent>(cameraEntity);
                point = point / camera.Zoom + camera.Position;
                break;
            }
            return ClampToArena(point);
        }

        /// <summary>Moves every live boss with a phased pattern to its next phase. Returns the status line.</summary>
        public static string NextBossPhase(World world)
        {
            var bosses = world.Query<ArenaBossComponent>()
                .Where(e => !(world.TryGetComponent<StatsComponent>(e, out var stats) && stats.IsDead)).ToList();
            if (bosses.Count == 0) return "NO BOSS IN THE ARENA";
            var names = new List<string>();
            foreach (var boss in bosses)
            {
                if (!BossPatternSystem.SkipToNextPhase(world, boss)) continue;
                var runner = world.GetComponent<BossPatternRunnerComponent>(boss);
                string phase = runner.RequestedPhase >= 0 && runner.RequestedPhase < runner.Recipe.Phases.Length ? runner.Recipe.Phases[runner.RequestedPhase].Name : "";
                if (!string.IsNullOrEmpty(phase) && !names.Contains(phase)) names.Add(phase);
            }
            if (names.Count == 0) return "THIS BOSS HAS A SINGLE PHASE";
            return "NEXT PHASE: " + string.Join(", ", names);
        }

        /// <summary>Sets the wave counter (HUD, music, boss rotation). The current wave counts as having had its boss,
        /// so a multiple of five does not summon one by itself.</summary>
        public static int SetWave(World world, int wave)
        {
            wave = Math.Clamp(wave, MinWave, MaxWave);
            foreach (var entity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                run.Wave = wave;
                run.BossSpawnedWave = wave;
                run.SpawnRemaining = 0;
                world.AddComponent(entity, run);
            }
            return wave;
        }

        public static int CurrentWave(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>()) return world.GetComponent<ArenaRunComponent>(entity).Wave;
            return 0;
        }
    }
}
