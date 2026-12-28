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
    public class ArenaPickupSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaStorySystem.IsInStoryRun(world))
            {
                foreach (var pickup in world.Query<ArenaPickupComponent>().ToList()) world.RemoveEntity(pickup);
                return;
            }
            if (ArenaRunSystem.IsGameOver(world) || ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerCenter)) return;
            var removals = new List<Entity>();
            // The meta save is looked up once per frame (it used to be one full entity scan per pickup).
            bool hasMeta = false;
            ArenaMetaProgressionComponent meta = default;
            foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
            {
                meta = ArenaModeRun.EffectiveMeta(world, world.GetComponent<ArenaMetaProgressionComponent>(metaEntity)); // DAILY: no modules
                hasMeta = true;
                break;
            }
            float salvage = ArenaRoundUpgrades.SalvageRange(world, player);
            foreach (var entity in world.Query<ArenaPickupComponent, PositionComponent>())
            {
                var pickup = world.GetComponent<ArenaPickupComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                Vector2 center = position.Value + new Vector2(4f, 4f);
                Vector2 toPlayer = playerCenter - center;
                float distance = toPlayer.Length();
                if (hasMeta)
                {
                    pickup.MagnetRange = ArenaMetaModules.Resolve(meta, ArenaMetaStats.MagnetRange, pickup.MagnetRange);
                    if (meta.CampaignMagnetRanks > 0) pickup.MagnetRange = Math.Max(pickup.MagnetRange, 88f + meta.CampaignMagnetRanks * 35f);
                }
                pickup.MagnetRange += salvage; // SALVAGE (not written back)
                if (distance < pickup.MagnetRange && distance > 1f)
                {
                    position.Value += toPlayer / distance * pickup.MagnetSpeed * deltaTime;
                    world.AddComponent(entity, position);
                }
                if (distance < 13f)
                {
                    AddExperience(world, player);
                    removals.Add(entity);
                }
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }

        private static bool TryGetPlayer(World world, out Entity player, out Vector2 center)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
            {
                player = entity;
                center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                return true;
            }
            player = null;
            center = Vector2.Zero;
            return false;
        }

        /// <summary>One XP pickup: the mode's XP per pickup (BLITZ: 2); opens a level-up when the bar fills.</summary>
        internal static void AddExperience(World world, Entity player) => AddExperience(world, player, ArenaModeRun.Current(world).XpPerPickup);

        /// <summary>BOSS RUSH: a level-up card between bosses (fills the bar and opens the choice).</summary>
        internal static void GrantLevelUp(World world, Entity player)
        {
            if (!world.TryGetComponent<ArenaExperienceComponent>(player, out var experience) || experience.Choosing) return;
            AddExperience(world, player, Math.Max(1, experience.Required - experience.Current));
        }

        private static void AddExperience(World world, Entity player, int amount)
        {
            if (!world.TryGetComponent<ArenaExperienceComponent>(player, out var experience)) return;
            experience.Current += Math.Max(1, amount);
            if (experience.Current >= experience.Required && !experience.Choosing)
            {
                experience.Choosing = true;
                // DAILY: offers come from the day's seeded stream (the same cards for the same picks).
                var choices = ArenaProgressionSystem.AvailableUpgrades(world, player, ArenaModeRun.UpgradeRandom(world));
                experience.First = choices[0];
                experience.Second = choices[1];
                experience.Third = choices[2];
                // At most one EVOLVED card per level-up, only when a recipe is met (it takes the first card; the rest stay normal).
                experience.EvolutionOffered = ArenaEvolutionRules.TryOffer(world, player, out var evolution);
                experience.Evolution = evolution;
                experience.InputLockout = .35f;
            }
            world.AddComponent(player, experience);
            SyncSharedExperience(world, player, experience);
        }

        private static void SyncSharedExperience(World world, Entity player, ArenaExperienceComponent arenaExperience)
        {
            var experience = world.TryGetComponent<ExperienceComponent>(player, out var existing) ? existing : new ExperienceComponent(arenaExperience.Required);
            experience.Current = arenaExperience.Current;
            experience.Required = arenaExperience.Required;
            experience.Level = arenaExperience.Level;
            world.AddComponent(player, experience);
        }
    }
}
