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
    public class ArenaDeathSystem
    {
        public void Update(World world, float deltaTime)
        {
            var removals = new List<Entity>();
            bool killed = false;
            Vector2 lastKillAt = Vector2.Zero;
            // Death effects create pickup/shard/child entities; materialize before mutating the World's live list.
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent, PositionComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(entity);
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (!stats.IsDead || enemy.IsResolved) continue;

                enemy.IsResolved = true;
                world.AddComponent(entity, enemy);
                VectorAudioService.PlayExplosion();
                // Blowing itself up (Bomber fuse) is not the player's kill: no freeze, XP, kill or score.
                bool selfDestructed = world.HasComponent<SelfDestructedComponent>(entity);
                if (!selfDestructed)
                    ArenaImpactFeedback.EnemyKilled(world, world.HasComponent<ArenaBossComponent>(entity));
                Vector2 center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                if (!selfDestructed && !ArenaStorySystem.IsInStoryRun(world) && !world.HasComponent<ArenaNoExperienceDropComponent>(entity))
                {
                    int drops = world.HasComponent<ArenaBossComponent>(entity) ? 7 : ArenaWaveExtras.Shards(world, entity); // vr2: elites drop more
                    for (int i = 0; i < drops; i++)
                    {
                        float angle = drops == 1 ? 0f : i * MathF.Tau / drops;
                        ArenaCombatSystem.SpawnPickup(world, center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (drops == 1 ? 0f : 22f), enemy.Role);
                    }
                }
                // HEALTH DROPS prototype (off unless switched on; never in Story): elites and escorts may leave a capsule.
                if (!selfDestructed) ArenaHealthDrops.OnEnemyKilled(world, entity, center, enemy.Role);
                if (!selfDestructed) ArenaWaveExtras.OnEnemyKilled(world, entity, center); // vr2: elite / bounty / event rewards
                var visual = world.TryGetComponent<ArenaVisualComponent>(entity, out var existingVisual)
                    ? existingVisual : new ArenaVisualComponent(new Vector2(24f), Color.White, Color.Black);
                // Round-1 juice: sparks and a burst sized to the enemy (scale 1 = the old burst), impact frame on big kills.
                bool isBoss = world.HasComponent<ArenaBossComponent>(entity);
                float burstScale = ArenaJuice.OnKill(world, center, visual.FillColor, visual.Glyph, MathF.Max(visual.BaseSize.X, visual.BaseSize.Y),
                    stats.MaxHealth, visual.Rotation, isBoss, entity.Id);
                SpawnDeathBurst(world, center, visual.FillColor, visual.Glyph, enemy.Role, entity.Id, burstScale);
                if (isBoss && !selfDestructed && ArenaJuice.IsLastBossPart(world, entity))
                    ArenaJuice.BossDefeated(world, center, visual, entity.Id);
                if (!selfDestructed) { killed = true; lastKillAt = center; }
                if (world.TryGetComponent<SplitOnDeathComponent>(entity, out var split))
                    SpawnSplitChildren(world, center, split);
                if (world.TryGetComponent<ArenaChorusFragmentComponent>(entity, out var chorusFragment))
                    ArenaChorusSystem.SplitFragment(world, chorusFragment, center);
                if (world.TryGetComponent<ArenaWormSegmentComponent>(entity, out var worm))
                    SplitWormAtDestroyedSegment(world, entity, worm);
                if (!selfDestructed) ArenaCombatSystem.IncrementKills(world);
                removals.Add(entity);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
            // The last enemy of an Arcade wave: a short slow motion (rate limited, see ArenaJuiceTuning).
            if (killed && ArenaJuice.IsArcadeWaveClear(world, out float runTime)) ArenaJuice.WaveCleared(world, lastKillAt, runTime);
        }

        /// <summary>The enemy's death burst. <paramref name="scale"/> sizes it to the enemy (1 = the old burst for every enemy):
        /// shards, rings and fragments get longer, faster and a few more.</summary>
        private static void SpawnDeathBurst(World world, Vector2 center, Color accent, ArenaGlyphType glyph, ArenaEnemyRole role, int seed, float scale = 1f)
        {
            float reach = MathF.Sqrt(scale);
            int extra = scale > 1.2f ? (int)MathF.Round((scale - 1f) * 3f) : 0;
            ArenaDeathEffectStyle style = role switch
            {
                ArenaEnemyRole.Chaser or ArenaEnemyRole.Seeker => ArenaDeathEffectStyle.ImpactStar,
                ArenaEnemyRole.Hunter or ArenaEnemyRole.Spikes => ArenaDeathEffectStyle.ShapeShatter,
                ArenaEnemyRole.Splitter or ArenaEnemyRole.Orbiter => ArenaDeathEffectStyle.PixelBurst,
                ArenaEnemyRole.Shooter => ArenaDeathEffectStyle.ShockCollapse,
                ArenaEnemyRole.Shielder => ArenaDeathEffectStyle.Hybrid,
                ArenaEnemyRole.Turret or ArenaEnemyRole.Warder => ArenaDeathEffectStyle.ShockCollapse,
                _ => ArenaDeathEffectStyle.Hybrid
            };
            if (style is ArenaDeathEffectStyle.ImpactStar or ArenaDeathEffectStyle.Hybrid)
            {
                int shards = (style == ArenaDeathEffectStyle.Hybrid ? 3 : 5) + extra;
                for (int i = 0; i < shards; i++)
                {
                    float angle = seed * .37f + i * MathF.Tau / shards;
                    var shard = world.CreateEntity();
                    world.AddComponent(shard, new PositionComponent(center.X, center.Y));
                    world.AddComponent(shard, new ArenaShardComponent(new Vector2(MathF.Cos(angle), MathF.Sin(angle)), 145f * reach, 13f * reach, accent, .22f));
                }
            }
            if (style is ArenaDeathEffectStyle.ShockCollapse or ArenaDeathEffectStyle.Hybrid)
            {
                var ring = world.CreateEntity();
                world.AddComponent(ring, new PositionComponent(center.X, center.Y));
                world.AddComponent(ring, new ArenaDeathRingComponent(8f * reach, (style == ArenaDeathEffectStyle.Hybrid ? 92f : 126f) * reach, accent));
            }
            // Big kills (Tank, Splitter, Rayer...): a second, slower ring.
            if (scale >= ArenaJuiceTuning.BigKillScale)
            {
                var outer = world.CreateEntity();
                world.AddComponent(outer, new PositionComponent(center.X, center.Y));
                world.AddComponent(outer, new ArenaDeathRingComponent(14f * reach, 70f * scale, accent, .38f));
            }
            if (style == ArenaDeathEffectStyle.GhostStamp)
                SpawnDeathFragment(world, center + new Vector2(5f, 6f), Vector2.Zero, glyph, accent, 30f, .34f, 0f);
            if (style is ArenaDeathEffectStyle.ShapeShatter or ArenaDeathEffectStyle.PixelBurst or ArenaDeathEffectStyle.Hybrid)
            {
                int count = (style == ArenaDeathEffectStyle.Hybrid ? 3 : style == ArenaDeathEffectStyle.PixelBurst ? 9 : 5) + extra;
                ArenaGlyphType fragmentGlyph = style == ArenaDeathEffectStyle.PixelBurst ? ArenaGlyphType.Square : glyph;
                for (int i = 0; i < count; i++)
                {
                    float angle = seed * .21f + i * MathF.Tau / count;
                    Vector2 velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (style == ArenaDeathEffectStyle.ShapeShatter ? 118f : 142f) * reach;
                    SpawnDeathFragment(world, center, velocity, fragmentGlyph, accent, (style == ArenaDeathEffectStyle.PixelBurst ? 7f : 13f) * MathF.Min(reach, 1.3f), .30f, style == ArenaDeathEffectStyle.PixelBurst ? 0f : angle);
                }
            }
        }

        private static void SpawnDeathFragment(World world, Vector2 center, Vector2 velocity, ArenaGlyphType glyph, Color color, float size, float lifetime, float rotation)
        {
            var fragment = world.CreateEntity();
            world.AddComponent(fragment, new PositionComponent(center.X - size * .5f, center.Y - size * .5f));
            world.AddComponent(fragment, new ArenaDeathFragmentComponent(velocity, color, lifetime));
            var visual = new ArenaVisualComponent(new Vector2(size), color, Color.Transparent, 0f, glyph) { Rotation = rotation };
            world.AddComponent(fragment, visual);
        }

        private static void SpawnSplitChildren(World world, Vector2 center, SplitOnDeathComponent split)
        {
            for (int i = 0; i < split.Count; i++)
            {
                float angle = i * MathF.Tau / split.Count;
                var child = world.CreateEntity();
                world.AddComponent(child, new PositionComponent(center.X + MathF.Cos(angle) * 8f, center.Y + MathF.Sin(angle) * 8f));
                world.AddComponent(child, new VelocityComponent());
                world.AddComponent(child, new ColliderComponent(new Rectangle(0, 0, 12, 12), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(child, new StatsComponent(split.ChildHealth, 1f, 0f, 1f));
                world.AddComponent(child, new EnemyComponent());
                world.AddComponent(child, new FactionComponent(Faction.Enemy));
                world.AddComponent(child, new DeathDespawnComponent(1f));
                // Children are small Seekers: same role, colour and glyph, just tiny and fragile.
                world.AddComponent(child, new ArenaEnemyComponent(ArenaEnemyRole.Seeker, split.ChildSpeed));
                ArenaEnemyRecipes.AddChase(world, child, split.ChildSpeed);
                world.AddComponent(child, new ArenaVisualComponent(split.ChildSize, ArenaArchetypes.Enemy(ArenaEnemyRole.Seeker).Color, Color.Black, 1f, ArenaGlyphType.Triangle));
                world.AddComponent(child, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .18f));
            }
        }

        private static void SplitWormAtDestroyedSegment(World world, Entity destroyed, ArenaWormSegmentComponent worm)
        {
            // Only the direct child needs to become a new head; its own followers remain connected to it.
            foreach (var segment in world.Query<FollowEntityComponent, ArenaWormSegmentComponent>().ToList())
            {
                var follow = world.GetComponent<FollowEntityComponent>(segment);
                if (follow.LeaderId != destroyed.Id) continue;
                world.RemoveComponent<FollowEntityComponent>(segment);
                ArenaEnemyRecipes.AddWormHead(world, segment, worm.HeadSpeed, .9f);
                if (world.TryGetComponent<ArenaEnemyComponent>(segment, out var enemy))
                {
                    enemy.Speed = worm.HeadSpeed;
                    world.AddComponent(segment, enemy);
                }
            }
        }
    }
}
