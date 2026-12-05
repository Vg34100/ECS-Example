using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>Oscillator shape of a <see cref="SynthPatch"/>.</summary>
    public enum SynthWave { Sine, Triangle, Saw, Square, Pulse, Noise }

    /// <summary>Synthesized drum voices (no samples).</summary>
    public enum DrumSound { Kick, Snare, Clap, ClosedHat, OpenHat, Crash, Tom }

    /// <summary>
    /// A subtractive synth voice: detuned oscillators, ADSR, a resonant low-pass with its own decay envelope,
    /// optional drive and vibrato. Values are plain data so tracks are easy to write and to test.
    /// </summary>
    public sealed class SynthPatch
    {
        public SynthWave Wave = SynthWave.Saw;
        /// <summary>Duty cycle for <see cref="SynthWave.Pulse"/> (0.05..0.95).</summary>
        public float PulseWidth = .5f;
        /// <summary>Unison oscillators (1..7), spread over <see cref="DetuneCents"/> and panned over <see cref="StereoSpread"/>.</summary>
        public int Voices = 1;
        public float DetuneCents;
        public float StereoSpread;
        /// <summary>Level of a sine one octave below (thickens bass).</summary>
        public float SubOctave;
        public float Attack = .005f, Decay = .12f, Sustain = .7f, Release = .12f;
        /// <summary>Low-pass cutoff in Hz; <see cref="CutoffEnv"/> Hz are added at note start and decay over <see cref="FilterDecay"/> s.</summary>
        public float Cutoff = 9000f, CutoffEnv, FilterDecay = .2f;
        /// <summary>0..0.95.</summary>
        public float Resonance;
        /// <summary>tanh saturation amount (0 = clean).</summary>
        public float Drive;
        public float VibratoRate, VibratoCents, VibratoDelay;
        public float Gain = 1f;

        public SynthPatch Clone() => (SynthPatch)MemberwiseClone();
    }

    /// <summary>One note: start and length in sequencer steps, MIDI pitch, velocity 0..1.</summary>
    public readonly struct MusicNote
    {
        public readonly int Step;
        public readonly int Length;
        public readonly int Pitch;
        public readonly float Velocity;

        public MusicNote(int step, int length, int pitch, float velocity = 1f)
        {
            Step = step; Length = Math.Max(1, length); Pitch = pitch; Velocity = velocity;
        }

        public MusicNote Shift(int steps, int semitones = 0) => new MusicNote(Step + steps, Length, Pitch + semitones, Velocity);
        public override string ToString() => $"{Step}+{Length} p{Pitch} v{Velocity:0.00}";
    }

    /// <summary>One instrument part of a track. Drum layers set <see cref="Drum"/>; others play <see cref="Patch"/>.</summary>
    public sealed class MusicLayer
    {
        public string Name;
        /// <summary>Index into <see cref="MusicTrack.Stems"/>: the group this layer fades with.</summary>
        public int Stem;
        public SynthPatch Patch;
        public DrumSound? Drum;
        public List<MusicNote> Notes = new List<MusicNote>();
        public float Gain = 1f;
        /// <summary>-1 (left) .. 1 (right).</summary>
        public float Pan;
        /// <summary>Amount sent to the track's ping-pong delay.</summary>
        public float DelaySend;
        /// <summary>Beat-synced ducking depth 0..1 ("sidechain pump" under the kick).</summary>
        public float Pump;

        public MusicLayer(string name, int stem = 0) { Name = name; Stem = stem; }
    }

    /// <summary>
    /// A group of layers pre-rendered together and faded as one by intensity:
    /// gain 0 below <see cref="FadeInFrom"/>, 1 at or above <see cref="FadeInFull"/>, linear in between.
    /// A stem with a <see cref="PresenceKey"/> instead follows the game's presence level for that key
    /// (<see cref="MusicMixer.SetPresence"/>), entering and leaving on beat/bar boundaries; while presence is
    /// disabled it falls back to the intensity thresholds.
    /// </summary>
    public sealed class MusicStem
    {
        /// <summary>Intensity threshold that is never reached: a presence stem with no intensity fallback.</summary>
        public const float Never = 2f;

        public string Name;
        public float FadeInFrom;
        public float FadeInFull;
        /// <summary>Named presence ("drone", "hats"...) driving this stem, or null for an intensity stem.</summary>
        public string PresenceKey;
        /// <summary>Gain of a presence stem at full presence (reactive mode only; the intensity fallback stays at 1).</summary>
        public float PresenceGain = 1f;

        /// <summary>A stem driven by presence key <paramref name="key"/>; with presence off it uses the given intensity thresholds.</summary>
        public static MusicStem Presence(string name, string key, float fallbackFrom = Never, float fallbackFull = Never) =>
            new MusicStem(name, fallbackFrom, fallbackFull) { PresenceKey = key };

        public MusicStem(string name, float fadeInFrom = 0f, float fadeInFull = 0f)
        {
            Name = name; FadeInFrom = fadeInFrom; FadeInFull = Math.Max(fadeInFrom, fadeInFull);
        }

        /// <summary>Target gain of this stem at <paramref name="intensity"/> (0..1).</summary>
        public float GainAt(float intensity)
        {
            if (FadeInFull <= FadeInFrom) return intensity >= FadeInFrom ? 1f : 0f;
            return Math.Clamp((intensity - FadeInFrom) / (FadeInFull - FadeInFrom), 0f, 1f);
        }
    }

    /// <summary>A looping piece of music described as data: tempo, grid, stems and layers.</summary>
    public sealed class MusicTrack
    {
        public const int SampleRate = 44100;

        public string Name;
        public float Bpm = 120f;
        public int StepsPerBeat = 4;
        public int BeatsPerBar = 4;
        public int Bars = 8;
        /// <summary>Delays every odd step by this fraction of a step (0 = straight).</summary>
        public float Swing;
        public float DelayBeats = .75f;
        public float DelayFeedback = .35f;
        /// <summary>Wet level of the delay return.</summary>
        public float DelayMix = .5f;
        /// <summary>Low-pass on the delay input (Hz): darker, tape-like repeats.</summary>
        public float DelayTone = 3500f;
        /// <summary>The whole mix (all stems at full gain) is normalized to this peak.</summary>
        public float TargetPeak = .89f;
        /// <summary>Recovery time (s) of the per-beat pump used by layers with <see cref="MusicLayer.Pump"/>.</summary>
        public float PumpRelease = .16f;
        public List<MusicStem> Stems = new List<MusicStem> { new MusicStem("main") };
        public List<MusicLayer> Layers = new List<MusicLayer>();
        /// <summary>Scale and chords, for quantized one-shots (optional).</summary>
        public MusicHarmony Harmony;

        public MusicTrack(string name) { Name = name; }

        public int StepsPerBar => StepsPerBeat * BeatsPerBar;
        public int StepCount => Bars * StepsPerBar;
        public double SecondsPerStep => 60.0 / Bpm / StepsPerBeat;
        public double LoopSeconds => StepCount * SecondsPerStep;
        /// <summary>Loop length in sample frames at <see cref="SampleRate"/>.</summary>
        public int LoopFrames => (int)Math.Round(LoopSeconds * SampleRate);
        /// <summary>Exact (fractional) frames per step, derived from the rounded loop so steps tile the loop exactly.</summary>
        public double FramesPerStep => LoopFrames / (double)StepCount;

        public MusicLayer AddLayer(MusicLayer layer) { Layers.Add(layer); return layer; }

        public int StemIndex(string name) => Stems.FindIndex(s => s.Name == name);
    }
}
