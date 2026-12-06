using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Conversion.Data
{
    /// <summary>
    /// Switches an entity to the other side by swapping two factions in every shared component that names one: its own
    /// <see cref="FactionComponent"/>, what it hunts (SeekTarget), what its attacks hurt, whose shots they are, and who it
    /// guards. The behaviour components stay, so the entity keeps doing what it did, now for its new side. Anything not
    /// listed here (prototype data) is the caller's job.
    /// </summary>
    public static class Allegiance
    {
        public static Faction Swap(Faction value, Faction from, Faction to) => value == from ? to : value == to ? from : value;

        public static void SwitchSides(World world, Entity entity, Faction from, Faction to)
        {
            Faction S(Faction f) => Swap(f, from, to);

            world.AddComponent(entity, new FactionComponent(to));
            if (world.TryGetComponent<SeekTargetComponent>(entity, out var seek))
            {
                seek.DesiredFaction = S(seek.DesiredFaction);
                seek.TargetId = -1;
                seek.RetargetTimer = 0f;
                world.AddComponent(entity, seek);
            }
            if (world.TryGetComponent<TimedTargetedFireComponent>(entity, out var fire)) { fire.TargetFaction = S(fire.TargetFaction); world.AddComponent(entity, fire); }
            if (world.TryGetComponent<TimedLineAttackComponent>(entity, out var line)) { line.TargetFaction = S(line.TargetFaction); world.AddComponent(entity, line); }
            if (world.TryGetComponent<TimedRadialFireComponent>(entity, out var radial)) { radial.OwnerFaction = S(radial.OwnerFaction); world.AddComponent(entity, radial); }
            if (world.TryGetComponent<ProximityDetonationComponent>(entity, out var detonation))
            {
                detonation.TargetFaction = S(detonation.TargetFaction);
                detonation.OwnerFaction = S(detonation.OwnerFaction);
                world.AddComponent(entity, detonation);
            }
            if (world.TryGetComponent<LinkedBeamComponent>(entity, out var beam)) { beam.TargetFaction = S(beam.TargetFaction); world.AddComponent(entity, beam); }
            if (world.TryGetComponent<EscortAllyComponent>(entity, out var escort))
            {
                escort.AllyFaction = S(escort.AllyFaction);
                escort.AllyId = -1;
                world.AddComponent(entity, escort);
            }
            if (world.TryGetComponent<NearbyAllyProtectionComponent>(entity, out var guard))
            {
                guard.AllyFaction = S(guard.AllyFaction);
                guard.ProtectedEntityId = -1;
                world.AddComponent(entity, guard);
            }
            if (world.TryGetComponent<AreaAllyProtectionComponent>(entity, out var field)) { field.AllyFaction = S(field.AllyFaction); world.AddComponent(entity, field); }
            if (world.TryGetComponent<ContactClashComponent>(entity, out var clash)) { clash.TargetFaction = S(clash.TargetFaction); world.AddComponent(entity, clash); }
        }
    }
}
