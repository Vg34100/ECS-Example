using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Content adapter: translates reusable boss action requests into VECTOR actors and telegraphs.</summary>
    public class ArenaBossActionRequestSystem
    {
        public void Update(World world)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<BossActionRequestComponent>().ToList())
            {
                var request = world.GetComponent<BossActionRequestComponent>(entity);
                Entity source = EntityLookup.Find(world, request.SourceId);
                if (request.ActionId.StartsWith("brain-") &&
                    (source == null || !world.TryGetComponent<ArenaBrainStateComponent>(source, out var brainState) || !brainState.PhaseTwo))
                { remove.Add(entity); continue; }
                Vector2 center = request.Position;
                if (source != null && world.TryGetComponent<PositionComponent>(source, out var sourcePosition))
                    center = ArenaWorld.GetCenter(world, source, sourcePosition.Value);
                if (ArenaBossPatternActions.TryHandle(world, request, source, center)) { remove.Add(entity); continue; }

                Vector2 dashDir = request.Direction;
                if (request.ActionId.StartsWith("eye-"))
                {
                    Vector2 targetPos = ArenaWorld.TryGetPlayer(world, out _, out var pPos) ? pPos : center + request.Direction * 100f;
                    if (NavigationFieldSystem.TryGetField(world, out var field))
                    {
                        Vector2 routed = field.SteerToward(center, targetPos, request.Direction, 52f);
                        if (routed != Vector2.Zero) dashDir = routed;
                    }
                }

                if (request.ActionId == "eye-tell")
                {
                    ArenaBossFactory.SpawnTelegraph(world, center, 48f);
                    var warning = world.CreateEntity();
                    world.AddComponent(warning, new PositionComponent(center.X, center.Y));
                    world.AddComponent(warning, new ArenaDashTelegraphComponent(dashDir));
                    SetVelocity(world, source, Vector2.Zero);
                }
                else if (request.ActionId == "eye-dash")
                {
                    SetVelocity(world, source, dashDir * 340f);
                    ArenaBossFactory.SpawnEyeMinions(world, center);
                }
                else if (request.ActionId == "eye-recover")
                {
                    SetVelocity(world, source, dashDir * 35f);
                }
                else if (request.ActionId == "brain-telegraph") ArenaBossFactory.SpawnTelegraph(world, center, 55f);
                else if (request.ActionId == "brain-teleport")
                {
                    Vector2 destination = new Vector2(Random.Shared.Next(110, 850), Random.Shared.Next(90, 450));
                    if (source != null && world.TryGetComponent<PositionComponent>(source, out var teleportPosition))
                    { teleportPosition.Value = destination - new Vector2(46f, 46f); world.AddComponent(source, teleportPosition); SetVelocity(world, source, Vector2.Zero); }
                    ArenaBossFactory.SpawnTelegraph(world, destination, 55f);
                }
                else if (request.ActionId == "brain-duplicates")
                {
                    if (source != null && world.TryGetComponent<PositionComponent>(source, out var brainPosition)) center = ArenaWorld.GetCenter(world, source, brainPosition.Value);
                    ArenaBossFactory.SpawnBrainGhosts(world, source, center);
                }
                remove.Add(entity);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }

        private static void SetVelocity(World world, Entity entity, Vector2 value)
        {
            if (entity == null || !world.TryGetComponent<VelocityComponent>(entity, out var velocity)) return;
            velocity.Value = value;
            world.AddComponent(entity, velocity);
        }
    }
}
