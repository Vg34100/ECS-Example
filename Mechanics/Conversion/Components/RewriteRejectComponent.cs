namespace ECS_Base.Mechanics.Conversion.Components
{
    /// <summary>
    /// A target a channel can lock on but never finish: <see cref="Systems.ChannelSystem"/> breaks the channel after
    /// <see cref="BreakAfter"/> seconds (counted in <see cref="ChannelComponent.Rejections"/>, the game's rejected callback
    /// runs) and waits for the input to be released. A decoy's tell, read the other way round: the one that refuses is real.
    /// </summary>
    public struct RewriteRejectComponent
    {
        public float BreakAfter;
        public RewriteRejectComponent(float breakAfter) { BreakAfter = breakAfter; }
    }
}
