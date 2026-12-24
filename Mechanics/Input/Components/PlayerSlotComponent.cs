namespace ECS_Base.Mechanics.Input.Components
{
    /// <summary>
    /// Which local player controls this entity (0 = player 1). Games key their input lookups on it so a second player
    /// can join later without shared statics.
    /// </summary>
    public struct PlayerSlotComponent
    {
        public int Index;
        public PlayerSlotComponent(int index) { Index = index; }
    }
}
