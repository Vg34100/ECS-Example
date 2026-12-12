namespace ECS_Base.Mechanics.Conversion.Components
{
    /// <summary>
    /// An object (not a unit) that a channel can rewrite: a pylon, a gate, a hazard laser, an egg cluster. What rewriting
    /// does is named by <see cref="Effect"/>, a key the game maps to an action (e.g. "shield-pylon", "gate", "laser");
    /// <see cref="Data.ObjectRewrite.Rewrite"/> switches its side and calls the game's handler with the key. Unlike a
    /// converted unit (<see cref="ConvertedComponent"/>), a rewritten object is not on a roster and does not wear out.
    /// </summary>
    public struct RewritableComponent
    {
        /// <summary>What rewriting it does (the game's key).</summary>
        public string Effect;
        /// <summary>Channel seconds; 0 = the game's own rule (e.g. scaled by health).</summary>
        public float Seconds;

        public RewritableComponent(string effect, float seconds = 0f) { Effect = effect ?? string.Empty; Seconds = seconds; }
    }

    /// <summary>An object rewritten by <see cref="ConverterId"/> (its <see cref="RewritableComponent"/> is gone).</summary>
    public struct RewrittenObjectComponent
    {
        public int ConverterId;
        public string Effect;
        public float Age;

        public RewrittenObjectComponent(int converterId, string effect) { ConverterId = converterId; Effect = effect ?? string.Empty; Age = 0f; }
    }
}
