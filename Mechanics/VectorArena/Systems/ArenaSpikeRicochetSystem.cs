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
    /// <summary>Restores a reflected impulse after shared collision resolution stops a knocked-back Spike at an arena wall.</summary>
    public class ArenaSpikeRicochetSystem
    {
        private readonly Rectangle _arena;
        public ArenaSpikeRicochetSystem(Rectangle arena) { _arena = arena; }

        public void Update(World world)
        {
            Rectangle activeArena = _arena;
            foreach (var cam in world.Query<SectorCameraComponent>()) { activeArena = world.GetComponent<SectorCameraComponent>(cam).SectorBounds; break; }
            foreach (var entity in world.Query<ArenaEnemyComponent, KnockbackComponent, PositionComponent, VelocityComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (enemy.Role != ArenaEnemyRole.Spikes) continue;
                if (!world.TryGetComponent<ColliderComponent>(entity, out var colliderComponent)) continue;
                var knockback = world.GetComponent<KnockbackComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                var collider = colliderComponent.Bounds;
                float left = position.Value.X + collider.X;
                float right = left + collider.Width;
                float top = position.Value.Y + collider.Y;
                float bottom = top + collider.Height;
                const float restitution = .82f;
                bool bounced = false;

                if (left <= activeArena.Left + .5f && knockback.Velocity.X < 0f)
                {
                    position.Value.X = activeArena.Left - collider.X;
                    knockback.Velocity.X = MathF.Abs(knockback.Velocity.X) * restitution;
                    velocity.Value.X = knockback.Velocity.X;
                    bounced = true;
                }
                else if (right >= activeArena.Right - .5f && knockback.Velocity.X > 0f)
                {
                    position.Value.X = activeArena.Right - collider.Width - collider.X;
                    knockback.Velocity.X = -MathF.Abs(knockback.Velocity.X) * restitution;
                    velocity.Value.X = knockback.Velocity.X;
                    bounced = true;
                }
                if (top <= activeArena.Top + .5f && knockback.Velocity.Y < 0f)
                {
                    position.Value.Y = activeArena.Top - collider.Y;
                    knockback.Velocity.Y = MathF.Abs(knockback.Velocity.Y) * restitution;
                    velocity.Value.Y = knockback.Velocity.Y;
                    bounced = true;
                }
                else if (bottom >= activeArena.Bottom - .5f && knockback.Velocity.Y > 0f)
                {
                    position.Value.Y = activeArena.Bottom - collider.Height - collider.Y;
                    knockback.Velocity.Y = -MathF.Abs(knockback.Velocity.Y) * restitution;
                    velocity.Value.Y = knockback.Velocity.Y;
                    bounced = true;
                }
                if (!bounced) continue;
                world.AddComponent(entity, position);
                world.AddComponent(entity, velocity);
                world.AddComponent(entity, knockback);
            }
        }
    }
}
