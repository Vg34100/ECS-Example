namespace ECS_Base.Mechanics.Conversion.Components
{
    /// <summary>
    /// A boss that damage alone cannot finish (Conversion "rewrite finish"): at 0 health it is <see cref="Pinned"/>
    /// instead of killed (unhurtable, held at a sliver of health, its recipe's finish phase running) until a channel of
    /// <see cref="ChannelSeconds"/> lands on it; then it is <see cref="Finished"/> and the game decides what that means
    /// (a freed rival, a beaten final boss). Built from the recipe (<see cref="Data.RewriteFinish.FromRecipe"/>).
    /// </summary>
    public struct RewriteFinishComponent
    {
        public float ChannelSeconds;
        public bool Pinned;
        public bool Finished;
        /// <summary>Seconds spent pinned (live play only).</summary>
        public float PinnedSeconds;

        public RewriteFinishComponent(float channelSeconds)
        {
            ChannelSeconds = channelSeconds; Pinned = false; Finished = false; PinnedSeconds = 0f;
        }
    }
}
