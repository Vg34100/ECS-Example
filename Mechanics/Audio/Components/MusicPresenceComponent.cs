using System.Collections.Generic;
using ECS_Base.Mechanics.Audio.Music;

namespace ECS_Base.Mechanics.Audio.Components
{
    /// <summary>
    /// World singleton written by a prototype (next to its <see cref="MusicCueComponent"/>): how present each named
    /// reactive layer should be (0..1), and whether reactive music is on at all. Read by
    /// <see cref="Systems.ProceduralMusicSystem"/>. The arrays are owned by the writer and reused every frame.
    /// </summary>
    public struct MusicPresenceComponent
    {
        public bool Enabled;
        public string[] Keys;
        public float[] Levels;
        /// <summary>Gain of quantized one-shots (e.g. lower under a boss track).</summary>
        public float OneShotGain;

        public MusicPresenceComponent(bool enabled, string[] keys, float[] levels, float oneShotGain = 1f)
        {
            Enabled = enabled; Keys = keys; Levels = levels; OneShotGain = oneShotGain;
        }
    }

    /// <summary>
    /// Musical one-shot requests raised this frame (kill plucks, shot ticks). <see cref="Systems.ProceduralMusicSystem"/>
    /// forwards them to the player, which quantizes them to the beat grid, then clears the list.
    /// </summary>
    public struct MusicOneShotQueueComponent
    {
        public List<MusicOneShotRequest> Pending;

        public MusicOneShotQueueComponent(List<MusicOneShotRequest> pending) { Pending = pending; }
    }
}
