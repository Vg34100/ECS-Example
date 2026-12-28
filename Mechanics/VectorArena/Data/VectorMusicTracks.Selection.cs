using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Round 1 (2026-12-27): which track plays where, each track's key (for jingles), and the new tracks' showcase renders.
    /// The 3 original tracks (<see cref="All"/>) render at startup; the 9 new ones (<see cref="Extra"/>) render lazily.
    /// </summary>
    public static partial class VectorMusicTracks
    {
        private static IReadOnlyList<MusicTrack> _extra;
        /// <summary>The round-1 tracks, rendered on demand (ProceduralMusicPlayer.AddLazy).</summary>
        public static IReadOnlyList<MusicTrack> Extra => _extra ??= new[]
        {
            CreateNeon(), CreateOverclock(), CreateRedline(),
            CreateAct1(), CreateAct2(), CreateAct3(),
            CreateBossHive(), CreateBossMind(), CreateBossChorus(),
        };

        /// <summary>Every VECTOR track: the startup three, then the lazy ones.</summary>
        public static IReadOnlyList<MusicTrack> Everything => All.Concat(Extra).ToArray();

        /// <summary>Arcade tracks in rotation order: GRID RUN for waves 1-5, then the next one after every boss.</summary>
        public static readonly string[] ArcadeRotation = { Combat, Neon, Overclock, Redline };
        /// <summary>Waves per Arcade band (a boss closes each band).</summary>
        public const int WavesPerBand = 5;

        /// <summary>Arcade track for a wave: 1-5 GRID RUN, 6-10 NEON DRIVE, 11-15 OVERCLOCK, 16-20 REDLINE, then round again.</summary>
        public static string ArcadeTrackFor(int wave)
        {
            int band = Math.Max(0, wave - 1) / WavesPerBand;
            return ArcadeRotation[band % ArcadeRotation.Length];
        }

        /// <summary>Story theme of an act (1-3); anything else gets GRID RUN.</summary>
        public static string StoryTrackFor(int act) => act switch { 1 => Act1, 2 => Act2, 3 => Act3, _ => Combat };

        /// <summary>Boss theme by family: eye and king OVERSEER, worm and insect HIVE, brain MIND, Chorus CHORUS.</summary>
        public static string BossTrackFor(ArenaBossKind kind) => kind switch
        {
            ArenaBossKind.Worm or ArenaBossKind.Insect => BossHive,
            ArenaBossKind.Brain or ArenaBossKind.Echo => BossMind,
            ArenaBossKind.Chorus => BossChorus,
            ArenaBossKind.Architect or ArenaBossKind.Firewall or ArenaBossKind.PrismQueen => BossFinale, // vr2-finale
            _ => Boss,
        };

        public static bool IsBossTrack(string track) => track == Boss || track == BossHive || track == BossMind || track == BossChorus || track == BossFinale;

        /// <summary>Tracks that carry the 7 reactive layers (Arcade rotation and act themes).</summary>
        public static bool IsReactiveTrack(string track) => Array.IndexOf(ArcadeRotation, track) >= 0 || track == Act1 || track == Act2 || track == Act3
            || track == LowLight || track == Fallout || track == Pressure; // vr2 sector tracks

        /// <summary>What plays while a lazy track is still rendering: a startup track of the same kind.</summary>
        public static string FallbackFor(string track) => track == null ? null : IsBossTrack(track) ? Boss : track == Home ? Home : Combat;

        /// <summary>Key of each track (jingles play in it).</summary>
        public static MusicKey KeyOf(string track) => track switch
        {
            Home => MusicKey.Of("D"),
            Combat => MusicKey.Of("A"),
            Boss => MusicKey.Of("E"),
            Neon => MusicKey.Of("F#"),
            Overclock => MusicKey.Of("C"),
            Redline => MusicKey.Of("G"),
            Act1 => MusicKey.Of("G", minor: false),
            Act2 => MusicKey.Of("B"),
            Act3 => MusicKey.Of("C#"),
            BossHive => MusicKey.Of("D"),
            BossMind => MusicKey.Of("F"),
            BossChorus => MusicKey.Of("C#"),
            LowLight => MusicKey.Of("D"),
            Fallout => MusicKey.Of("E"),
            Pressure => MusicKey.Of("Bb"),
            BossFinale => MusicKey.Of("D"),
            _ => MusicKey.Of("A"),
        };

        /// <summary>Plain-text titles (render file names, docs).</summary>
        public static string TitleOf(string track) => track switch
        {
            Home => "STANDBY", Combat => "GRID RUN", Boss => "OVERSEER", Neon => "NEON DRIVE", Overclock => "OVERCLOCK", Redline => "REDLINE",
            Act1 => "FIRST LIGHT", Act2 => "DARK SECTOR", Act3 => "THE CHORUS", BossHive => "HIVE", BossMind => "MIND", BossChorus => "CHORUS",
            LowLight => "LOW LIGHT", Fallout => "FALLOUT", Pressure => "PRESSURE", BossFinale => "THE LAST WAVE",
            _ => track?.ToUpperInvariant(),
        };

        /// <summary>
        /// One render per new track: a full pass plus the start again, intensity climbing in three steps so every stem is
        /// heard (reactive layers off: the plain arrangement).
        /// </summary>
        public static IEnumerable<MusicShowcaseRender> ExtraShowcase()
        {
            foreach (var track in Extra)
            {
                double loop = track.LoopFrames / (double)MusicTrack.SampleRate;
                bool boss = IsBossTrack(track.Name);
                float[] steps = boss ? new[] { 0f, .45f, .8f } : new[] { .15f, .5f, 1f };
                yield return new MusicShowcaseRender
                {
                    FileName = $"vector-r1-{track.Name}.wav",
                    Seconds = loop + 4,
                    Cues = new[] { new MusicCue(0, track.Name, steps[0]), new MusicCue(loop * .33, track.Name, steps[1]), new MusicCue(loop * .66, track.Name, steps[2]) },
                };
            }
            yield return KillStreakRender("vector-r1-killstreak.wav");
        }

        /// <summary>
        /// The kill streak over GRID RUN (reactive on, no layers): a 6-kill chain, a pause that resets it, a long 24-kill
        /// chain that reaches the top and rocks there (accent every 10th), then a fast burst that the voice cap thins.
        /// </summary>
        public static MusicShowcaseRender KillStreakRender(string fileName)
        {
            var shots = new List<MusicOneShotCue>();
            var streak = new MusicStreak();
            void Kill(double at)
            {
                var note = streak.Register(at, VectorReactiveMusic.StreakRules);
                shots.Add(new MusicOneShotCue(at, VectorReactiveMusic.StreakRequest(note)));
            }
            for (int k = 0; k < 6; k++) Kill(1.0 + k * .45);
            for (int k = 0; k < 24; k++) Kill(7.0 + k * .38);
            for (int k = 0; k < 10; k++) Kill(19.0 + k * .07);
            return new MusicShowcaseRender
            {
                FileName = fileName, Seconds = 23,
                Cues = new[] { new MusicCue(0, Combat, .2f) },
                PresenceEnabled = true, Presence = Array.Empty<MusicPresenceCue>(), OneShots = shots.ToArray(),
            };
        }
    }
}
