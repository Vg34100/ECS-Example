using System.Collections.Generic;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.TopDown.Data;

namespace ECS_Base.GameConfigs
{
    /// <summary>
    /// <c>--render-music</c> for the side games, looked up by config name (their configs need not implement
    /// <see cref="IMusicShowcase"/>). Takes precedence over a config's own showcase so every side game renders one full
    /// pass of each track.
    /// </summary>
    public static class MusicShowcases
    {
        public static IMusicShowcase For(string configName)
        {
            switch (configName?.ToUpperInvariant())
            {
                case "HIGHPINE": return new MusicShowcaseSet(HikeMusic.All, HikeMusic.Showcase());
                case "GARDEN CREW": return new MusicShowcaseSet(GardenMusic.All, GardenMusic.Showcase());
                case "PIP & MOTE": return new MusicShowcaseSet(new List<MusicTrack>(PipMusic.All()), PipMusic.Showcase());
                case "THORNVALE": return new MusicShowcaseSet(TdMusicTracks.All, TdMusicTracks.Showcase());
                default: return null;
            }
        }
    }
}
