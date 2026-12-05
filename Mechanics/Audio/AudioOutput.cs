namespace ECS_Base.Mechanics.Audio
{
    /// <summary>
    /// Process-wide audio kill switch. Autoplay sets <see cref="Silent"/> before the game starts: then nothing in the
    /// engine opens a voice at all (sound effects, the music stream, songs). SoundEffect.MasterVolume = 0 alone was not
    /// enough: faster-than-realtime runs still leaked bursts of sound onto the user's speakers.
    /// </summary>
    public static class AudioOutput
    {
        public static bool Silent { get; set; }
    }
}
