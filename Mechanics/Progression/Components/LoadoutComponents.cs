namespace ECS_Base.Mechanics.Progression.Components
{
    /// <summary>Prototype-neutral named equipment slots. Content maps IDs to concrete weapon and ability behavior.</summary>
    public struct LoadoutSlotsComponent
    {
        public string PrimaryId;
        public string SecondaryId;
        public string AbilityId;
        public LoadoutSlotsComponent(string primaryId, string secondaryId, string abilityId)
        { PrimaryId = primaryId; SecondaryId = secondaryId; AbilityId = abilityId; }
    }
}
