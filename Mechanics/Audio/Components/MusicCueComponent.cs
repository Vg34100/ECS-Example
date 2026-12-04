namespace ECS_Base.Mechanics.Audio.Components
{
    /// <summary>
    /// World singleton written by a prototype each frame: which procedural track should play, how intense, and how
    /// much to duck it (1 = full, e.g. 0.5 while paused). Read by <see cref="Systems.ProceduralMusicSystem"/>.
    /// </summary>
    public struct MusicCueComponent
    {
        /// <summary>Track name, or null for silence.</summary>
        public string Track;
        public float Intensity;
        public float Duck;

        public MusicCueComponent(string track, float intensity = 0f, float duck = 1f)
        {
            Track = track; Intensity = intensity; Duck = duck;
        }
    }
}
