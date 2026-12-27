using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.Audio.UiSounds;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Round 1 (2026-12-27) offline renders for listening (<c>--render-music &lt;dir&gt;</c>): the jingles by group, the
    /// same jingle over three tracks in three keys, and the UI sound family in order.
    /// </summary>
    public static class VectorAudioShowcase
    {
        private const int Rate = MusicTrack.SampleRate;

        /// <summary>The UI demo's order (also its caption list).</summary>
        public static readonly (UiSound sound, float value, string caption)[] UiDemo =
        {
            (UiSound.Move, -1f, "MOVE (x3, the rate limit lets a fast sweep through)"), (UiSound.Move, -1f, null), (UiSound.Move, -1f, null),
            (UiSound.Confirm, -1f, "CONFIRM"), (UiSound.Back, -1f, "BACK"), (UiSound.Open, -1f, "OPEN (pause)"), (UiSound.Close, -1f, "CLOSE (resume)"),
            (UiSound.Tab, -1f, "TAB"), (UiSound.Toggle, 0f, "TOGGLE / SLIDER DOWN"), (UiSound.Toggle, 1f, "TOGGLE / SLIDER UP"),
            (UiSound.Equip, -1f, "EQUIP"), (UiSound.Purchase, -1f, "PURCHASE"), (UiSound.Locked, -1f, "LOCKED"), (UiSound.Error, -1f, "ERROR"),
        };

        public static void RenderExtras(string directory, string filter)
        {
            Directory.CreateDirectory(directory);
            bool Want(string file) => string.IsNullOrEmpty(filter) || file.Contains(filter);
            var jingles = VectorMusicTracks.Jingles.ToDictionary(j => j.Name);
            RenderedJingle J(JingleKind kind, MusicKey key) => MusicJingleRenderer.Render(jingles[kind.ToString()], key);

            var a = MusicKey.Of("A");
            if (Want("vector-r1-jingles-arcade.wav"))
                Write(directory, "vector-r1-jingles-arcade.wav", Sequence(new[] { JingleKind.WaveClear, JingleKind.LevelUp, JingleKind.BossIntro, JingleKind.BossDefeated, JingleKind.RunOver, JingleKind.NewBest }
                    .Select(k => (J(k, a).Samples, jingles[k.ToString()].Gain)), 1.0));
            if (Want("vector-r1-jingles-story.wav"))
                Write(directory, "vector-r1-jingles-story.wav", Sequence(new[]
                {
                    (J(JingleKind.MissionComplete, VectorMusicTracks.KeyOf(VectorMusicTracks.Act1)).Samples, jingles[nameof(JingleKind.MissionComplete)].Gain),
                    (J(JingleKind.MissionFailed, VectorMusicTracks.KeyOf(VectorMusicTracks.Act2)).Samples, jingles[nameof(JingleKind.MissionFailed)].Gain),
                    (J(JingleKind.ActComplete, VectorMusicTracks.KeyOf(VectorMusicTracks.Act3)).Samples, jingles[nameof(JingleKind.ActComplete)].Gain),
                }, 1.2));
            if (Want("vector-r1-jingle-unlock.wav"))
                Write(directory, "vector-r1-jingle-unlock.wav", Sequence(new[]
                {
                    (J(JingleKind.Unlock, a).Samples, jingles[nameof(JingleKind.Unlock)].Gain),
                    (J(JingleKind.Unlock, VectorMusicTracks.KeyOf(VectorMusicTracks.Neon)).Samples, jingles[nameof(JingleKind.Unlock)].Gain),
                }, 1.0));
            if (Want("vector-r1-jingles-in-key.wav")) Write(directory, "vector-r1-jingles-in-key.wav", InKeyDemo(jingles));
            if (Want("vector-r1-ui-sounds.wav"))
            {
                var set = new UiSoundSet(VectorMusicTracks.UiSoundDefinitions);
                var parts = UiDemo.Select(d => (Pitched(set.Render(d.sound), set.Definition(d.sound).ValuePitch, d.value), set.Definition(d.sound).Gain)).ToList();
                Write(directory, "vector-r1-ui-sounds.wav", Sequence(parts, .45, lead: .5));
            }
        }

        /// <summary>
        /// The LEVEL UP jingle three times, each over a different track in its own key (GRID RUN in A minor, NEON DRIVE in
        /// F# minor, FIRST LIGHT in G major), with the music ducked under it as in the game.
        /// </summary>
        private static float[] InKeyDemo(Dictionary<string, MusicJingle> jingles)
        {
            string[] tracks = { VectorMusicTracks.Combat, VectorMusicTracks.Neon, VectorMusicTracks.Act1 };
            const double slot = 9, jingleAt = 5;
            var defs = VectorMusicTracks.Everything.Where(t => tracks.Contains(t.Name)).ToList();
            var rendered = defs.AsParallel().Select(MusicRenderer.Render).ToList();
            var render = new MusicShowcaseRender
            {
                FileName = "in-key", Seconds = slot * tracks.Length,
                Cues = tracks.Select((t, i) => new MusicCue(i * slot, t, .5f)).ToArray(),
            };
            var level = jingles[nameof(JingleKind.LevelUp)];
            var duck = new float[(int)Math.Round(render.Seconds * Rate)];
            for (int i = 0; i < duck.Length; i++) duck[i] = 1f;
            for (int i = 0; i < tracks.Length; i++)
            {
                var jingle = MusicJingleRenderer.Render(level, VectorMusicTracks.KeyOf(tracks[i]));
                int at = (int)((i * slot + jingleAt) * Rate);
                // Same envelope as JinglePlayer.MusicDuck: duck over the phrase, then back over DuckReleaseSeconds.
                double phrase = Math.Max(.3, jingle.Seconds - Math.Min(level.TailSeconds, jingle.Seconds * .5));
                int end = at + (int)(phrase * Rate), release = (int)(JinglePlayer.DuckReleaseSeconds * Rate);
                for (int f = at; f < Math.Min(duck.Length, end + release); f++)
                    duck[f] = f < end ? level.Duck : level.Duck + (1 - level.Duck) * (f - end) / (float)release;
            }
            return Ducked(rendered, render, duck, tracks, jingles, slot, jingleAt);
        }

        private static float[] Ducked(List<RenderedTrack> rendered, MusicShowcaseRender render, float[] duck, string[] tracks,
            Dictionary<string, MusicJingle> jingles, double slot, double jingleAt)
        {
            var bed = MusicShowcase.Mix(rendered, render);
            // The game plays music on a .6 bus under jingles at .85 (VectorAudioService).
            for (int f = 0; f < duck.Length && f * 2 + 1 < bed.Length; f++) { bed[f * 2] *= duck[f] * .6f; bed[f * 2 + 1] *= duck[f] * .6f; }
            var level = jingles[nameof(JingleKind.LevelUp)];
            for (int i = 0; i < tracks.Length; i++)
            {
                var jingle = MusicJingleRenderer.Render(level, VectorMusicTracks.KeyOf(tracks[i]));
                Overlay(bed, jingle.Samples, (int)((i * slot + jingleAt) * Rate), level.Gain * .85f);
            }
            return bed;
        }

        private static void Overlay(float[] dst, float[] src, int atFrame, float gain)
        {
            for (int i = 0; i < src.Length; i++)
            {
                int k = atFrame * 2 + i;
                if (k >= dst.Length) break;
                dst[k] += src[i] * gain;
            }
        }

        /// <summary>A sound resampled to the pitch a 0..1 value gives it (the game uses SoundEffect pitch for this).</summary>
        private static float[] Pitched(float[] src, float valuePitch, float value)
        {
            if (value < 0f || valuePitch == 0f) return src;
            double ratio = Math.Pow(2, (Math.Clamp(value, 0f, 1f) * 2 - 1) * valuePitch);
            int frames = (int)(src.Length / 2 / ratio);
            var dst = new float[frames * 2];
            for (int f = 0; f < frames; f++)
            {
                double s = f * ratio; int i = (int)s; double t = s - i;
                for (int c = 0; c < 2; c++)
                {
                    float x0 = i * 2 + c < src.Length ? src[i * 2 + c] : 0f, x1 = (i + 1) * 2 + c < src.Length ? src[(i + 1) * 2 + c] : 0f;
                    dst[f * 2 + c] = (float)(x0 + (x1 - x0) * t);
                }
            }
            return dst;
        }

        /// <summary>Clips one after another with <paramref name="gap"/> seconds of silence between them.</summary>
        private static float[] Sequence(IEnumerable<(float[] samples, float gain)> parts, double gap, double lead = .3)
        {
            var list = parts.ToList();
            int total = (int)(lead * Rate) * 2 + list.Sum(p => p.samples.Length + (int)(gap * Rate) * 2);
            var output = new float[total];
            int at = (int)(lead * Rate);
            foreach (var (samples, gain) in list)
            {
                Overlay(output, samples, at, gain);
                at += samples.Length / 2 + (int)(gap * Rate);
            }
            return output;
        }

        private static void Write(string directory, string file, float[] samples)
        {
            for (int i = 0; i < samples.Length; i++) samples[i] = MusicMixer.SoftClip(samples[i]);
            string path = Path.Combine(directory, file);
            MusicShowcase.WriteWav(path, samples, samples.Length / 2);
            MusicShowcase.Measure(samples, out float peak, out float rms);
            Console.WriteLine($"[audio] wrote {file}: {samples.Length / 2 / (double)Rate:0.00}s peak {MusicShowcase.Db(peak):0.0} dBFS, rms {MusicShowcase.Db(rms):0.0} dBFS");
        }
    }
}
