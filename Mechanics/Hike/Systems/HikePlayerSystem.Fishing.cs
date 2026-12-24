using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Data;

namespace ECS_Base.Mechanics.Hike.Systems
{
    public sealed partial class HikePlayerSystem
    {
        /// <summary>FERRIS lends the rod (meeting him); after that every fishing spot works.</summary>
        public static bool HasRod(HikeProgress p) => p.Has(HikeFlags.Met(4));

        /// <summary>[TALK] at a fishing spot.</summary>
        public static void TryFishAt(World world, HikeGame game, HikeMarkerSpot spot)
        {
            if (!HasRod(game.Progress))
            {
                game.Toast("YOU NEED A ROD. FERRIS ON THE EAST DOCK HAS ONE");
                game.Sounds.Play(HikeSound.Lose, .4f);
                return;
            }
            HikeFlowSystem.StartFishingAt(world, game, spot);
        }
    }
}
