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
    /// <summary>Maintains a charging line hazard at its emitter's center rather than leaving it behind when the emitter moves.</summary>
    public class ArenaAttachedHazardSystem
    {
        public void Update(World world)
        {
            foreach (var hazard in world.Query<ArenaAttachedSourceComponent, PositionComponent>())
            {
                var attached = world.GetComponent<ArenaAttachedSourceComponent>(hazard);
                Entity source = EntityLookup.Find(world, attached.SourceId);
                if (source == null || !world.TryGetComponent<PositionComponent>(source, out var sourcePosition)) continue;
                var position = world.GetComponent<PositionComponent>(hazard);
                position.Value = ArenaEnemySystem.GetCenter(world, source, sourcePosition.Value);
                world.AddComponent(hazard, position);
            }
        }

        internal static bool TryGetStoryRelayCenter(World world, out Vector2 center)
        {
            foreach (var relay in world.Query<ArenaStoryRelayComponent, PositionComponent>())
            {
                center = world.GetComponent<PositionComponent>(relay).Value + new Vector2(12f);
                return true;
            }
            center = Vector2.Zero;
            return false;
        }
    }
}
