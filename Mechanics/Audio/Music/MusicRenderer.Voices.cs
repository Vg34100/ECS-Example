using System;
using System.Runtime.CompilerServices;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// The 2026-12-24 voices: plucked strings (Karplus-Strong), two-operator FM (mallets, bells, celesta, electric piano),
    /// breath noise, tremolo and exponential decays, plus a soft acoustic-ish drum kit. Kept apart from the original
    /// voice so tracks that don't use them render exactly as before.
    /// </summary>
    public static partial class MusicRenderer
    {
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void RenderExtended(SynthPatch p, MusicNote note, int gateFrames, float layerGain, uint seed, VoiceTarget target)
        {
            int release = Math.Max(16, (int)(p.Release * SampleRate));
            int total = Math.Min(target.MaxFrames, gateFrames + release);
            int voices = Math.Clamp(p.Voices, 1, 7);
            float baseFreq = 440f * MathF.Pow(2f, (note.Pitch - 69) / 12f);
            float amp = note.Velocity * p.Gain * layerGain / MathF.Sqrt(voices);
            float attack = Math.Max(.002f, p.Attack) * SampleRate;
            float decay = Math.Max(.001f, p.Decay) * SampleRate;
            float sustain = Math.Clamp(p.Sustain, 0f, 1f);
            bool expDecay = p.ExpDecay;
            var model = p.Model;
            var wave = p.Wave;
            float pulseWidth = wave == SynthWave.Square ? .5f : Math.Clamp(p.PulseWidth, .05f, .95f);
            float cutoffBase = p.Cutoff, cutoffEnv = p.CutoffEnv, resonance = p.Resonance;
            float filterDecay = Math.Max(.005f, p.FilterDecay);
            float vibratoCents = p.VibratoCents, vibratoRate = p.VibratoRate, vibratoDelay = p.VibratoDelay;
            float subLevel = p.SubOctave * MathF.Sqrt(voices);
            bool driven = p.Drive > 0f;
            float drive = 1f + p.Drive * 4f;
            float driveNorm = driven ? 1f / MathF.Tanh(drive) : 1f;
            float fmRatio = Math.Max(.01f, p.FmRatio), fmIndex = p.FmIndex, fmIndexSustain = p.FmIndexSustain;
            float fmIndexDecay = Math.Max(.003f, p.FmIndexDecay);
            float breath = p.BreathNoise;
            float tremoloDepth = Math.Clamp(p.TremoloDepth, 0f, 1f), tremoloRate = p.TremoloRate;
            const float TwoPi = 2f * MathF.PI;

            Span<float> phase = stackalloc float[voices];
            Span<float> modPhase = stackalloc float[voices];
            Span<float> ratio = stackalloc float[voices];
            Span<float> dt = stackalloc float[voices];
            Span<float> panL = stackalloc float[voices];
            Span<float> panR = stackalloc float[voices];
            uint noise = seed;
            for (int v = 0; v < voices; v++)
            {
                float spread = voices == 1 ? 0f : v / (float)(voices - 1) * 2f - 1f;
                ratio[v] = MathF.Pow(2f, p.DetuneCents * spread / 1200f) / SampleRate;
                phase[v] = model == SynthModel.Fm ? 0f : (Hash(seed, (uint)v + 1) & 0xFFFF) / 65536f;
                modPhase[v] = 0f;
                float angle = (Math.Clamp(spread * p.StereoSpread, -1f, 1f) + 1f) * MathF.PI / 4f;
                panL[v] = MathF.Cos(angle) * MathF.Sqrt(2f);
                panR[v] = MathF.Sin(angle) * MathF.Sqrt(2f);
            }

            // Plucked strings: one delay line per voice, filled with filtered pick noise.
            float[][] strings = null;
            Span<float> stringLength = stackalloc float[voices];
            Span<int> stringWrite = stackalloc int[voices];
            Span<float> stringLow = stackalloc float[voices];
            float stringGain = 1f, stringCoef = 1f;
            if (model == SynthModel.Pluck)
            {
                float brightness = Math.Clamp(p.PluckBrightness, 0f, 1f);
                stringCoef = .25f + .7f * brightness;                    // loop low-pass: 1 = no damping
                float pickCoef = .15f + .85f * brightness;               // pick noise low-pass
                strings = new float[voices][];
                for (int v = 0; v < voices; v++)
                {
                    float freq = baseFreq * ratio[v] * SampleRate;
                    float period = SampleRate / Math.Max(20f, freq);
                    // The loop low-pass delays the signal by about (1 - a) / a samples: take it off the line length.
                    float length = Math.Max(2f, period - (1f - stringCoef) / stringCoef);
                    int size = (int)MathF.Ceiling(length) + 2;
                    var line = new float[size];
                    float lp = 0f, mean = 0f;
                    for (int k = 0; k < size; k++) { lp += pickCoef * (NextNoise(ref noise) - lp); line[k] = lp; mean += lp; }
                    mean /= size;
                    float peak = 1e-6f;
                    for (int k = 0; k < size; k++) { line[k] -= mean; peak = Math.Max(peak, Math.Abs(line[k])); }
                    for (int k = 0; k < size; k++) line[k] /= peak;
                    strings[v] = line;
                    stringLength[v] = length;
                    stringWrite[v] = 0;
                    stringLow[v] = 0f;
                }
                // Per-period loss for the requested ring time.
                float seconds = Math.Max(.05f, p.PluckDecay);
                stringGain = MathF.Pow(10f, -3f / (seconds * Math.Max(20f, baseFreq)));
            }

            float subPhase = 0f, subDt = 0f;
            var filterL = new Svf();
            var filterR = new Svf();
            var breathFilter = new Svf();
            float releaseStartLevel = 0f;
            float invAttack = 1f / attack, invDecay = 1f / decay;
            float decayFactor = MathF.Exp(-1f / decay), expLevel = 1f;
            float invRelease = 1f / Math.Max(1, total - gateFrames);
            float index = fmIndex, tremolo = 1f;
            const float CentsToRatio = 0.000577623f; // ln(2) / 1200

            for (int i = 0; i < total; i++)
            {
                float env;
                if (i < gateFrames)
                {
                    if (i < attack) env = i * invAttack;
                    else if (expDecay) { env = sustain + (1f - sustain) * expLevel; expLevel *= decayFactor; }
                    else env = i < attack + decay ? 1f - (1f - sustain) * ((i - attack) * invDecay) : sustain;
                    releaseStartLevel = env;
                }
                else
                {
                    float x = 1f - (i - gateFrames) * invRelease;
                    if (x <= 0f) break;
                    env = releaseStartLevel * x * x; // curved release: softer tails than a straight line
                }

                if ((i & 7) == 0)
                {
                    float time = i / (float)SampleRate;
                    float cutoff = cutoffEnv != 0f ? cutoffBase + cutoffEnv * MathF.Exp(-time / filterDecay) : cutoffBase;
                    if (i == 0 || cutoffEnv != 0f) { filterL.Set(cutoff, resonance); filterR.Set(cutoff, resonance); }
                    float freq = baseFreq;
                    if (vibratoCents > 0f && time > vibratoDelay)
                    {
                        float depth = Math.Min(1f, (time - vibratoDelay) / .25f) * vibratoCents;
                        freq *= 1f + depth * CentsToRatio * MathF.Sin(TwoPi * vibratoRate * time);
                    }
                    for (int v = 0; v < voices; v++) dt[v] = freq * ratio[v];
                    subDt = freq * .5f / SampleRate;
                    if (model == SynthModel.Fm) index = fmIndexSustain + (fmIndex - fmIndexSustain) * MathF.Exp(-time / fmIndexDecay);
                    if (breath > 0f && i == 0) breathFilter.Set(Math.Min(freq * 1.5f, SampleRate * .4f), .55f);
                    if (tremoloDepth > 0f) tremolo = 1f - tremoloDepth * (.5f + .5f * MathF.Sin(TwoPi * tremoloRate * time));
                }

                float l = 0f, r = 0f;
                for (int v = 0; v < voices; v++)
                {
                    float s;
                    if (model == SynthModel.Pluck)
                    {
                        var line = strings[v];
                        int size = line.Length;
                        int w = stringWrite[v];
                        float readPos = w - stringLength[v];
                        if (readPos < 0f) readPos += size;
                        int a = (int)readPos;
                        float frac = readPos - a;
                        int b = a + 1; if (b >= size) b -= size;
                        float outSample = line[a] + (line[b] - line[a]) * frac;
                        float low = stringLow[v] + stringCoef * (outSample - stringLow[v]);
                        stringLow[v] = low;
                        line[w] = low * stringGain;
                        w++; if (w >= size) w = 0;
                        stringWrite[v] = w;
                        s = outSample;
                    }
                    else if (model == SynthModel.Fm)
                    {
                        float t = phase[v], d = dt[v];
                        float m = modPhase[v];
                        s = MathF.Sin(TwoPi * t + index * MathF.Sin(TwoPi * m));
                        t += d; if (t >= 1f) t -= 1f;
                        m += d * fmRatio; if (m >= 1f) m -= MathF.Floor(m);
                        phase[v] = t; modPhase[v] = m;
                    }
                    else
                    {
                        float t = phase[v], d = dt[v];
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
                            case SynthWave.Sine: s = MathF.Sin(t * TwoPi); break;
                            default: s = NextNoise(ref noise); break;
                        }
                        t += d; if (t >= 1f) t -= 1f;
                        phase[v] = t;
                    }
                    l += s * panL[v];
                    r += s * panR[v];
                }
                if (subLevel > 0f)
                {
                    float sub = MathF.Sin(subPhase * TwoPi) * subLevel;
                    subPhase += subDt; if (subPhase >= 1f) subPhase -= 1f;
                    l += sub; r += sub;
                }
                if (breath > 0f)
                {
                    float b = breathFilter.Band(NextNoise(ref noise)) * breath * 2.5f;
                    l += b; r += b;
                }
                if (driven) { l = MathF.Tanh(l * drive) * driveNorm; r = MathF.Tanh(r * drive) * driveNorm; }
                l = filterL.Low(l);
                r = filterR.Low(r);
                float gain = env * amp * tremolo;
                target.Add(i, l * gain, r * gain);
            }
        }

        // ---------------------------------------------------------------- soft kit

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void RenderSoftDrum(DrumSound kind, MusicNote note, float layerGain, uint seed, VoiceTarget target)
        {
            float seconds = kind switch
            {
                DrumSound.Shaker => .14f, DrumSound.Rim => .09f, DrumSound.SoftKick => .45f, DrumSound.Brush => .32f,
                DrumSound.Woodblock => .16f, DrumSound.Timpani => 1.6f, _ => 2.2f, // Chime
            };
            int total = Math.Min(target.MaxFrames, (int)(seconds * SampleRate));
            int fadeOut = Math.Min(total / 4, (int)(.006f * SampleRate));
            float amp = note.Velocity * layerGain;
            float pitchFreq = 440f * MathF.Pow(2f, (note.Pitch - 69) / 12f);
            uint noise = seed;
            const float TwoPi = 2f * MathF.PI;
            float p1 = 0f, p2 = 0f, p3 = 0f;
            float hp1 = 0f, lp1 = 0f;
            float e1 = 1f, e2 = 1f, e3 = 1f, k1, k2, k3;
            int attackFrames;
            switch (kind)
            {
                case DrumSound.Shaker: k1 = DecayFactor(.032f); k2 = k3 = 1f; attackFrames = (int)(.008f * SampleRate); break;
                case DrumSound.Rim: k1 = DecayFactor(.012f); k2 = DecayFactor(.02f); k3 = DecayFactor(.004f); attackFrames = 8; break;
                case DrumSound.SoftKick: k1 = DecayFactor(.15f); k2 = DecayFactor(.035f); k3 = 1f; attackFrames = 40; break;
                case DrumSound.Brush: k1 = DecayFactor(.075f); k2 = k3 = 1f; attackFrames = (int)(.018f * SampleRate); break;
                case DrumSound.Woodblock: k1 = DecayFactor(.032f); k2 = DecayFactor(.014f); k3 = DecayFactor(.003f); attackFrames = 8; break;
                case DrumSound.Timpani: k1 = DecayFactor(.5f); k2 = DecayFactor(.28f); k3 = DecayFactor(.035f); attackFrames = 30; break;
                default: k1 = DecayFactor(1.1f); k2 = DecayFactor(.45f); k3 = DecayFactor(.22f); attackFrames = 60; break;
            }
            var band = new Svf();
            if (kind == DrumSound.Shaker) band.Set(7200f, .35f);
            else if (kind == DrumSound.Brush) band.Set(3800f, .1f);
            else band.Set(2600f, .3f);

            for (int i = 0; i < total; i++)
            {
                float x;
                switch (kind)
                {
                    case DrumSound.Shaker:
                        x = band.Band(NextNoise(ref noise)) * e1 * 2.4f;
                        break;
                    case DrumSound.Rim:
                    {
                        p1 += 1750f / SampleRate; if (p1 >= 1f) p1 -= 1f;
                        p2 += 820f / SampleRate; if (p2 >= 1f) p2 -= 1f;
                        float n = NextNoise(ref noise);
                        hp1 += .5f * (n - hp1);
                        x = (MathF.Sin(p1 * TwoPi) * e1 * .8f + MathF.Sin(p2 * TwoPi) * e2 * .45f + (n - hp1) * e3 * .5f) * 1.6f;
                        break;
                    }
                    case DrumSound.SoftKick:
                        p1 += (48f + 62f * e2) / SampleRate; if (p1 >= 1f) p1 -= 1f;
                        x = MathF.Tanh(MathF.Sin(p1 * TwoPi) * e1 * 1.3f) * 1.05f;
                        break;
                    case DrumSound.Brush:
                    {
                        float n = NextNoise(ref noise);
                        lp1 += .35f * (n - lp1);
                        x = (band.Band(lp1) * 1.4f + lp1 * .25f) * e1 * 2.5f;
                        break;
                    }
                    case DrumSound.Woodblock:
                    {
                        float f = pitchFreq;
                        p1 += f / SampleRate; if (p1 >= 1f) p1 -= 1f;
                        p2 += f * 2.71f / SampleRate; if (p2 >= 1f) p2 -= 1f;
                        x = (MathF.Sin(p1 * TwoPi) * e1 + MathF.Sin(p2 * TwoPi) * e2 * .35f + NextNoise(ref noise) * e3 * .15f) * 1.3f;
                        break;
                    }
                    case DrumSound.Timpani:
                    {
                        float f = pitchFreq * (1f + .025f * e3);
                        p1 += f / SampleRate; if (p1 >= 1f) p1 -= 1f;
                        p2 += f * 1.505f / SampleRate; if (p2 >= 1f) p2 -= 1f;
                        p3 += f * 1.99f / SampleRate; if (p3 >= 1f) p3 -= 1f;
                        float n = NextNoise(ref noise);
                        lp1 += .05f * (n - lp1);
                        x = MathF.Sin(p1 * TwoPi) * e1 + MathF.Sin(p2 * TwoPi) * e2 * .35f + MathF.Sin(p3 * TwoPi) * e2 * .18f + lp1 * e3 * 1.6f;
                        break;
                    }
                    default: // Chime: struck bar, inharmonic partials.
                    {
                        float f = pitchFreq;
                        p1 += f / SampleRate; if (p1 >= 1f) p1 -= 1f;
                        p2 += f * 2.76f / SampleRate; if (p2 >= 1f) p2 -= 1f;
                        p3 += f * 5.40f / SampleRate; if (p3 >= 1f) p3 -= 1f;
                        x = MathF.Sin(p1 * TwoPi) * e1 + MathF.Sin(p2 * TwoPi) * e2 * .4f + MathF.Sin(p3 * TwoPi) * e3 * .2f;
                        x *= .7f;
                        break;
                    }
                }
                e1 *= k1; e2 *= k2; e3 *= k3;
                if (i < attackFrames) x *= i / (float)attackFrames;
                if (i >= total - fadeOut) x *= (total - i) / (float)fadeOut;
                x *= amp;
                target.Add(i, x, x);
            }
        }

        // ---------------------------------------------------------------- reverb

        private static readonly int[] CombTuning = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
        private static readonly int[] AllpassTuning = { 556, 441, 341, 225 };
        private const int StereoSpreadFrames = 23;

        /// <summary>
        /// Freeverb-style reverb on the send bus (8 damped combs + 4 all-passes per side). The loop is circular, so the
        /// end of the loop is run first to warm the tank, then the whole loop is written: the tail wraps onto the start.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private static void ApplyReverb(MusicTrack track, float[] left, float[] right, float[] send)
        {
            int loop = left.Length;
            bool any = false;
            for (int i = 0; i < loop && !any; i++) any = send[i] != 0f;
            if (!any || track.ReverbMix <= 0f) return;
            float feedback = .7f + .28f * Math.Clamp(track.ReverbSize, 0f, 1f);
            float damp = Math.Clamp(track.ReverbDamp, 0f, .95f);
            int pre = Math.Clamp((int)(track.ReverbPreDelay * SampleRate), 0, loop - 1);
            var tankL = new ReverbTank(0);
            var tankR = new ReverbTank(StereoSpreadFrames);
            float wet = track.ReverbMix * 3f; // Freeverb's wet scale
            // The tail of a full-size room dies (-60 dB) within ~10 s; warm with up to 12 s of the loop's end.
            int warm = Math.Min(loop, 12 * SampleRate);
            for (int n = loop - warm; n < loop; n++)
            {
                int j = n - pre; if (j < 0) j += loop;
                float input = send[j] * .015f;
                tankL.Process(input, feedback, damp);
                tankR.Process(input, feedback, damp);
            }
            for (int n = 0; n < loop; n++)
            {
                int j = n - pre; if (j < 0) j += loop;
                float input = send[j] * .015f;
                left[n] += tankL.Process(input, feedback, damp) * wet;
                right[n] += tankR.Process(input, feedback, damp) * wet;
            }
        }

        private sealed class ReverbTank
        {
            private readonly float[][] _comb = new float[CombTuning.Length][];
            private readonly int[] _combIndex = new int[CombTuning.Length];
            private readonly float[] _combStore = new float[CombTuning.Length];
            private readonly float[][] _allpass = new float[AllpassTuning.Length][];
            private readonly int[] _allpassIndex = new int[AllpassTuning.Length];

            public ReverbTank(int spread)
            {
                for (int c = 0; c < _comb.Length; c++) _comb[c] = new float[CombTuning[c] + spread];
                for (int a = 0; a < _allpass.Length; a++) _allpass[a] = new float[AllpassTuning[a] + spread];
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public float Process(float input, float feedback, float damp)
            {
                float output = 0f;
                for (int c = 0; c < _comb.Length; c++)
                {
                    var buffer = _comb[c];
                    int k = _combIndex[c];
                    float y = buffer[k];
                    _combStore[c] = y * (1f - damp) + _combStore[c] * damp;
                    buffer[k] = input + _combStore[c] * feedback;
                    if (++k >= buffer.Length) k = 0;
                    _combIndex[c] = k;
                    output += y;
                }
                for (int a = 0; a < _allpass.Length; a++)
                {
                    var buffer = _allpass[a];
                    int k = _allpassIndex[a];
                    float stored = buffer[k];
                    buffer[k] = output + stored * .5f;
                    output = stored - output;
                    if (++k >= buffer.Length) k = 0;
                    _allpassIndex[a] = k;
                }
                return output;
            }
        }
    }
}
