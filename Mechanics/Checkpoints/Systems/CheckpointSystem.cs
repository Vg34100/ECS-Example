using System;
using System.Linq;
using ECS_Base.Mechanics.Checkpoints.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Checkpoints.Systems
{
    /// <summary>
    /// Moves an entity's <see cref="RespawnPointComponent"/> forward when its centre enters a <see cref="CheckpointComponent"/>.
    /// Respawning itself is game-specific: read <see cref="RespawnPointComponent.Position"/> and call <see cref="Respawn"/>.
    /// </summary>
    public class CheckpointSystem
    {
        private readonly Action<World, Entity, Entity> _onReached;
        private readonly Func<World, bool> _isSuspended;

        /// <param name="onReached">Called once per newly reached checkpoint with (world, traveller, checkpoint), e.g. a sound or a line of dialogue.</param>
        public CheckpointSystem(Action<World, Entity, Entity> onReached = null, Func<World, bool> isSuspended = null)
        {
            _onReached = onReached;
            _isSuspended = isSuspended;
        }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended != null && _isSuspended(world)) return;
            foreach (var traveller in world.Query<RespawnPointComponent, PositionComponent>().ToList())
            {
                Vector2 center = Center(world, traveller);
                var respawn = world.GetComponent<RespawnPointComponent>(traveller);
                foreach (var checkpointEntity in world.Query<CheckpointComponent>().ToList())
                {
                    var checkpoint = world.GetComponent<CheckpointComponent>(checkpointEntity);
                    if (checkpoint.Order <= respawn.Order || !checkpoint.Area.Contains(center)) continue;
                    respawn = new RespawnPointComponent(checkpoint.RespawnPoint, checkpoint.Order);
                    world.AddComponent(traveller, respawn);
                    bool first = !checkpoint.Reached;
                    checkpoint.Reached = true;
                    world.AddComponent(checkpointEntity, checkpoint);
                    if (first) _onReached?.Invoke(world, traveller, checkpointEntity);
                }
            }
        }

        /// <summary>Puts the entity back at its respawn point and stops it.</summary>
        public static bool Respawn(World world, Entity traveller)
        {
            if (!world.TryGetComponent<RespawnPointComponent>(traveller, out var respawn) ||
                !world.TryGetComponent<PositionComponent>(traveller, out var position)) return false;
            position.Value = respawn.Position;
            world.AddComponent(traveller, position);
            if (world.TryGetComponent<VelocityComponent>(traveller, out var velocity))
            {
                velocity.Value = Vector2.Zero;
                world.AddComponent(traveller, velocity);
            }
            return true;
        }

        private static Vector2 Center(World world, Entity entity)
        {
            Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                return position + new Vector2(collider.Bounds.X + collider.Bounds.Width / 2f, collider.Bounds.Y + collider.Bounds.Height / 2f);
            return position;
        }
    }
}
