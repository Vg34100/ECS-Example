using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.Audio;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// vr2 Arcade SECTORS (data: ArenaSectors). Every 10 waves: banner, the new walls as outlines for a moment (waves wait),
    /// then solid walls and the sector's hazard (lasers, darkness, strikes, sweeping beams). Walls and hazards lower while a
    /// boss is up and rise again after it. Anything caught inside a rising wall is pushed out. ARCADE / DAILY / BLITZ only
    /// (not BOSS RUSH, Story, the sandbox or the tutorial). Runs right after ArenaRunSystem.
    /// </summary>
    public class ArenaSectorSystem
    {
        private readonly StatsSystem _stats;
        public ArenaSectorSystem(StatsSystem stats = null) { _stats = stats; }

        /// <summary>Sectors apply to this run.</summary>
        public static bool SectorsOn(World world) =>
            !ArenaStorySystem.IsInStoryRun(world) && !ArenaSandboxTools.IsActive(world)
            && ArenaModeRun.Current(world).Bosses != ArenaModeBosses.Rush
            && !ECS_Base.Mechanics.Tutorial.Systems.TutorialSequenceSystem.IsRunning(world);

        public static bool TryGetState(World world, out Entity run, out ArenaSectorStateComponent state)
        {
            foreach (var e in world.Query<ArenaRunComponent, ArenaSectorStateComponent>()) { run = e; state = world.GetComponent<ArenaSectorStateComponent>(e); return true; }
            run = null; state = default; return false;
        }

        /// <summary>A sector change is on screen: the run's waves wait (ArenaRunSystem).</summary>
        public static bool HoldsWaves(World world) => TryGetState(world, out _, out var s) && s.Phase == ArenaSectorPhase.Rising && s.Transition;

        /// <summary>The walls standing or about to stand (rising outlines included).</summary>
        public static Rectangle[] ActiveWalls(World world) =>
            TryGetState(world, out _, out var s) && s.Applied >= 0 && (s.Phase == ArenaSectorPhase.Up || s.Phase == ArenaSectorPhase.Rising)
                ? ArenaSectors.WallsFor(s.Applied) : Array.Empty<Rectangle>();

        /// <summary>True when <paramref name="point"/> is in (or within <paramref name="pad"/> of) a standing or rising wall.</summary>
        public static bool InsideWalls(World world, Vector2 point, float pad)
        {
            foreach (var w in ActiveWalls(world))
                if (point.X >= w.Left - pad && point.X <= w.Right + pad && point.Y >= w.Top - pad && point.Y <= w.Bottom + pad) return true;
            return false;
        }

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (!ArenaVoltageRun.TryGetRun(world, out var runEntity, out var run)) return;
            if (!world.TryGetComponent<ArenaSectorStateComponent>(runEntity, out var state)) state = new ArenaSectorStateComponent(-1);
            if (!SectorsOn(world) || run.IsGameOver)
            {
                if (state.Applied > 0 && !run.IsGameOver) { Clear(world, ref state); state.Applied = -1; world.AddComponent(runEntity, state); }
                return;
            }

            int desired = ArenaSectors.IndexForWave(run.Wave);
            bool bossUp = ArenaBossSystem.HasBoss(world);
            if (desired != state.Applied && !bossUp)
            {
                Clear(world, ref state);
                state.Applied = desired;
                var definition = ArenaSectors.Definition(desired);
                bool builds = ArenaSectors.WallsFor(desired).Length > 0 || definition.Hazard != ArenaSectorHazard.None;
                if (desired > 0)
                {
                    ArenaAnnouncerSystem.Show(world, ArenaSectors.Label(desired), ArenaSectors.NameOf(desired), definition.Line, definition.Accent, ArenaSectors.TransitionSeconds + 1.2f);
                    VectorAudioService.PlayWarning();
                }
                if (builds) { state.Phase = ArenaSectorPhase.Rising; state.Timer = state.Duration = ArenaSectors.TransitionSeconds; state.Transition = desired > 0; }
                else state.Phase = ArenaSectorPhase.Open;
                Console.WriteLine($"[sector] {ArenaSectors.Label(desired)} {ArenaSectors.NameOf(desired)} at wave {run.Wave}");
            }

            if (bossUp && (state.Phase == ArenaSectorPhase.Up || state.Phase == ArenaSectorPhase.Rising))
            {
                Clear(world, ref state);
                state.Phase = ArenaSectorPhase.Lowered;
            }
            else if (!bossUp && state.Phase == ArenaSectorPhase.Lowered && state.Applied == desired)
            {
                state.Phase = ArenaSectorPhase.Rising; state.Timer = state.Duration = ArenaSectors.RaiseSeconds; state.Transition = false;
            }

            if (state.Phase == ArenaSectorPhase.Rising)
            {
                state.Timer -= deltaTime;
                if (state.Timer <= 0f) { Build(world, state.Applied); state.Phase = ArenaSectorPhase.Up; state.Transition = false; state.StrikeTimer = ArenaSectors.StrikeInterval; }
            }
            else if (state.Phase == ArenaSectorPhase.Up && ArenaSectors.Definition(state.Applied).Hazard == ArenaSectorHazard.Strikes)
            {
                state.StrikeTimer -= deltaTime;
                if (state.StrikeTimer <= 0f && CountEnemiesOrPending(world))
                {
                    state.StrikeTimer = ArenaSectors.StrikeInterval * ArenaSectors.CycleScale(state.Applied);
                    Strike(world);
                }
            }
            UpdateStrikes(world, deltaTime);
            world.AddComponent(runEntity, state);
        }

        private static bool CountEnemiesOrPending(World world) => ArenaRunSystem.CountEnemies(world) > 0;

        /// <summary>Raises sector <paramref name="index"/>: walls, push-out, hazards.</summary>
        internal static void Build(World world, int index)
        {
            var definition = ArenaSectors.Definition(index);
            var walls = ArenaSectors.WallsFor(index);
            Color fill = Color.Lerp(definition.Accent, Color.Black, .62f);
            foreach (var r in walls)
            {
                var wall = world.CreateEntity();
                world.AddComponent(wall, new ArenaSectorWallComponent(index));
                world.AddComponent(wall, new PositionComponent(r.X, r.Y));
                world.AddComponent(wall, new ColliderComponent(new Rectangle(0, 0, r.Width, r.Height), ColliderComponent.ColliderType.Static));
                world.AddComponent(wall, new ArenaVisualComponent(new Vector2(r.Width, r.Height), fill, definition.Accent, 2.5f, ArenaGlyphType.Square));
            }
            PushOutOfWalls(world, walls);
            foreach (var l in ArenaSectors.LasersFor(index))
            {
                var laser = world.CreateEntity();
                world.AddComponent(laser, new ArenaSectorHazardComponent());
                world.AddComponent(laser, new HazardLaserComponent(l.Start, l.End, ArenaSectors.HazardDamage, 4f, l.Sweep, l.Cycle, l.On, l.Warning, l.Phase));
            }
            if (definition.Hazard == ArenaSectorHazard.Darkness) SetDarkness(world, sector: true, on: true);
        }

        /// <summary>Moves the ship and enemies out of <paramref name="walls"/> (the walls just turned solid).</summary>
        internal static void PushOutOfWalls(World world, Rectangle[] walls)
        {
            if (walls.Length == 0) return;
            foreach (var e in world.Query<PositionComponent, ColliderComponent>().ToList())
            {
                var collider = world.GetComponent<ColliderComponent>(e);
                if (collider.Type == ColliderComponent.ColliderType.Static) continue;
                bool movable = world.HasComponent<PlayerComponent>(e) || world.HasComponent<ArenaEnemyComponent>(e);
                if (!movable || world.HasComponent<ArenaBossComponent>(e)) continue;
                var position = world.GetComponent<PositionComponent>(e);
                Vector2 half = new Vector2(collider.Bounds.Width, collider.Bounds.Height) / 2f;
                Vector2 center = position.Value + new Vector2(collider.Bounds.X, collider.Bounds.Y) + half;
                Vector2 moved = ArenaSectors.PushOut(walls, center, Math.Max(half.X, half.Y) + 2f);
                if (moved == center) continue;
                position.Value += moved - center;
                world.AddComponent(e, position);
            }
        }

        /// <summary>Removes the sector's walls, lasers, strikes and its darkness.</summary>
        internal static void Clear(World world, ref ArenaSectorStateComponent state)
        {
            foreach (var e in world.Query<ArenaSectorWallComponent>().ToList()) world.RemoveEntity(e);
            foreach (var e in world.Query<ArenaSectorHazardComponent>().ToList()) world.RemoveEntity(e);
            foreach (var e in world.Query<ArenaSectorStrikeComponent>().ToList()) world.RemoveEntity(e);
            SetDarkness(world, sector: true, on: false);
        }

        // ---------------- BOMBARD strikes ----------------
        private static void Strike(World world)
        {
            if (!TryGetPlayer(world, out var player, out var center)) return;
            Vector2 lead = world.TryGetComponent<VelocityComponent>(player, out var v) ? v.Value * ArenaSectors.StrikeLead : Vector2.Zero;
            var random = WorldRandom.Get(world);
            Vector2 at = center + lead + new Vector2((float)random.NextDouble() * 40f - 20f, (float)random.NextDouble() * 40f - 20f);
            var arena = ArenaSectors.Arena;
            at.X = MathHelper.Clamp(at.X, arena.Left + 30, arena.Right - 30);
            at.Y = MathHelper.Clamp(at.Y, arena.Top + 30, arena.Bottom - 30);
            var strike = world.CreateEntity();
            world.AddComponent(strike, new ArenaSectorStrikeComponent(at, ArenaSectors.StrikeWarning, ArenaSectors.StrikeRadius));
        }

        private void UpdateStrikes(World world, float deltaTime)
        {
            foreach (var e in world.Query<ArenaSectorStrikeComponent>().ToList())
            {
                var strike = world.GetComponent<ArenaSectorStrikeComponent>(e);
                strike.Remaining -= deltaTime;
                if (strike.Remaining > 0f) { world.AddComponent(e, strike); continue; }
                world.RemoveEntity(e);
                ArenaBossFactory_Burst(world, strike.Center, strike.Radius);
                if (!TryGetPlayer(world, out var player, out var center) || Vector2.Distance(center, strike.Center) > strike.Radius + 10f) continue;
                if (!world.TryGetComponent<StatsComponent>(player, out var stats) || stats.IsInvulnerable || stats.IsDead) continue;
                float dealt = _stats != null ? _stats.ApplyDamage(world, player, ArenaSectors.HazardDamage, e) : 0f;
                if (dealt <= 0f) continue;
                InvulnerabilitySystem.Grant(world, player, .9f);
                Vector2 away = center - strike.Center;
                ArenaImpactFeedback.PlayerHurt(world, player, away.LengthSquared() > .01f ? Vector2.Normalize(away) : Vector2.UnitY);
                VectorAudioService.PlayHit();
            }
        }

        private static void ArenaBossFactory_Burst(World world, Vector2 at, float radius) => ECS_Base.Mechanics.VectorArena.Bosses.ArenaBossFactory.SpawnTelegraph(world, at, radius, .22f);

        // ---------------- darkness (shared with the BLACKOUT event) ----------------
        /// <summary>Turns the arena's darkness on or off for one owner (the sector or the event); the ship carries a light while it is dark.</summary>
        public static void SetDarkness(World world, bool sector, bool on)
        {
            Entity holder = world.Query<ArenaDarknessOwnersComponent>().FirstOrDefault();
            if (holder == null)
            {
                if (!on) return;
                holder = world.CreateEntity();
                world.AddComponent(holder, new ArenaDarknessOwnersComponent());
                world.AddComponent(holder, new DarknessComponent(ArenaSectors.Darkness, ArenaSectors.DarknessViewerRadius, ArenaSectors.DarknessNearViewer, new Color(5, 3, 12)) { Enabled = false });
            }
            var owners = world.GetComponent<ArenaDarknessOwnersComponent>(holder);
            if (sector) owners.Sector = on; else owners.Event = on;
            bool dark = owners.Sector || owners.Event;
            var darkness = world.GetComponent<DarknessComponent>(holder);
            darkness.Enabled = dark;
            world.AddComponent(holder, darkness);
            if (TryGetPlayer(world, out var player, out _))
            {
                if (dark && !world.HasComponent<LightSourceComponent>(player))
                {
                    world.AddComponent(player, new LightSourceComponent(ArenaSectors.ShipLightRadius, 1f, .42f, isViewer: true));
                    owners.AddedShipLight = true;
                }
                else if (!dark && owners.AddedShipLight)
                {
                    world.RemoveComponent<LightSourceComponent>(player);
                    owners.AddedShipLight = false;
                }
            }
            world.AddComponent(holder, owners);
        }

        public static bool IsDark(World world) =>
            world.Query<ArenaDarknessOwnersComponent>().Any(e => { var o = world.GetComponent<ArenaDarknessOwnersComponent>(e); return o.Sector || o.Event; });

        internal static bool TryGetPlayer(World world, out Entity player, out Vector2 center)
        {
            foreach (var e in world.Query<PlayerComponent, PositionComponent>())
            {
                player = e;
                center = ArenaWorld.GetCenter(world, e, world.GetComponent<PositionComponent>(e).Value);
                return true;
            }
            player = null; center = Vector2.Zero; return false;
        }
    }
}
