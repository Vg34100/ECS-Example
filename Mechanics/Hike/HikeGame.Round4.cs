using ECS_Base.Mechanics.Hike.Data;

namespace ECS_Base.Mechanics.Hike
{
    public sealed partial class HikeGame
    {
        /// <summary>The shop the open shop screen shows (set by the shopkeeper's talk).</summary>
        /// <summary>Last summit trail checkpoint touched (marker id); per session.</summary>
        public string Checkpoint;

        public HikeShopKind ShopKind;

        /// <summary>The campfire the campfire menu is open at.</summary>
        public HikeMarkerSpot CampfireAt;

        /// <summary>Night on the clock (night-only NPCs, wisps, moonpetals, night fish).</summary>
        public bool IsNight => HikeTuning.IsNight(TimeOfDay);
    }
}
