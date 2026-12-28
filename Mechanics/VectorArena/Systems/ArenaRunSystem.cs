using ECS_Base.Mechanics.VectorArena.Codex;
using ECS_Base.Mechanics.Codex.Components;
using System;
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
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public class ArenaRunSystem
    {
        private readonly Rectangle _arena;

        public ArenaRunSystem(Rectangle arena)
        {
            _arena = arena;
        }

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (ArenaStorySystem.IsActive(world)) return;
            // The first-run tutorial spawns its own dummies; waves (and the run clock) wait for it.
            if (ECS_Base.Mechanics.Tutorial.Systems.TutorialSequenceSystem.IsRunning(world)) return;
            foreach (var debug in world.Query<ArenaDebugSandboxComponent>()) if (world.GetComponent<ArenaDebugSandboxComponent>(debug).Active) return;
            if (ArenaFinale.HoldsRun(world)) return; // vr2-finale: the final boss is down and the player has not chosen CASH OUT / LOOP yet
            ResolvePendingSpawns(world, _arena, deltaTime);
            // Spawning enemies adds entities, so snapshot the run state before mutating the World's live entity list.
            foreach (var entity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                if (run.IsGameOver)
                    continue;
                ArenaVoltageRun.EnsureTier(world, entity); // also gives the run its mode (ArenaModeRun.Ensure)
                int tier = ArenaVoltageRun.ActiveTier(world);
                var ladder = ArenaVoltage.Ladder;
                var mode = ArenaModeRun.Current(world);
                run.ElapsedTime += deltaTime;
                bool held = ArenaSectorSystem.HoldsWaves(world); // vr2: a sector change is on screen
                if (!held && run.SpawnRemaining <= 0 && CountEnemies(world) == 0)
                {
                    // BOSS RUSH: no waves of enemies, straight to the next boss wave (once this wave's boss has come and gone).
                    bool waitingForBoss = mode.Bosses == ArenaModeBosses.Rush && run.Wave >= 5 && run.BossSpawnedWave != run.Wave;
                    if (!waitingForBoss) run.Intermission -= deltaTime;
                    if (run.Intermission <= 0f && !waitingForBoss)
                    {
                        if (mode.Bosses == ArenaModeBosses.Rush)
                        {
                            run.Wave = run.Wave < 5 ? 5 : run.Wave + 5;
                            run.SpawnRemaining = 0;
                        }
                        else
                        {
                            run.Wave++;
                            run.SpawnRemaining = 4 + run.Wave * 2;
                            float waveSize = ladder.Resolve(tier, ArenaVoltageStats.WaveSize, 1f) * mode.WaveSize;
                            if (waveSize != 1f) run.SpawnRemaining = (int)MathF.Ceiling(run.SpawnRemaining * waveSize);
                            run.SpawnRemaining = ArenaFinale.AdjustWaveSize(world, run.Wave, run.SpawnRemaining); // final wave: the boss only; SWARM
                        }
                        run.SpawnTimer = 0f;
                        run.Intermission = 1.25f * ladder.Resolve(tier, ArenaVoltageStats.WaveBreak, 1f) * mode.WaveBreak;
                    }
                }
                else if (!held && run.SpawnRemaining > 0)
                {
                    run.SpawnTimer -= deltaTime;
                    if (run.SpawnTimer <= 0f)
                    {
                        // DAILY: roles come from the day's seeded wave stream; every other run rolls on the world's own random (fresh each run).
                        double roll = (ArenaModeRun.WaveRandom(world) ?? WorldRandom.Get(world)).NextDouble();
                        // vr2: unlock pacing swaps roles that have not joined yet; SWARM / BOUNTY pick their own.
                        var role = ArenaWaveExtras.BountyNext(world) ? ArenaWaveExtras.BountyRole(world)
                            : ArenaWaveExtras.PickRole(world, ArenaRules.PickEnemyRole(run.ElapsedTime + run.Wave * 8f, (float)roll), roll);
                        ScheduleEnemySpawn(world, _arena, role, FindPlayerPosition(world));
                        run.SpawnRemaining--;
                        run.SpawnTimer = MathHelper.Clamp(0.52f - run.Wave * 0.012f, 0.18f, 0.52f) * ladder.Resolve(tier, ArenaVoltageStats.SpawnInterval, 1f) * mode.SpawnInterval
                            * ArenaWaveExtras.SpawnIntervalScale(world);
                    }
                }
                if (mode.Scoring == ArenaModeScoring.BossTime)
                    run.Score = (int)(ArenaModeRun.TryGet(world, out _, out var modeState) ? modeState.BankedScore * ScoreMultiplier(world, tier) : 0f);
                else
                {
                    float styleBonus = (world.TryGetComponent<ArenaStyleChainComponent>(entity, out var chain) ? chain.BonusScore : 0f)
                        + ArenaWaveExtras.BonusScore(world, entity); // vr2 events, bounties, elites
                    run.Score = (int)(ArenaRules.CalculateScore(run.Kills, run.ElapsedTime, styleBonus) * ScoreMultiplier(world, tier));
                }
                world.AddComponent(entity, run);
            }
        }

        /// <summary>Score multiplier of the run: the SCORE RELAY module (not in fixed-loadout modes) times the VOLTAGE tier's.</summary>
        internal static float ScoreMultiplier(World world, int tier)
        {
            float scoreMultiplier = 1f;
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
                scoreMultiplier = ArenaMetaModules.Resolve(ArenaModeRun.EffectiveMeta(world, world.GetComponent<ArenaMetaProgressionComponent>(metaEntity)), ArenaMetaStats.ScoreMultiplier, 1f);
            return scoreMultiplier * ArenaVoltage.Ladder.ScoreMultiplier(tier) * ArenaRoundUpgrades.ScoreScale(world) // BOUNTY cards
                * ArenaFinale.ScoreMultiplier(world); // vr2-finale loop modifiers
        }

        public static bool IsGameOver(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
                return world.GetComponent<ArenaRunComponent>(entity).IsGameOver;
            return false;
        }

        private Vector2 FindPlayerPosition(World world)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
                return world.GetComponent<PositionComponent>(entity).Value;
            return new Vector2(_arena.Center.X, _arena.Center.Y);
        }

        internal static int CountEnemies(World world)
        {
            int count = 0;
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                // Spikes are persistent hazards. They may remain from a prior wave, but never hold
                // the director hostage; every combat enemy and boss continues to gate progression.
                if (enemy.Role != ArenaEnemyRole.Spikes && !world.GetComponent<StatsComponent>(entity).IsDead) count++;
            }
            foreach (var pending in world.Query<ArenaPendingSpawnComponent>())
                if (world.GetComponent<ArenaPendingSpawnComponent>(pending).Role != ArenaEnemyRole.Spikes) count++;
            return count;
        }

        private static void ResolvePendingSpawns(World world, Rectangle arena, float deltaTime)
        {
            var resolve = new List<Entity>();
            foreach (var entity in world.Query<ArenaPendingSpawnComponent>())
            {
                var pending = world.GetComponent<ArenaPendingSpawnComponent>(entity);
                pending.Remaining -= deltaTime;
                if (pending.Remaining <= 0f) resolve.Add(entity); else world.AddComponent(entity, pending);
            }
            foreach (var entity in resolve)
            {
                var pending = world.GetComponent<ArenaPendingSpawnComponent>(entity);
                if (pending.Role == ArenaEnemyRole.Sweeper) ArenaWaveExtras.OnWaveSpawn(world, SpawnSweeperPair(world, pending.Position, SweeperPartnerEnd(arena, pending.Position)), pending.Role);
                else ArenaWaveExtras.OnWaveSpawn(world, SpawnEnemyAt(world, pending.Role, pending.Position), pending.Role);
                world.RemoveEntity(entity);
            }
        }

        internal static Entity SpawnEnemy(World world, Rectangle arena, ArenaEnemyRole role, Vector2 playerPosition)
        {
            if (role == ArenaEnemyRole.Sweeper)
            {
                Entity first = null;
                foreach (Vector2 end in PickSweeperLanes(arena, playerPosition, CountSweeperEnds(world), WorldRandom.Get(world), SweeperEndPositions(world, arena)))
                {
                    var spawned = SpawnSweeperPair(world, end, SweeperPartnerEnd(arena, end));
                    first ??= spawned;
                }
                if (first != null) return first;
                role = ArenaEnemyRole.Turret; // lanes full: never stack more than MaxSweeperEnds
            }
            return SpawnEnemyAt(world, role, FindSafeSpawn(arena, playerPosition, WorldRandom.Get(world)));
        }

        private static void ScheduleEnemySpawn(World world, Rectangle arena, ArenaEnemyRole role, Vector2 playerPosition)
        {
            if (role == ArenaEnemyRole.Sweeper)
            {
                var lanes = PickSweeperLanes(arena, playerPosition, CountSweeperEnds(world), WorldRandom.Get(world), SweeperEndPositions(world, arena));
                foreach (Vector2 end in lanes)
                {
                    var pendingPair = world.CreateEntity();
                    world.AddComponent(pendingPair, new ArenaPendingSpawnComponent(ArenaEnemyRole.Sweeper, end));
                    world.AddComponent(pendingPair, new PositionComponent(end.X, end.Y));
                    foreach (Vector2 marker in new[] { end, SweeperPartnerEnd(arena, end) })
                    {
                        var endTelegraph = world.CreateEntity();
                        world.AddComponent(endTelegraph, new PositionComponent(marker.X, marker.Y));
                        world.AddComponent(endTelegraph, ArenaJuice.SpawnMarker(world, role, ArenaJuice.SpawnWarning(world, 1f)));
                    }
                }
                if (lanes.Count > 0) return;
                role = ArenaEnemyRole.Turret;
            }
            Vector2 spawn = FindSafeSpawn(arena, playerPosition, WorldRandom.Get(world),
                ArenaSectorSystem.ActiveWalls(world).Length > 0 ? p => ArenaSectorSystem.InsideWalls(world, p, 26f) : null);
            float warning = ArenaJuice.SpawnWarning(world, ArenaVoltageRun.Stat(world, ArenaVoltageStats.TelegraphScale, 1f));
            var pending = world.CreateEntity();
            world.AddComponent(pending, new ArenaPendingSpawnComponent(role, spawn, warning));
            world.AddComponent(pending, new PositionComponent(spawn.X, spawn.Y));

            // The feedback system owns and expires telegraph entities. Keep that visual entity
            // separate from the queued spawn so expiry cannot delete the pending enemy first.
            var telegraph = world.CreateEntity();
            world.AddComponent(telegraph, new PositionComponent(spawn.X, spawn.Y));
            world.AddComponent(telegraph, ArenaJuice.SpawnMarker(world, role, warning));
        }

        /// <summary>Seconds between a spawn marker appearing and the enemy arriving before round 1 (juice:classic footage);
        /// the live value is ArenaJuiceTuning.SpawnWarningSeconds (VOLTAGE SHORT FUSE scales both).</summary>
        internal const float ClassicSpawnWarning = .62f;

        internal static Vector2 FindSafeSpawn(Rectangle arena, Vector2 playerPosition, Random random, Func<Vector2, bool> blocked = null)
        {
            const float safeDistance = 160f;
            int marginX = Math.Min(62, arena.Width / 4);
            int marginY = Math.Min(62, arena.Height / 4);
            int minX = arena.Left + marginX;
            int maxX = arena.Right - marginX;
            int minY = arena.Top + marginY;
            int maxY = arena.Bottom - marginY;
            if (minX >= maxX) { minX = arena.Left; maxX = arena.Right; }
            if (minY >= maxY) { minY = arena.Top; maxY = arena.Bottom; }
            if (minX >= maxX) maxX = minX + 1;
            if (minY >= maxY) maxY = minY + 1;
            Vector2 spawn = Vector2.Zero;
            Vector2 fallback = Vector2.Zero;
            bool haveFallback = false;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                spawn = new Vector2(random.Next(minX, maxX), random.Next(minY, maxY));
                bool inWall = blocked != null && blocked(spawn);
                if (!inWall && !haveFallback) { fallback = spawn; haveFallback = true; }
                // vr2 sectors: never inside a wall (the old 20 tries are kept for the open arena, so its rolls are unchanged).
                if (inWall) continue;
                if (Vector2.DistanceSquared(spawn, playerPosition) >= safeDistance * safeDistance) break;
                if (blocked == null && attempt >= 19) break;
            }
            if (blocked != null && blocked(spawn) && haveFallback) spawn = fallback;
            return spawn;
        }

        // ---- Sweeper: stationary pairs on opposite edges joined by a constant beam ----
        internal const int MaxSweeperEnds = 4;
        private const float SweeperInset = 20f;

        /// <summary>Spawns both ends of a lane and links the beam. Returns the end that owns the beam.</summary>
        internal static Entity SpawnSweeperPair(World world, Vector2 a, Vector2 b)
        {
            var first = SpawnEnemyAt(world, ArenaEnemyRole.Sweeper, a);
            var second = SpawnEnemyAt(world, ArenaEnemyRole.Sweeper, b);
            ArenaEnemyRecipes.LinkSweeperPair(world, first, second);
            return first;
        }

        /// <summary>Lane starts sit on the top edge (vertical beam) or the left edge (horizontal beam); the partner mirrors across.</summary>
        internal static Vector2 SweeperPartnerEnd(Rectangle arena, Vector2 end) =>
            MathF.Abs(end.Y - (arena.Top + SweeperInset)) < 1f
                ? new Vector2(end.X, arena.Bottom - SweeperInset)
                : new Vector2(arena.Right - SweeperInset, end.Y);

        /// <summary>
        /// One vertical lane, one horizontal lane, or both (a cross), kept clear of the player's current row/column.
        /// Empty when there is no room left under <see cref="MaxSweeperEnds"/>.
        /// </summary>
        internal static List<Vector2> PickSweeperLanes(Rectangle arena, Vector2 playerPosition, int existingEnds, Random random = null, IReadOnlyList<Vector2> existingLaneEnds = null)
        {
            var lanes = new List<Vector2>();
            int freePairs = Math.Max(0, (MaxSweeperEnds - existingEnds) / 2);
            if (freePairs == 0) return lanes;
            random ??= Random.Shared;
            double roll = random.NextDouble();
            bool vertical = roll < .4 || (roll >= .8 && freePairs >= 2);
            bool horizontal = (roll >= .4 && roll < .8) || (roll >= .8 && freePairs >= 2);
            if (!vertical && !horizontal) vertical = true;
            // Existing lanes of the same direction are kept LaneSpacing apart, so two pairs never stack into one blurred double beam.
            var takenX = new List<float>(); var takenY = new List<float>();
            if (existingLaneEnds != null)
                foreach (Vector2 end in existingLaneEnds)
                {
                    if (MathF.Abs(end.Y - (arena.Top + SweeperInset)) < 1f || MathF.Abs(end.Y - (arena.Bottom - SweeperInset)) < 1f) takenX.Add(end.X);
                    else takenY.Add(end.Y);
                }
            if (vertical) lanes.Add(new Vector2(PickLaneCoordinate(arena.Left + 120, arena.Right - 120, playerPosition.X, 110f, random, takenX), arena.Top + SweeperInset));
            if (horizontal) lanes.Add(new Vector2(arena.Left + SweeperInset, PickLaneCoordinate(arena.Top + 90, arena.Bottom - 90, playerPosition.Y, 90f, random, takenY)));
            return lanes;
        }

        internal const float LaneSpacing = 80f;

        private static float PickLaneCoordinate(int min, int max, float avoid, float clearance, Random random, List<float> taken = null)
        {
            if (min >= max) return (min + max) * .5f;
            float value = min, best = min, bestScore = float.MinValue;
            for (int attempt = 0; attempt < 30; attempt++)
            {
                value = random.Next(min, max);
                bool clearOfPlayer = MathF.Abs(value - avoid) >= clearance;
                float gap = float.MaxValue;
                if (taken != null) foreach (float t in taken) gap = MathF.Min(gap, MathF.Abs(value - t));
                if (clearOfPlayer && gap >= LaneSpacing) return value;
                // Fallback: the candidate furthest from other lanes (player clearance second).
                float score = MathF.Min(gap, 1000f) + (clearOfPlayer ? 500f : 0f);
                if (score > bestScore) { bestScore = score; best = value; }
            }
            return best;
        }

        /// <summary>Positions of live and pending Sweeper ends (lane starts and partners), for lane spacing.</summary>
        private static List<Vector2> SweeperEndPositions(World world, Rectangle arena)
        {
            var ends = new List<Vector2>();
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent, PositionComponent>())
            {
                if (world.GetComponent<ArenaEnemyComponent>(entity).Role != ArenaEnemyRole.Sweeper || world.GetComponent<StatsComponent>(entity).IsDead) continue;
                Vector2 size = ArenaArchetypes.Enemy(ArenaEnemyRole.Sweeper).Size;
                ends.Add(world.GetComponent<PositionComponent>(entity).Value + size / 2f);
            }
            foreach (var pending in world.Query<ArenaPendingSpawnComponent>())
            {
                var p = world.GetComponent<ArenaPendingSpawnComponent>(pending);
                if (p.Role == ArenaEnemyRole.Sweeper) ends.Add(p.Position);
            }
            return ends;
        }

        private static int CountSweeperEnds(World world)
        {
            int ends = 0;
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent>())
                if (world.GetComponent<ArenaEnemyComponent>(entity).Role == ArenaEnemyRole.Sweeper && !world.GetComponent<StatsComponent>(entity).IsDead) ends++;
            foreach (var pending in world.Query<ArenaPendingSpawnComponent>())
                if (world.GetComponent<ArenaPendingSpawnComponent>(pending).Role == ArenaEnemyRole.Sweeper) ends += 2;
            return ends;
        }

        internal static Entity SpawnEnemyAt(World world, ArenaEnemyRole role, Vector2 spawn)
        {
            var definition = ArenaArchetypes.Enemy(role);
            float speedScale = ArenaVoltageRun.Stat(world, ArenaVoltageStats.EnemySpeed, 1f);
            if (speedScale != 1f)
                definition = new ArenaEnemyDefinition(definition.Size, definition.Color, definition.Speed * speedScale, definition.Health, definition.PreferredRange, definition.Glyph);
            var enemy = world.CreateEntity();
            Vector2 size = definition.Size;
            world.AddComponent(enemy, new PositionComponent(spawn.X - size.X / 2f, spawn.Y - size.Y / 2f));
            world.AddComponent(enemy, new VelocityComponent());
            world.AddComponent(enemy, new ColliderComponent(new Rectangle(0, 0, (int)size.X, (int)size.Y), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(enemy, new StatsComponent(definition.Health, 1f, 0f, 1f));
            world.AddComponent(enemy, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(enemy, new EnemyComponent());
            world.AddComponent(enemy, new FactionComponent(Faction.Enemy));
            world.AddComponent(enemy, new SeekTargetComponent(Faction.Player));
            world.AddComponent(enemy, new DeathDespawnComponent(1f));
            world.AddComponent(enemy, new ArenaEnemyComponent(role, definition.Speed, definition.PreferredRange));
            ArenaEnemyRecipes.AddBehaviour(world, enemy, role, definition);
            ArenaVoltageRun.ApplyToSpawnedEnemy(world, enemy, role);
            world.AddComponent(enemy, new CodexSubjectComponent(VectorCodexIds.Enemy(role)));
            world.AddComponent(enemy, new ArenaVisualComponent(size, definition.Color, Color.Black, 2f, definition.Glyph));
            AddVisualMotion(world, enemy, role);
            return enemy;
        }

        private static void AddVisualMotion(World world, Entity enemy, ArenaEnemyRole role)
        {
            var motion = role switch
            {
                ArenaEnemyRole.Chaser => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin, .75f),
                ArenaEnemyRole.Shooter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .065f, pulseFrequency: 2.0f),
                ArenaEnemyRole.Sprayer => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .055f, pulseFrequency: 2.45f),
                ArenaEnemyRole.Tank => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Wave, bankAngle: .14f, pulseFrequency: 1.25f),
                ArenaEnemyRole.Turret => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget),
                ArenaEnemyRole.Walls => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .045f, pulseFrequency: 1.2f),
                ArenaEnemyRole.Rayer => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .085f, pulseFrequency: 2.0f),
                ArenaEnemyRole.Hunter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .26f),
                ArenaEnemyRole.Seeker => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .18f),
                ArenaEnemyRole.Orbiter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin | ArenaVisualMotionMode.Wave, 1.1f, bankAngle: .12f, pulseFrequency: 3.4f),
                ArenaEnemyRole.Spikes => new ArenaVisualMotionComponent(ArenaVisualMotionMode.KnockbackSpin | ArenaVisualMotionMode.Pulse, spinRate: 5.2f, pulseAmount: .04f, pulseFrequency: 1.4f),
                ArenaEnemyRole.Charger => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ChargeAnticipation | ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .04f, pulseFrequency: 1.4f),
                ArenaEnemyRole.Bomber => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .07f, pulseFrequency: 2.6f),
                ArenaEnemyRole.Warder => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank | ArenaVisualMotionMode.Pulse, bankAngle: .14f, pulseAmount: .10f, pulseFrequency: 1.5f),
                ArenaEnemyRole.Shielder => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank | ArenaVisualMotionMode.Pulse, bankAngle: .16f, pulseAmount: .09f, pulseFrequency: 1.9f),
                ArenaEnemyRole.Splitter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .11f, pulseFrequency: 2.1f),
                ArenaEnemyRole.Sweeper => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .05f, pulseFrequency: 1.1f),
                _ => new ArenaVisualMotionComponent(ArenaVisualMotionMode.None)
            };
            if (motion.Mode != ArenaVisualMotionMode.None) world.AddComponent(enemy, motion);
        }
    }
}
