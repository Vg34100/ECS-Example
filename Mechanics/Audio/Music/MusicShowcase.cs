using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>One timed instruction of an offline showcase render: at <see cref="At"/> seconds play a track at an intensity.</summary>
    public readonly struct MusicCue
    {
        public readonly double At;
        public readonly string Track;
        public readonly float Intensity;
        public MusicCue(double at, string track, float intensity) { At = at; Track = track; Intensity = intensity; }
    }

    /// <summary>At <see cref="At"/> seconds set the presence level of a reactive layer.</summary>
    public readonly struct MusicPresenceCue
    {
        public readonly double At;
        public readonly string Key;
        public readonly float Level;
        public MusicPresenceCue(double at, string key, float level) { At = at; Key = key; Level = level; }
    }

    /// <summary>At <see cref="At"/> seconds a game event asks for a quantized one-shot note.</summary>
    public readonly struct MusicOneShotCue
    {
        public readonly double At;
        public readonly MusicOneShotRequest Request;
        /// <summary>One-shot gain at that moment (e.g. ducked under a boss).</summary>
        public readonly float Gain;
        public MusicOneShotCue(double at, MusicOneShotRequest request, float gain = 1f) { At = at; Request = request; Gain = gain; }
    }

    /// <summary>A WAV file to produce: a list of cues mixed for <see cref="Seconds"/> seconds.</summary>
    public sealed class MusicShowcaseRender
    {
        public string FileName;
        public double Seconds;
        public MusicCue[] Cues;
        /// <summary>Reactive layers on (presence cues and one-shots apply) or off (plain arrangement).</summary>
        public bool PresenceEnabled;
        public MusicPresenceCue[] Presence;
        public MusicOneShotCue[] OneShots;
        /// <summary>Optional override of <see cref="MusicMixer.PresenceExitBeats"/> / exit fade (e.g. a quick layer tour).</summary>
        public int? PresenceExitBeats;
        public float? PresenceExitFadeBeats;

        /// <summary>One full pass of a track plus <paramref name="tailSeconds"/> of its start again (so the loop seam is heard).</summary>
        public static MusicShowcaseRender Once(string fileName, MusicTrack track, float intensity, double tailSeconds = 6) =>
            new MusicShowcaseRender { FileName = fileName, Seconds = track.LoopFrames / (double)MusicTrack.SampleRate + tailSeconds, Cues = new[] { new MusicCue(0, track.Name, intensity) } };

        /// <summary>One track at a fixed intensity for <paramref name="loops"/> loops (the seams are audible in the middle).</summary>
        public static MusicShowcaseRender Loop(string fileName, MusicTrack track, float intensity, int loops = 2) =>
            new MusicShowcaseRender { FileName = fileName, Seconds = track.LoopFrames * loops / (double)MusicTrack.SampleRate, Cues = new[] { new MusicCue(0, track.Name, intensity) } };
    }

    /// <summary>A plain list of tracks and showcase renders (for games whose config does not implement <see cref="IMusicShowcase"/>).</summary>
    public sealed class MusicShowcaseSet : IMusicShowcase
    {
        public IReadOnlyList<MusicTrack> MusicTracks { get; }
        public IReadOnlyList<MusicShowcaseRender> MusicShowcase { get; }

        public MusicShowcaseSet(IReadOnlyList<MusicTrack> tracks, IReadOnlyList<MusicShowcaseRender> renders = null)
        {
            MusicTracks = tracks;
            MusicShowcase = renders ?? tracks.Select(t => MusicShowcaseRender.Once(t.Name + ".wav", t, 1f)).ToArray();
        }
    }

    /// <summary>A prototype that can render its music to files (<c>--render-music &lt;dir&gt;</c>).</summary>
    public interface IMusicShowcase
    {
        IReadOnlyList<MusicTrack> MusicTracks { get; }
        IReadOnlyList<MusicShowcaseRender> MusicShowcase { get; }
        /// <summary>Quantized one-shots used by the showcase timelines (optional).</summary>
        IReadOnlyList<MusicOneShot> MusicOneShots => Array.Empty<MusicOneShot>();
    }

    /// <summary>A game that also renders non-track audio (jingles, UI sounds, demos) on <c>--render-music</c> (2026-12-27).</summary>
    public interface IAudioExtrasShowcase
    {
        /// <param name="filter">Only files whose name contains this text (null = all).</param>
        void RenderAudioExtras(string directory, string filter);
    }

    /// <summary>Offline rendering to 16-bit stereo WAV through the same <see cref="MusicMixer"/> the game uses.</summary>
    public static class MusicShowcase
    {
        /// <param name="filter">Only renders whose file name contains this text (null = all).</param>
        public static void RenderAll(IMusicShowcase source, string outputDirectory, string filter = null)
        {
            Directory.CreateDirectory(outputDirectory);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var rendered = new RenderedTrack[source.MusicTracks.Count];
            // At most 4 at once: a dozen long tracks rendering together need several GB of float scratch.
            Parallel.For(0, rendered.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) }, i => rendered[i] = MusicRenderer.Render(source.MusicTracks[i]));
            Console.WriteLine($"[music] rendered {rendered.Length} tracks in {watch.Elapsed.TotalSeconds:0.00}s (parallel), " +
                $"{rendered.Sum(r => r.MemoryBytes) / (1024.0 * 1024.0):0.0} MB of PCM");
            foreach (var track in rendered)
                Console.WriteLine($"[music]   {track.Name}: {track.LoopSeconds:0.00}s loop, {track.Stems.Length} stems, seam jump {SeamJump(track):0.0000}, normalize x{track.NormalizationGain:0.000}");

            var oneShots = source.MusicOneShots.Select(MusicRenderer.RenderOneShot).ToArray();
            foreach (var o in oneShots) Console.WriteLine($"[music]   one-shot {o.Name}: {o.MemoryBytes / 1024.0:0} KB");

            foreach (var render in source.MusicShowcase)
            {
                if (!string.IsNullOrEmpty(filter) && !render.FileName.Contains(filter)) continue;
                var mix = Mix(rendered, render, oneShots);
                string path = Path.Combine(outputDirectory, render.FileName);
                int frames = mix.Length / 2;
                WriteWav(path, mix, frames);
                Measure(mix, out float peak, out float rms);
                Console.WriteLine($"[music] wrote {render.FileName}: {frames / (double)MusicTrack.SampleRate:0.00}s peak {Db(peak):0.0} dBFS, rms {Db(rms):0.0} dBFS");
            }
        }

        /// <summary>Mixes a showcase render with a fresh mixer (crossfades and stem fades included).</summary>
        public static float[] Mix(IEnumerable<RenderedTrack> tracks, MusicShowcaseRender render, IEnumerable<RenderedOneShot> oneShots = null)
        {
            var mixer = new MusicMixer();
            foreach (var t in tracks) mixer.Register(t);
            foreach (var shot in oneShots ?? Array.Empty<RenderedOneShot>()) mixer.RegisterOneShot(shot);
            mixer.PresenceEnabled = render.PresenceEnabled;
            if (render.PresenceExitBeats.HasValue) mixer.PresenceExitBeats = render.PresenceExitBeats.Value;
            if (render.PresenceExitFadeBeats.HasValue) mixer.PresenceExitFadeBeats = render.PresenceExitFadeBeats.Value;
            int total = (int)Math.Round(render.Seconds * MusicTrack.SampleRate);
            var output = new float[total * 2];
            var block = new float[1024 * 2];
            var cues = render.Cues.OrderBy(c => c.At).ToArray();
            var presence = (render.Presence ?? Array.Empty<MusicPresenceCue>()).OrderBy(c => c.At).ToArray();
            var shots = (render.OneShots ?? Array.Empty<MusicOneShotCue>()).OrderBy(c => c.At).ToArray();
            int cue = 0, p = 0, o = 0;
            int frame = 0;
            static int FrameOf(double at) => (int)(at * MusicTrack.SampleRate);
            while (frame < total)
            {
                while (cue < cues.Length && FrameOf(cues[cue].At) <= frame)
                {
                    mixer.Intensity = cues[cue].Intensity;
                    mixer.Play(cues[cue].Track, frame == 0 ? 0f : -1f);
                    cue++;
                }
                while (p < presence.Length && FrameOf(presence[p].At) <= frame)
                {
                    if (render.PresenceEnabled) mixer.SetPresence(presence[p].Key, presence[p].Level);
                    p++;
                }
                while (o < shots.Length && FrameOf(shots[o].At) <= frame)
                {
                    if (render.PresenceEnabled) { mixer.OneShotGain = shots[o].Gain; mixer.Trigger(shots[o].Request); }
                    o++;
                }
                int frames = Math.Min(1024, total - frame);
                int next = int.MaxValue;
                if (cue < cues.Length) next = Math.Min(next, FrameOf(cues[cue].At));
                if (p < presence.Length) next = Math.Min(next, FrameOf(presence[p].At));
                if (o < shots.Length) next = Math.Min(next, FrameOf(shots[o].At));
                if (next != int.MaxValue) frames = Math.Max(1, Math.Min(frames, next - frame));
                mixer.Mix(block, frames);
                Array.Copy(block, 0, output, frame * 2, frames * 2);
                frame += frames;
            }
            return output;
        }

        /// <summary>Largest jump between the last and first frame of a loop (all stems at full gain).</summary>
        public static float SeamJump(RenderedTrack track)
        {
            int last = track.LoopFrames - 1;
            float jump = 0f;
            for (int ch = 0; ch < 2; ch++)
            {
                float a = 0f, b = 0f;
                foreach (var stem in track.StemSamples) { a += stem[last * 2 + ch]; b += stem[ch]; }
                jump = Math.Max(jump, Math.Abs(a - b) / 32767f);
            }
            return jump;
        }

        public static void Measure(float[] interleaved, out float peak, out float rms)
        {
            peak = 0f; double sum = 0;
            foreach (float x in interleaved) { peak = Math.Max(peak, Math.Abs(x)); sum += x * x; }
            rms = interleaved.Length == 0 ? 0f : (float)Math.Sqrt(sum / interleaved.Length);
        }

        public static double Db(float x) => x <= 1e-9f ? -180.0 : 20.0 * Math.Log10(x);

        public static void WriteWav(string path, float[] interleaved, int frames)
        {
            int dataBytes = frames * 4;
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
            using var writer = new BinaryWriter(stream, Encoding.ASCII);
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + dataBytes);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);          // PCM
            writer.Write((short)2);          // stereo
            writer.Write(MusicTrack.SampleRate);
            writer.Write(MusicTrack.SampleRate * 4);
            writer.Write((short)4);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataBytes);
            var bytes = new byte[dataBytes];
            ProceduralMusicPlayer.ToPcm16(interleaved, bytes, frames * 2);
            writer.Write(bytes);
        }
    }
}
