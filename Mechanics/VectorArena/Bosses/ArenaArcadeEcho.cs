using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Codex.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Codex;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using ECS_Base.Mechanics.Audio;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Bosses
{
    /// <summary>The Arcade ECHO: has it called in its Seekers yet (at half health)?</summary>
    public struct ArenaArcadeEchoComponent { public bool SeekersCalled; }

    /// <summary>
    /// ECHO in the Arcade rotation (vr2): Story M08's rival unit and its DUEL / FRENZY loop (ArenaBossRecipes.Echo) without
    /// the REWRITE finish: damage alone beats it. At half health it calls in four Seekers (no XP), as in Story. HARD MODE
    /// (every pass after the first, where the rotation brings it) sends two ECHOs at 65% health each, staggered.
    /// </summary>
    public static class ArenaArcadeEcho
    {
        public const float HardHealthShare = .65f;
        public const int HalfSeekers = 4;

        /// <summary>ECHO's Story recipe minus the pinned finish.</summary>
        public static BossPatternRecipe Recipe()
        {
            var story = ArenaBossRecipes.Echo();
            return new BossPatternRecipe { Name = "ECHO", Phases = story.Phases, LoopFrom = story.LoopFrom };
        }

        public static void Spawn(World world, Rectangle arena, bool hard)
        {
            if (!hard) { SpawnOne(world, arena, 0f, 1f, 1.6f, true); return; }
            SpawnOne(world, arena, -150f, HardHealthShare, 1.6f, true);
            SpawnOne(world, arena, 150f, HardHealthShare, 2.5f, false); // one Codex kill for the pair
        }

        private static Entity SpawnOne(World world, Rectangle arena, float offsetX, float healthScale, float firstDelay, bool countsKill)
        {
            var definition = ArenaBossArchetypes.Boss(ArenaBossKind.Echo);
            Vector2 size = definition.Size;
            var echo = world.CreateEntity();
            world.AddComponent(echo, new PositionComponent(arena.Center.X - size.X / 2f + offsetX, arena.Top + 60));
            world.AddComponent(echo, new VelocityComponent());
            world.AddComponent(echo, new ColliderComponent(new Rectangle(0, 0, (int)size.X, (int)size.Y), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(echo, new StatsComponent(definition.Health * healthScale, 1f, 0f, 1f));
            world.AddComponent(echo, new EnemyComponent());
            world.AddComponent(echo, new FactionComponent(Faction.Enemy));
            world.AddComponent(echo, new SeekTargetComponent(Faction.Player));
            world.AddComponent(echo, new DeathDespawnComponent(1f));
            world.AddComponent(echo, new ArenaBossComponent(ArenaBossKind.Echo));
            world.AddComponent(echo, new ArenaEnemyComponent(ArenaEnemyRole.Tank, definition.Speed));
            world.AddComponent(echo, new NavigationAssistComponent());
            world.AddComponent(echo, new BossPresentationComponent(definition.Name));
            world.AddComponent(echo, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(echo, new AttackWindupComponent(.5f));
            world.AddComponent(echo, new ArenaVisualComponent(size, definition.Color, Color.Black, 2.5f, definition.Glyph));
            world.AddComponent(echo, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .2f));
            var bounds = new Rectangle(arena.X + 24, arena.Y + 24, arena.Width - 48, arena.Height - 48);
            world.AddComponent(echo, new BossPatternRunnerComponent(Recipe(), bounds, firstDelay));
            world.AddComponent(echo, new ArenaArcadeEchoComponent());
            world.AddComponent(echo, new CodexSubjectComponent(VectorCodexIds.Boss(VectorCodexBoss.Echo), countsKill: countsKill, tracksTime: countsKill, discoverOnSpawn: true));
            return echo;
        }

        /// <summary>Half health: four Seekers in a ring round that ECHO (once each).</summary>
        public static void Update(World world, Rectangle arena)
        {
            foreach (var echo in world.Query<ArenaArcadeEchoComponent, StatsComponent, PositionComponent>().ToList())
            {
                var state = world.GetComponent<ArenaArcadeEchoComponent>(echo);
                var stats = world.GetComponent<StatsComponent>(echo);
                if (state.SeekersCalled || stats.IsDead || stats.HealthPercentage > .5f) continue;
                state.SeekersCalled = true;
                world.AddComponent(echo, state);
                Vector2 center = ArenaWorld.GetCenter(world, echo, world.GetComponent<PositionComponent>(echo).Value);
                for (int i = 0; i < HalfSeekers; i++)
                {
                    float angle = i * MathF.Tau / HalfSeekers + .4f;
                    Vector2 at = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 90f;
                    at.X = MathHelper.Clamp(at.X, arena.Left + 60, arena.Right - 60);
                    at.Y = MathHelper.Clamp(at.Y, arena.Top + 60, arena.Bottom - 60);
                    var seeker = ArenaRunSystem.SpawnEnemyAt(world, ArenaEnemyRole.Seeker, at);
                    if (seeker != null) world.AddComponent(seeker, new ArenaNoExperienceDropComponent());
                    ArenaBossFactory.SpawnTelegraph(world, at, 18f, .45f);
                }
                VectorAudioService.PlayWarning();
            }
        }
    }
}
