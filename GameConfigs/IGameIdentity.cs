namespace ECS_Base.GameConfigs
{
    /// <summary>
    /// Optional, for a prototype that ships as its own game rather than an ECS-Base test bed:
    /// its own window title and save folder, and none of the test-bed keys (Esc / Start quits, Backspace / Back restarts).
    /// </summary>
    public interface IGameIdentity
    {
        /// <summary>Window title, e.g. "VECTOR".</summary>
        string Title { get; }

        /// <summary>Folder under %LOCALAPPDATA% for saves, e.g. "VectorArena".</summary>
        string SaveFolder { get; }

        /// <summary>Save files to bring over from the old shared ECS-Base folder the first time (their .bak too).</summary>
        string[] LegacySaveFiles { get; }
    }
}
