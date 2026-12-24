using ECS_Base.Mechanics.Fishing.Data;
using ECS_Base.Mechanics.Hike.Data;

namespace ECS_Base.Mechanics.Hike
{
    /// <summary>Round 4 per-world state: fishing (the session at a spot, the result card, pop-up text) and the journal.</summary>
    public sealed partial class HikeGame
    {
        // Fishing.
        public FishingSession Fishing;
        public HikeMarkerSpot FishSpot;
        public string FishRegion = string.Empty;
        /// <summary>The last catch or loss: shown as a card until <see cref="FishResultTime"/> runs out.</summary>
        public string FishResultTitle, FishResultLine;
        public HikeFishInfo FishResultFish;
        public bool FishResultNew;
        public float FishResultTime, FishResultLength;
        /// <summary>Short pop-up over the bobber ("TOO EARLY", "BITE!").</summary>
        public string FishPop;
        public float FishPopTime;

        // Journal.
        public HikeJournalState Journal = new HikeJournalState();
        public HikeMode JournalReturn = HikeMode.Play;
    }
}
