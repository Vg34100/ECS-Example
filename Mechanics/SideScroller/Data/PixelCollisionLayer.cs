namespace ECS_Base.Mechanics.SideScroller.Data
{
    /// <summary>
    /// Collision that is not made of whole tiles (slopes, rounded corners, carved terrain) for a
    /// <see cref="TileCollisionMap"/>: set <see cref="TileCollisionMap.PixelLayer"/> and every body query also asks this
    /// layer, pixel by pixel. Implement it on the game's own terrain storage.
    /// </summary>
    public interface IPixelCollisionLayer
    {
        bool IsSolidPixel(int x, int y);
        /// <summary>Solid only from above (land on it, jump up through it, drop through with down + jump).</summary>
        bool IsOneWayPixel(int x, int y);
    }

    /// <summary>
    /// The non-solid layers a side-scroller world can have, for the move add-ons (<see cref="Systems.SideMoves"/>):
    /// water (swim), rising air (lifts a glider), hazards (the game decides what touching one does) and ground that must
    /// never become a respawn point.
    /// </summary>
    public interface ISideScrollerEnvironment
    {
        bool IsWater(int x, int y);
        bool IsUpdraft(int x, int y);
        bool IsHazard(int x, int y);
        bool IsUnsafeGround(int x, int y);
    }
}
