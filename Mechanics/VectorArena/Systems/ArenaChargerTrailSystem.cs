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
    /// <summary>Turns the charger's high-speed phase into a visible dash state without giving enemies player input.</summary>
    public class ArenaChargerTrailSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaEnemyComponent, ArenaDashComponent, VelocityComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (enemy.Role != ArenaEnemyRole.Charger) continue;
                var dash = world.GetComponent<ArenaDashComponent>(entity);
                dash.ActiveTime = Math.Max(0f, dash.ActiveTime - deltaTime);
                if (world.GetComponent<VelocityComponent>(entity).Value.LengthSquared() >= 150f * 150f)
                    dash.ActiveTime = .12f;
                world.AddComponent(entity, dash);
            }
        }
    }
}
