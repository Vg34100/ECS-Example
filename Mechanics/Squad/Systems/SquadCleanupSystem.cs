using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;

namespace ECS_Base.Mechanics.Squad.Systems
{
    /// <summary>
    /// Runs first in the squad pipeline: removes last frame's <see cref="SquadEventComponent"/> entities, then removes
    /// members marked <see cref="SquadMemberLostComponent"/> (raising a Lost event that lives through this frame).
    /// </summary>
    public class SquadCleanupSystem
    {
        public void Update(World world)
        {
            foreach (var e in world.Query<SquadEventComponent>().ToList()) world.RemoveEntity(e);
            foreach (var e in world.Query<SquadMemberLostComponent>().ToList())
            {
                var lost = world.GetComponent<SquadMemberLostComponent>(e);
                int kind = world.TryGetComponent<SquadMemberComponent>(e, out var m) ? m.Kind : -1;
                var pos = world.TryGetComponent<Transform3DComponent>(e, out var t) ? t.Position : default;
                world.RemoveEntity(e);
                SquadRules.Raise(world, SquadEventType.Lost, pos, kind, e.Id, lost.ById);
            }
        }
    }
}
