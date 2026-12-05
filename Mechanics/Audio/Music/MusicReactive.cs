using System;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// A quantized musical one-shot ("kill pluck", "shot tick"): a synth patch played by game events on the current
    /// track's beat grid and harmony. The timing rules live here as data: grid size, a small "late" tolerance,
    /// a voice cap and a minimum interval so heavy fire never stacks into noise.
    /// </summary>
    public sealed class MusicOneShot
    {
        public string Name;
        public SynthPatch Patch;
        /// <summary>Output gain (velocity and the mixer's <see cref="MusicMixer.OneShotGain"/> multiply it).</summary>
        public float Gain = .3f;
        public float Pan;
        /// <summary>Gate length of the rendered note, seconds (the patch release rings after it).</summary>
        public float NoteSeconds = .08f;
        /// <summary>Pitch range rendered (and that requests are folded into), MIDI.</summary>
        public int LowestPitch = 48, HighestPitch = 96;
        /// <summary>Octave of chord tone / scale degree 0.</summary>
        public int Octave = 5;
        /// <summary>Quantization grid in sequencer steps (1 = 16th note in 4/4 with 4 steps per beat, 2 = 8th).</summary>
        public int GridSteps = 1;
        /// <summary>An event this soon after a grid line plays at once instead of waiting a whole grid step.</summary>
        public float ToleranceSeconds = .025f;
        /// <summary>When the next grid line is further away than this, the note plays at once instead (latency cap).</summary>
        public float MaxWaitSeconds = .12f;
        /// <summary>Voices of this one-shot sounding or waiting at once; requests past it are dropped.</summary>
        public int MaxVoices = 4;
        /// <summary>Minimum time between two notes of this one-shot; a request too close is pushed to a later grid line...</summary>
        public float MinIntervalSeconds = .1f;
        /// <summary>...unless that is more than this many grid lines late, then it is dropped.</summary>
        public int MaxDelayGrids = 2;
    }

    public enum MusicPitchMode { ChordTone, ScaleDegree }

    /// <summary>A game event asking a <see cref="MusicOneShot"/> (by name) for a note of the current harmony.</summary>
    public readonly struct MusicOneShotRequest
    {
        public readonly string OneShot;
        public readonly MusicPitchMode Mode;
        /// <summary>Chord tone index (0 root, 1 third, 2 fifth, then the next octave) or scale degree.</summary>
        public readonly int Index;
        public readonly float Velocity;

        public MusicOneShotRequest(string oneShot, int index, float velocity = 1f, MusicPitchMode mode = MusicPitchMode.ChordTone)
        {
            OneShot = oneShot; Index = index; Velocity = velocity; Mode = mode;
        }
    }

    /// <summary>A one-shot pre-rendered once per pitch (stereo interleaved floats), so playing it allocates nothing.</summary>
    public sealed class RenderedOneShot
    {
        public MusicOneShot Definition { get; }
        private readonly float[][] _notes;

        public RenderedOneShot(MusicOneShot definition, float[][] notes) { Definition = definition; _notes = notes; }

        public string Name => Definition.Name;
        public float[] Note(int pitch) => _notes[Math.Clamp(pitch, Definition.LowestPitch, Definition.HighestPitch) - Definition.LowestPitch];
        public long MemoryBytes { get { long total = 0; foreach (var n in _notes) total += n.LongLength * 4; return total; } }
    }

    /// <summary>Pure grid arithmetic shared by the mixer and the tests.</summary>
    public static class MusicQuantizer
    {
        /// <summary>
        /// Frames from <paramref name="position"/> to the next grid line (grid lines at multiples of
        /// <paramref name="framesPerGrid"/>). 0 when the position is on a line or at most <paramref name="toleranceFrames"/> past one.
        /// </summary>
        public static int FramesToNextGrid(double position, double framesPerGrid, double toleranceFrames)
        {
            if (framesPerGrid <= 0) return 0;
            double phase = position - Math.Floor(position / framesPerGrid) * framesPerGrid;
            if (phase <= toleranceFrames || phase < 1e-6) return 0;
            return (int)Math.Ceiling(framesPerGrid - phase - 1e-9);
        }
    }

    /// <summary>Where the music is: a snapshot of the current track's playhead on its beat grid.</summary>
    public readonly struct MusicClock
    {
        public readonly string Track;
        /// <summary>Playhead in frames from the loop start.</summary>
        public readonly double LoopFrame;
        public readonly double FramesPerStep;
        public readonly int StepsPerBeat;
        public readonly int BeatsPerBar;
        public readonly int SampleRate;

        public MusicClock(string track, double loopFrame, double framesPerStep, int stepsPerBeat, int beatsPerBar, int sampleRate = MusicTrack.SampleRate)
        {
            Track = track; LoopFrame = loopFrame; FramesPerStep = framesPerStep; StepsPerBeat = stepsPerBeat; BeatsPerBar = beatsPerBar; SampleRate = sampleRate;
        }

        public bool IsRunning => Track != null && FramesPerStep > 0;
        /// <summary>Fractional sequencer step since the loop start.</summary>
        public double Step => IsRunning ? LoopFrame / FramesPerStep : 0;
        public double Beat => IsRunning ? Step / StepsPerBeat : 0;
        public int Bar => IsRunning ? (int)Math.Floor(Beat / BeatsPerBar) : 0;
        /// <summary>Beat inside the bar, 0-based fractional.</summary>
        public double BeatInBar => IsRunning ? Beat - Bar * BeatsPerBar : 0;
        public double SecondsPerBeat => IsRunning ? FramesPerStep * StepsPerBeat / SampleRate : 0;

        /// <summary>Seconds to the next grid line of <paramref name="gridSteps"/> steps (1 = 16th, 2 = 8th, 4 = beat).</summary>
        public double SecondsToNext(int gridSteps) =>
            IsRunning ? MusicQuantizer.FramesToNextGrid(LoopFrame, FramesPerStep * Math.Max(1, gridSteps), 0) / (double)SampleRate : 0;

        public double SecondsToNextSixteenth => SecondsToNext(StepsPerBeat / 4 > 0 ? StepsPerBeat / 4 : 1);
        public double SecondsToNextEighth => SecondsToNext(StepsPerBeat / 2 > 0 ? StepsPerBeat / 2 : 1);
    }
}
