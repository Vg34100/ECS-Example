using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.DefendAlerts.Components;
using ECS_Base.Mechanics.DefendAlerts.Data;

namespace ECS_Base.Mechanics.DefendAlerts.Systems
{
    /// <summary>
    /// Steps every <see cref="DefendedObjectComponent"/> (<see cref="DefendedObjectAlerts.Step"/>) and hands each alert to the
    /// game's <c>onAlert</c> (sound, radio...). Holds still while the game is paused or suspended.
    /// </summary>
    public class DefendedObjectAlertSystem
    {
        private readonly Action<World, Entity, DefendAlert> _onAlert;
        private readonly Func<World, bool> _isSuspended;
        private readonly List<DefendAlert> _alerts = new List<DefendAlert>();

        public DefendedObjectAlertSystem(Action<World, Entity, DefendAlert> onAlert = null, Func<World, bool> isSuspended = null)
        { _onAlert = onAlert; _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            foreach (var entity in world.Query<DefendedObjectComponent>().ToList())
            {
                var d = world.GetComponent<DefendedObjectComponent>(entity);
                _alerts.Clear();
                DefendedObjectAlerts.Step(ref d, deltaTime, _alerts);
                world.AddComponent(entity, d);
                if (_onAlert == null) continue;
                foreach (var alert in _alerts) _onAlert(world, entity, alert);
            }
        }
    }
}
