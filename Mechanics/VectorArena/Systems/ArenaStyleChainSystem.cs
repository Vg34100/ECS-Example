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
    /// <summary>Maintains a readable kill/style chain for score chasing.</summary>
    public class ArenaStyleChainSystem
    {
        public void Update(World world, float deltaTime)
        {
            bool damaged = false;
            foreach (var player in world.Query<PlayerComponent, ArenaHurtFeedbackComponent>()) { damaged = true; break; }
            foreach (var entity in world.Query<ArenaStyleChainComponent>())
            {
                var chain = world.GetComponent<ArenaStyleChainComponent>(entity);
                if (damaged) { chain.Count = 0; chain.Remaining = 0f; }
                else if (chain.Remaining > 0f)
                {
                    chain.Remaining = Math.Max(0f, chain.Remaining - deltaTime);
                    if (chain.Remaining <= 0f) chain.Count = 0;
                }
                world.AddComponent(entity, chain);
            }
        }

        public static void RegisterKill(World world)
        {
            foreach (var entity in world.Query<ArenaStyleChainComponent>())
            {
                var chain = world.GetComponent<ArenaStyleChainComponent>(entity);
                chain.Count++;
                chain.Peak = Math.Max(chain.Peak, chain.Count);
                chain.Remaining = Math.Min(5f, 2.4f + chain.Count * .12f);
                chain.BonusScore += 12f + chain.Count * 4f;
                world.AddComponent(entity, chain);
                return;
            }
        }
    }
}
