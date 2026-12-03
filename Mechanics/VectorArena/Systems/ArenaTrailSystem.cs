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
    public class ArenaTrailSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaTrailComponent, PositionComponent, VelocityComponent, ArenaDashComponent>())
            {
                var trail = world.GetComponent<ArenaTrailComponent>(entity);
                var dash = world.GetComponent<ArenaDashComponent>(entity);
                bool isPlayer = world.HasComponent<PlayerComponent>(entity);
                if (!isPlayer && !dash.IsDashing)
                {
                    trail.Count = 0;
                    trail.AfterimageTimer = 0f;
                    world.AddComponent(entity, trail);
                    continue;
                }
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value + new Vector2(14f, 14f);
                if (world.TryGetComponent<ArenaVisualComponent>(entity, out var visual))
                    center = world.GetComponent<PositionComponent>(entity).Value + visual.DisplaySize * .5f;
                Vector2 velocity = world.GetComponent<VelocityComponent>(entity).Value;
                trail.FlowTime += deltaTime;
                trail.HeadPosition = center;
                trail.HasHeadPosition = true;
                trail.AfterimageTimer = Math.Max(0f, trail.AfterimageTimer - deltaTime);

                for (int i = 0; i < trail.Count; i++)
                {
                    var point = trail.GetOldest(i);
                    point.Age += deltaTime;
                    trail.SetOldest(i, point);
                }

                float speed = velocity.Length();
                float targetStrength = MathHelper.Clamp((speed - 28f) / 360f, 0f, 1f);
                trail.Strength = MathHelper.Lerp(trail.Strength, targetStrength, MathHelper.Clamp(deltaTime * 9f, 0f, 1f));
                float speedFraction = MathHelper.Clamp((speed - 25f) / 405f, 0f, 1f);
                float emissionInterval = MathHelper.Lerp(.20f, .055f, speedFraction);
                // A dash must not inherit a long walk cooldown and leave a blank gap behind it.
                trail.AfterimageTimer = Math.Min(trail.AfterimageTimer, emissionInterval);
                // Ghost frames own their lifetime after emission; slowing down must not pull old frames along or erase them.
                float maxAge = .62f;
                while (trail.Count > 0 && trail.GetOldest(0).Age > maxAge)
                {
                    int oldest = (trail.Head - trail.Count + trail.Points.Length) % trail.Points.Length;
                    trail.Count--;
                }

                if (speed > 12f && trail.AfterimageTimer <= 0f)
                {
                    trail.Add(center);
                    trail.AfterimageTimer = emissionInterval;
                }

                world.AddComponent(entity, trail);
            }
        }
    }
}
