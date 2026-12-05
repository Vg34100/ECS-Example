namespace ECS_Base.Mechanics.Codex.Components
{
    /// <summary>
    /// An entity the codex tracks (an enemy, a boss). It is discovered when it comes within an observer's radius (or
    /// at once with <see cref="DiscoverOnSpawn"/>), and when it dies the kill and the time it took are counted.
    /// </summary>
    public struct CodexSubjectComponent
    {
        public string EntryId;
        /// <summary>Count a kill when it dies (false for e.g. the second body of a two-body boss).</summary>
        public bool CountsKill;
        /// <summary>Record the fastest kill time (bosses).</summary>
        public bool TracksTime;
        /// <summary>Discovered as soon as it exists ("first fought"), without needing to come near the observer.</summary>
        public bool DiscoverOnSpawn;
        /// <summary>Optional variant ("hard"): kills and times are also counted under "stat.variant".</summary>
        public string Variant;
        /// <summary>Seconds alive while the game was not suspended.</summary>
        public float Age;
        public bool Seen;
        public bool Resolved;

        public CodexSubjectComponent(string entryId, bool countsKill = true, bool tracksTime = false, bool discoverOnSpawn = false, string variant = null)
        {
            EntryId = entryId;
            CountsKill = countsKill;
            TracksTime = tracksTime;
            DiscoverOnSpawn = discoverOnSpawn;
            Variant = variant;
            Age = 0f;
            Seen = false;
            Resolved = false;
        }
    }

    /// <summary>Something that discovers codex subjects near it (the player ship).</summary>
    public struct CodexObserverComponent
    {
        public float Radius;
        public CodexObserverComponent(float radius) { Radius = radius; }
    }
}
