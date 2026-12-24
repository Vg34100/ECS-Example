namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>A partner that rides along with a player and can be thrown (Mote today; world 2 may add one).</summary>
    public sealed class PipPartnerInfo
    {
        public string Id = "";
        public string Name = "";
        public float Range, ThrowSpeed, ReturnSpeed;
        /// <summary>False = a reserved slot with no content yet.</summary>
        public bool Available;
    }

    /// <summary>
    /// Partner table. Slot 0 = MOTE. Slot 1 is reserved for a second partner (a later world, or player 2's partner in
    /// couch co-op); nothing spawns it yet.
    /// </summary>
    public static class PipPartners
    {
        public static readonly PipPartnerInfo Mote = new PipPartnerInfo
        {
            Id = "mote", Name = "MOTE", Range = PipTuning.MoteRange, ThrowSpeed = PipTuning.MoteThrowSpeed, ReturnSpeed = PipTuning.MoteReturnSpeed, Available = true,
        };

        public static readonly PipPartnerInfo Second = new PipPartnerInfo { Id = "partner-2", Name = "", Available = false };

        public static readonly PipPartnerInfo[] Slots = { Mote, Second };
    }
}
