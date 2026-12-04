using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Content adapter: hands reusable boss action requests to <see cref="ArenaBossPatternActions"/> and consumes them.</summary>
    public class ArenaBossActionRequestSystem
    {
        public void Update(World world)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<BossActionRequestComponent>().ToList())
            {
                var request = world.GetComponent<BossActionRequestComponent>(entity);
                Entity source = EntityLookup.Find(world, request.SourceId);
                Vector2 center = request.Position;
                if (source != null && world.TryGetComponent<PositionComponent>(source, out var sourcePosition))
                    center = ArenaWorld.GetCenter(world, source, sourcePosition.Value);
                ArenaBossPatternActions.TryHandle(world, request, source, center);
                remove.Add(entity);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }
}
