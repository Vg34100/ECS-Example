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

    /// <summary>Stores unlocked/equipped bitsets when a prototype's catalog has a stable ordering.</summary>
    public struct UnlockStateComponent
    {
        public int UnlockedMask;
        public int EquippedMask;
        public UnlockStateComponent(int unlockedMask = 0, int equippedMask = 0) { UnlockedMask = unlockedMask; EquippedMask = equippedMask; }
        public bool IsUnlocked(int index) => (UnlockedMask & (1 << index)) != 0;
        public bool IsEquipped(int index) => (EquippedMask & (1 << index)) != 0;
    }
}
