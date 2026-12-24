using System;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>A track rendered to 16-bit stereo PCM: one interleaved buffer per stem, all exactly one loop long.</summary>
    public sealed class RenderedTrack
    {
        public string Name { get; }
        public int LoopFrames { get; }
        public MusicStem[] Stems { get; }
        /// <summary>Interleaved L/R samples, <see cref="LoopFrames"/> * 2 per stem.</summary>
        public short[][] StemSamples { get; }
        /// <summary>Gain applied to reach the track's target peak (diagnostics).</summary>
        public float NormalizationGain { get; }

        /// <summary>Exact frames per sequencer step (steps tile the loop).</summary>
        public double FramesPerStep { get; }
        public int StepsPerBeat { get; }
        public int BeatsPerBar { get; }
        public MusicHarmony Harmony { get; }
        public double FramesPerBeat => FramesPerStep * StepsPerBeat;
        public double FramesPerBar => FramesPerBeat * BeatsPerBar;
        public int BeatCount => (int)Math.Round(LoopFrames / FramesPerBeat);

        public RenderedTrack(string name, int loopFrames, MusicStem[] stems, short[][] stemSamples, float normalizationGain,
            double framesPerStep = 0, int stepsPerBeat = 4, int beatsPerBar = 4, MusicHarmony harmony = null)
        {
            Name = name; LoopFrames = loopFrames; Stems = stems; StemSamples = stemSamples; NormalizationGain = normalizationGain;
            StepsPerBeat = Math.Max(1, stepsPerBeat); BeatsPerBar = Math.Max(1, beatsPerBar);
            FramesPerStep = framesPerStep > 0 ? framesPerStep : loopFrames / (double)(StepsPerBeat * BeatsPerBar);
            Harmony = harmony;
        }

        /// <summary>Loop frame where beat <paramref name="beat"/> starts.</summary>
        public int BeatFrame(int beat) => (int)Math.Round(beat * FramesPerBeat);

        public double LoopSeconds => LoopFrames / (double)MusicTrack.SampleRate;
        public long MemoryBytes { get { long total = 0; foreach (var s in StemSamples) total += s.LongLength * 2; return total; } }
    }

    /// <summary>
    /// Offline renderer: synthesizes every note of a <see cref="MusicTrack"/> into circular stem buffers one loop long.
    /// Notes (and delay repeats) that ring past the loop end wrap onto its start, so the loop is periodic by
    /// construction and has no seam. Deterministic: noise and oscillator phases are seeded from layer/note indexes.
    /// </summary>
    public static partial class MusicRenderer
    {
        private const int SampleRate = MusicTrack.SampleRate;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
        public static RenderedTrack Render(MusicTrack track)
        {
            int loop = track.LoopFrames;
            int stemCount = Math.Max(1, track.Stems.Count);
            var left = new float[stemCount][];
            var right = new float[stemCount][];
            var send = new float[stemCount][];
            var reverbSend = new float[stemCount][];
            for (int s = 0; s < stemCount; s++) { left[s] = new float[loop]; right[s] = new float[loop]; }
            for (int s = 0; s < stemCount; s++)
                if (track.Layers.Exists(l => l.DelaySend > 0f && Math.Clamp(l.Stem, 0, stemCount - 1) == s)) send[s] = new float[loop];
            if (track.ReverbMix > 0f)
                for (int s = 0; s < stemCount; s++)
                    if (track.Layers.Exists(l => l.ReverbSend > 0f && Math.Clamp(l.Stem, 0, stemCount - 1) == s)) reverbSend[s] = new float[loop];

            double framesPerStep = track.FramesPerStep;
            float[] pumpShape = null;
            for (int li = 0; li < track.Layers.Count; li++)
            {
                var layer = track.Layers[li];
                int stem = Math.Clamp(layer.Stem, 0, stemCount - 1);
                if (layer.Pump > 0f && pumpShape == null) pumpShape = PumpShape(track);
                for (int ni = 0; ni < layer.Notes.Count; ni++)
                {
                    var note = layer.Notes[ni];
                    double step = note.Step + (note.Step % 2 == 1 ? track.Swing : 0f);
                    int start = Mod((int)Math.Round(step * framesPerStep), loop);
                    int gate = Math.Max(1, (int)Math.Round(note.Length * framesPerStep));
                    uint seed = Hash((uint)(li * 7919 + 17), (uint)ni);
                    var voice = new VoiceTarget(left[stem], right[stem], send[stem], start, loop, layer.Pan, layer.DelaySend,
                        layer.Pump > 0f ? pumpShape : null, layer.Pump, reverbSend[stem], layer.ReverbSend);
                    if (layer.Drum.HasValue) RenderDrum(layer.Drum.Value, note, layer.Gain, seed, voice);
                    else if (layer.Patch != null) RenderSynth(layer.Patch, note, gate, layer.Gain, seed, voice);
                }
            }

            for (int s = 0; s < stemCount; s++) if (send[s] != null) ApplyDelay(track, left[s], right[s], send[s]);
            for (int s = 0; s < stemCount; s++) if (reverbSend[s] != null) ApplyReverb(track, left[s], right[s], reverbSend[s]);

            // Normalize the full mix (every stem at full gain) to the target peak.
            float peak = 0f;
            for (int i = 0; i < loop; i++)
            {
                float l = 0f, r = 0f;
                for (int s = 0; s < stemCount; s++) { l += left[s][i]; r += right[s][i]; }
                peak = Math.Max(peak, Math.Max(Math.Abs(l), Math.Abs(r)));
            }
            float gain = peak > 1e-6f ? track.TargetPeak / peak : 1f;

            var stems = new short[stemCount][];
            for (int s = 0; s < stemCount; s++)
            {
                var pcm = new short[loop * 2];
                for (int i = 0; i < loop; i++)
                {
                    pcm[i * 2] = ToShort(left[s][i] * gain);
                    pcm[i * 2 + 1] = ToShort(right[s][i] * gain);
                }
                stems[s] = pcm;
            }
            var stemDefs = track.Stems.Count > 0 ? track.Stems.ToArray() : new[] { new MusicStem("main") };
            return new RenderedTrack(track.Name, loop, stemDefs, stems, gain, framesPerStep, track.StepsPerBeat, track.BeatsPerBar, track.Harmony);
        }

        /// <summary>Renders <paramref name="oneShot"/> once per pitch of its range (velocity 1, unity gain: the mixer applies both).</summary>
        public static RenderedOneShot RenderOneShot(MusicOneShot oneShot)
        {
            int low = oneShot.LowestPitch, high = Math.Max(low, oneShot.HighestPitch);
            var patch = oneShot.Patch ?? new SynthPatch();
            int gate = Math.Max(1, (int)Math.Round(oneShot.NoteSeconds * SampleRate));
            int frames = gate + Math.Max(16, (int)(patch.Release * SampleRate)) + 16;
            var notes = new float[high - low + 1][];
            for (int pitch = low; pitch <= high; pitch++)
            {
                var l = new float[frames];
                var r = new float[frames];
                var target = new VoiceTarget(l, r, null, 0, frames, oneShot.Pan, 0f, null, 0f);
                RenderSynth(patch, new MusicNote(0, 1, pitch, 1f), gate, 1f, Hash(0xA11CEu, (uint)pitch), target);
                // Trim the silent tail so the voice frees as soon as it is inaudible.
                int length = frames;
                while (length > 1 && Math.Abs(l[length - 1]) < 1e-5f && Math.Abs(r[length - 1]) < 1e-5f) length--;
                var pcm = new float[length * 2];
                for (int i = 0; i < length; i++) { pcm[i * 2] = l[i]; pcm[i * 2 + 1] = r[i]; }
                notes[pitch - low] = pcm;
            }
            return new RenderedOneShot(oneShot, notes);
        }

        /// <summary>Per-frame duck shape: 0 -> 1 over 5 ms at each beat, then exponential recovery.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
        private static float[] PumpShape(MusicTrack track)
        {
            int loop = track.LoopFrames;
            var shape = new float[loop];
            double framesPerBeat = track.FramesPerStep * track.StepsPerBeat;
            float attack = .005f * SampleRate, release = Math.Max(.01f, track.PumpRelease) * SampleRate;
            for (int i = 0; i < loop; i++)
            {
                float t = (float)(i - Math.Floor(i / framesPerBeat) * framesPerBeat);
                shape[i] = t < attack ? t / attack : MathF.Exp(-(t - attack) / release);
            }
            return shape;
        }

        private static short ToShort(float x) => (short)Math.Clamp((int)MathF.Round(x * 32767f), -32767, 32767);

        private static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }

        private static uint Hash(uint a, uint b)
        {
            uint h = a * 0x9E3779B1u ^ (b + 0x7F4A7C15u + (a << 6) + (a >> 2));
            h ^= h >> 16; h *= 0x85EBCA6Bu; h ^= h >> 13; h *= 0xC2B2AE35u; h ^= h >> 16;
            return h == 0 ? 1u : h;
        }

        /// <summary>Where a voice writes: circular stem buffers, a start frame, pan and delay send.</summary>
        private readonly struct VoiceTarget
        {
            private readonly float[] _l, _r, _send;
            private readonly int _start, _loop;
            private readonly float _gl, _gr, _sendAmount, _pumpDepth;
            private readonly float[] _pump;
            private readonly float[] _reverb;
            private readonly float _reverbAmount;

            public VoiceTarget(float[] l, float[] r, float[] send, int start, int loop, float pan, float sendAmount, float[] pump, float pumpDepth,
                float[] reverb = null, float reverbAmount = 0f)
            {
                _l = l; _r = r; _send = send; _start = start; _loop = loop; _sendAmount = sendAmount;
                _reverb = reverb; _reverbAmount = reverb != null ? reverbAmount : 0f;
                _pump = pump; _pumpDepth = Math.Clamp(pumpDepth, 0f, 1f);
                float angle = (Math.Clamp(pan, -1f, 1f) + 1f) * MathF.PI / 4f;
                // Constant power, scaled so centre is unity.
                _gl = MathF.Cos(angle) * MathF.Sqrt(2f);
                _gr = MathF.Sin(angle) * MathF.Sqrt(2f);
            }

            public int MaxFrames => _loop;

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public void Add(int frame, float l, float r)
            {
                int i = _start + frame;
                if (i >= _loop) i %= _loop;
                if (_pump != null) { float g = 1f - _pumpDepth * _pump[i]; l *= g; r *= g; }
                _l[i] += l * _gl;
                _r[i] += r * _gr;
                if (_sendAmount > 0f) _send[i] += (l + r) * .5f * _sendAmount;
                if (_reverbAmount > 0f) _reverb[i] += (l + r) * .5f * _reverbAmount;
            }
        }

        // ---------------------------------------------------------------- synth voices

        private struct Svf
        {
            private float _ic1, _ic2, _a1, _a2, _a3;

            public void Set(float cutoff, float resonance)
            {
                float fc = Math.Clamp(cutoff, 20f, SampleRate * .45f);
                float g = MathF.Tan(MathF.PI * fc / SampleRate);
                float k = 2f - 2f * Math.Clamp(resonance, 0f, .95f);
                _a1 = 1f / (1f + g * (g + k));
                _a2 = g * _a1;
                _a3 = g * _a2;
            }

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
            public float Low(float x)
            {
                float v3 = x - _ic2;
                float v1 = _a1 * _ic1 + _a2 * v3;
                float v2 = _ic2 + _a2 * _ic1 + _a3 * v3;
                _ic1 = 2f * v1 - _ic1;
                _ic2 = 2f * v2 - _ic2;
                return v2;
            }

            public float Band(float x)
            {
                float v3 = x - _ic2;
                float v1 = _a1 * _ic1 + _a2 * v3;
                float v2 = _ic2 + _a2 * _ic1 + _a3 * v3;
                _ic1 = 2f * v1 - _ic1;
                _ic2 = 2f * v2 - _ic2;
                return v1;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private static float PolyBlep(float t, float dt)
        {
            if (t < dt) { t /= dt; return t + t - t * t - 1f; }
            if (t > 1f - dt) { t = (t - 1f) / dt; return t * t + t + t + 1f; }
            return 0f;
        }

        private static float NextNoise(ref uint state)
        {
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            return (state & 0xFFFFFF) / (float)0x800000 - 1f;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
        private static void RenderSynth(SynthPatch p, MusicNote note, int gateFrames, float layerGain, uint seed, VoiceTarget target)
        {
            if (p.IsExtended) { RenderExtended(p, note, gateFrames, layerGain, seed, target); return; }
            int release = Math.Max(16, (int)(p.Release * SampleRate));
            int total = Math.Min(target.MaxFrames, gateFrames + release);
            int voices = Math.Clamp(p.Voices, 1, 7);
            float baseFreq = 440f * MathF.Pow(2f, (note.Pitch - 69) / 12f);
            float amp = note.Velocity * p.Gain * layerGain / MathF.Sqrt(voices);
            float attack = Math.Max(.002f, p.Attack) * SampleRate;
            float decay = Math.Max(.001f, p.Decay) * SampleRate;
            float sustain = Math.Clamp(p.Sustain, 0f, 1f);
            var wave = p.Wave;
            float pulseWidth = wave == SynthWave.Square ? .5f : Math.Clamp(p.PulseWidth, .05f, .95f);
            float cutoffBase = p.Cutoff, cutoffEnv = p.CutoffEnv, resonance = p.Resonance;
            float filterDecay = Math.Max(.005f, p.FilterDecay);
            float vibratoCents = p.VibratoCents, vibratoRate = p.VibratoRate, vibratoDelay = p.VibratoDelay;
            float subLevel = p.SubOctave * MathF.Sqrt(voices);
            bool driven = p.Drive > 0f;
            float drive = 1f + p.Drive * 4f;
            float driveNorm = driven ? 1f / MathF.Tanh(drive) : 1f;

            Span<float> phase = stackalloc float[voices];
            Span<float> ratio = stackalloc float[voices];
            Span<float> dt = stackalloc float[voices];
            Span<float> panL = stackalloc float[voices];
            Span<float> panR = stackalloc float[voices];
            uint noise = seed;
            for (int v = 0; v < voices; v++)
            {
                float spread = voices == 1 ? 0f : v / (float)(voices - 1) * 2f - 1f;
                ratio[v] = MathF.Pow(2f, p.DetuneCents * spread / 1200f) / SampleRate;
                phase[v] = (Hash(seed, (uint)v + 1) & 0xFFFF) / 65536f;
                float angle = (Math.Clamp(spread * p.StereoSpread, -1f, 1f) + 1f) * MathF.PI / 4f;
                panL[v] = MathF.Cos(angle) * MathF.Sqrt(2f);
                panR[v] = MathF.Sin(angle) * MathF.Sqrt(2f);
            }
            float subPhase = 0f, subDt = 0f;
            var filterL = new Svf();
            var filterR = new Svf();
            float releaseStartLevel = 0f;
            float invAttack = 1f / attack, invDecay = 1f / decay;
            float invRelease = 1f / Math.Max(1, total - gateFrames);
            const float CentsToRatio = 0.000577623f; // ln(2) / 1200

            for (int i = 0; i < total; i++)
            {
                // Envelope.
                float env;
                if (i < gateFrames)
                {
                    env = i < attack ? i * invAttack : i < attack + decay ? 1f - (1f - sustain) * ((i - attack) * invDecay) : sustain;
                    releaseStartLevel = env;
                }
                else
                {
                    env = releaseStartLevel * (1f - (i - gateFrames) * invRelease);
                    if (env <= 0f) break;
                }

                // Control rate (every 8 frames): filter cutoff, pitch (vibrato).
                if ((i & 7) == 0)
                {
                    float time = i / (float)SampleRate;
                    float cutoff = cutoffEnv != 0f ? cutoffBase + cutoffEnv * MathF.Exp(-time / filterDecay) : cutoffBase;
                    if (i == 0 || cutoffEnv != 0f)
                    {
                        filterL.Set(cutoff, resonance);
                        filterR.Set(cutoff, resonance);
                    }
                    float freq = baseFreq;
                    if (vibratoCents > 0f && time > vibratoDelay)
                    {
                        float depth = Math.Min(1f, (time - vibratoDelay) / .25f) * vibratoCents;
                        freq *= 1f + depth * CentsToRatio * MathF.Sin(2f * MathF.PI * vibratoRate * time);
                    }
                    for (int v = 0; v < voices; v++) dt[v] = freq * ratio[v];
                    subDt = freq * .5f / SampleRate;
                }

                float l = 0f, r = 0f;
                for (int v = 0; v < voices; v++)
                {
                    float t = phase[v], d = dt[v];
                    float s;
                    switch (wave)
                    {
                        case SynthWave.Saw: s = 2f * t - 1f - PolyBlep(t, d); break;
                        case SynthWave.Square:
                        case SynthWave.Pulse:
                        {
                            s = (t < pulseWidth ? 1f : -1f) + PolyBlep(t, d);
                            float t2 = t - pulseWidth; if (t2 < 0f) t2 += 1f;
                            s -= PolyBlep(t2, d);
                            break;
                        }
                        case SynthWave.Triangle: s = 4f * MathF.Abs(t - .5f) - 1f; break;
                        case SynthWave.Sine: s = MathF.Sin(t * 2f * MathF.PI); break;
                        default: s = NextNoise(ref noise); break;
                    }
                    t += d; if (t >= 1f) t -= 1f;
                    phase[v] = t;
                    l += s * panL[v];
                    r += s * panR[v];
                }
                if (subLevel > 0f)
                {
                    float sub = MathF.Sin(subPhase * 2f * MathF.PI) * subLevel;
                    subPhase += subDt; if (subPhase >= 1f) subPhase -= 1f;
                    l += sub; r += sub;
                }
                if (driven) { l = MathF.Tanh(l * drive) * driveNorm; r = MathF.Tanh(r * drive) * driveNorm; }
                l = filterL.Low(l);
                r = filterR.Low(r);
                float a = env * amp;
                target.Add(i, l * a, r * a);
            }
        }

        // ---------------------------------------------------------------- drums

        private static readonly float[] MetalFrequencies = { 205.3f, 304.4f, 369.6f, 522.7f, 540f, 800f };

        /// <summary>Per-frame multiplier of an exponential decay with time constant <paramref name="seconds"/>.</summary>
        private static float DecayFactor(float seconds) => MathF.Exp(-1f / (seconds * SampleRate));

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
        private static void RenderDrum(DrumSound kind, MusicNote note, float layerGain, uint seed, VoiceTarget target)
        {
            if (kind >= DrumSound.Shaker) { RenderSoftDrum(kind, note, layerGain, seed, target); return; }
            float seconds = kind switch
            {
                DrumSound.Kick => .5f, DrumSound.Snare => .32f, DrumSound.Clap => .3f, DrumSound.ClosedHat => .09f,
                DrumSound.OpenHat => .45f, DrumSound.Crash => 1.9f, _ => .5f
            };
            int total = Math.Min(target.MaxFrames, (int)(seconds * SampleRate));
            int fadeOut = Math.Min(total / 4, (int)(.004f * SampleRate));
            float amp = note.Velocity * layerGain;
            uint noise = seed;
            float phase = 0f, phase2 = 0f;
            Span<float> metal = stackalloc float[MetalFrequencies.Length];
            for (int m = 0; m < metal.Length; m++) metal[m] = (Hash(seed, (uint)m + 11) & 0xFFFF) / 65536f;
            float hpState = 0f, hpState2 = 0f;
            var band = new Svf();
            band.Set(kind == DrumSound.Clap ? 1400f : 5000f, .45f);
            float tomBase = 440f * MathF.Pow(2f, (note.Pitch - 69) / 12f);
            const float TwoPi = 2f * MathF.PI;
            float kickNorm = 1f / MathF.Tanh(1.7f);

            // Exponential envelopes advanced by multiplication: e1 is the body/main decay, e2 the pitch or tone decay, e3 the click.
            float e1 = 1f, e2 = 1f, e3 = 1f, k1, k2, k3;
            switch (kind)
            {
                case DrumSound.Kick: k1 = DecayFactor(.3f); k2 = DecayFactor(.032f); k3 = DecayFactor(.0025f); break;
                case DrumSound.Snare: k1 = DecayFactor(.1f); k2 = DecayFactor(.045f); k3 = 1f; break;
                case DrumSound.Clap: k1 = DecayFactor(.08f); k2 = DecayFactor(.004f); k3 = 1f; break;
                case DrumSound.ClosedHat: k1 = DecayFactor(.022f); k2 = k3 = 1f; break;
                case DrumSound.OpenHat: k1 = DecayFactor(.13f); k2 = k3 = 1f; break;
                case DrumSound.Crash: k1 = DecayFactor(.55f); k2 = k3 = 1f; break;
                default: k1 = DecayFactor(.22f); k2 = DecayFactor(.05f); k3 = DecayFactor(.004f); break;
            }
            int clapBurst = (int)(.01f * SampleRate);

            for (int i = 0; i < total; i++)
            {
                float x;
                switch (kind)
                {
                    case DrumSound.Kick:
                    {
                        phase += (46f + 115f * e2) / SampleRate; if (phase >= 1f) phase -= 1f;
                        float body = MathF.Sin(phase * TwoPi) * e1;
                        float click = NextNoise(ref noise) * e3 * .35f;
                        x = MathF.Tanh((body + click) * 1.7f) * kickNorm;
                        break;
                    }
                    case DrumSound.Snare:
                    {
                        phase += 185f / SampleRate; if (phase >= 1f) phase -= 1f;
                        phase2 += 330f / SampleRate; if (phase2 >= 1f) phase2 -= 1f;
                        float tone = (MathF.Sin(phase * TwoPi) + .5f * MathF.Sin(phase2 * TwoPi)) * e2 * .5f;
                        float n = NextNoise(ref noise);
                        hpState += .3f * (n - hpState);
                        x = tone + (n - hpState) * e1 * .85f;
                        break;
                    }
                    case DrumSound.Clap:
                    {
                        // Three quick bursts (each restarts the short envelope), then the tail.
                        if (i < 3 * clapBurst && i % clapBurst == 0) e2 = 1f;
                        float env = i < 3 * clapBurst ? e2 : e1;
                        if (i >= 3 * clapBurst) e1 *= k1;
                        x = band.Band(NextNoise(ref noise)) * 6.6f * env;
                        break;
                    }
                    case DrumSound.ClosedHat:
                    case DrumSound.OpenHat:
                    case DrumSound.Crash:
                    {
                        float m = 0f;
                        for (int k = 0; k < metal.Length; k++)
                        {
                            metal[k] += MetalFrequencies[k] * 1.6f / SampleRate; if (metal[k] >= 1f) metal[k] -= 1f;
                            m += metal[k] < .5f ? 1f : -1f;
                        }
                        float raw = m / metal.Length * .6f + NextNoise(ref noise) * (kind == DrumSound.Crash ? .8f : .5f);
                        // Two one-pole high-passes: keep the sizzle, drop the body.
                        hpState += .45f * (raw - hpState); float h1 = raw - hpState;
                        hpState2 += .45f * (h1 - hpState2); float h2 = h1 - hpState2;
                        // The high-passes remove most of the energy: make up for it (hats ~ +18 dB, crash ~ +12 dB).
                        x = h2 * e1 * (kind == DrumSound.Crash ? 5.2f : 10.4f);
                        break;
                    }
                    default: // Tom
                    {
                        phase += tomBase * (1f + .6f * e2) / SampleRate; if (phase >= 1f) phase -= 1f;
                        x = MathF.Sin(phase * TwoPi) * e1 + NextNoise(ref noise) * e3 * .2f;
                        break;
                    }
                }
                // Noise drums have needle-like transients; round them off so they don't set the mix's peak.
                if (kind != DrumSound.Kick && kind != DrumSound.Tom) x = MathF.Tanh(x * .8f) * 1.25f;
                if (kind != DrumSound.Clap) e1 *= k1;
                e2 *= k2; e3 *= k3;
                if (i < 24) x *= i / 24f; // no click on onset
                if (i >= total - fadeOut) x *= (total - i) / (float)fadeOut;
                x *= amp;
                target.Add(i, x, x);
            }
        }

        // ---------------------------------------------------------------- delay

        /// <summary>Stereo ping-pong delay on the send bus, run around the circular buffer until it is periodic.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
        private static void ApplyDelay(MusicTrack track, float[] left, float[] right, float[] send)
        {
            int loop = left.Length;
            bool any = false;
            for (int i = 0; i < loop && !any; i++) any = send[i] != 0f;
            if (!any || track.DelayMix <= 0f) return;
            int delay = Math.Clamp((int)Math.Round(track.DelayBeats * track.StepsPerBeat * track.FramesPerStep), 1, loop - 1);
            float feedback = Math.Clamp(track.DelayFeedback, 0f, .9f);
            float toneCoef = 1f - MathF.Exp(-2f * MathF.PI * track.DelayTone / SampleRate);

            // Darken the send (one-pole low-pass), circular: two laps reach the periodic state.
            float state = 0f;
            var dark = new float[loop];
            for (int lap = 0; lap < 2; lap++)
                for (int i = 0; i < loop; i++) { state += toneCoef * (send[i] - state); dark[i] = state; }

            var wetL = new float[loop];
            var wetR = new float[loop];
            for (int lap = 0; lap < 3; lap++)
                for (int i = 0; i < loop; i++)
                {
                    int j = i - delay; if (j < 0) j += loop;
                    wetL[i] = dark[j] + feedback * wetR[j];
                    wetR[i] = feedback * wetL[j];
                }
            for (int i = 0; i < loop; i++)
            {
                left[i] += wetL[i] * track.DelayMix;
                right[i] += wetR[i] * track.DelayMix;
            }
        }
    }
}
