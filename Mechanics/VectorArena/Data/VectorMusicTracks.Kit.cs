using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using static ECS_Base.Mechanics.Audio.Music.MusicPattern;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Round 1 (2026-12-27) building blocks for the new tracks: VECTOR's 7 reactive layers written from any chord
    /// progression (so every Arcade and act track reacts to the arena like GRID RUN does), and the usual stem setups.
    /// GRID RUN keeps its own hand-written layers (bit-identical renders).
    /// </summary>
    public static partial class VectorMusicTracks
    {
        /// <summary>How one track voices the 7 reactive layers.</summary>
        private sealed class ReactiveVoicing
        {
            public string Hats = ".o.o.o.o.o.o.o.o";
            public int[] ArpOrder = { 0, 1, 2, 3, 4, 3, 2, 1 };
            public int ArpRate = 1, ArpOctave = 4;
            public float ArpPulseWidth = .25f, ArpCutoff = 1500f;
            public string Pulse = "rRrRoRrR5RrRoR5R";
            public int[] StabSteps = { 2, 7, 10 };
            /// <summary>Drone pitches (note names), held over every 8 bars.</summary>
            public string DroneLow = "A1", DroneHigh = "E2";
            public int ShimmerOctave = 5;
            /// <summary>Two tom hits per bar: (step, pitch).</summary>
            public (int step, int pitch)[] Toms = { (11, 50), (14, 45) };
        }

        /// <summary>
        /// Adds the 7 presence stems (keys <see cref="ReactivePulse"/>...) and their layers. Hats and arp fall back to
        /// intensity (.25 -> .45) with reactive music off, the others stay silent, exactly like GRID RUN.
        /// </summary>
        private static void AddReactiveLayers(MusicTrack track, IReadOnlyList<string> chords, ReactiveVoicing v)
        {
            int bars = track.Bars;
            track.Stems.Add(MusicStem.Presence("hats", ReactiveHats, .25f, .45f)); track.Stems[^1].PresenceGain = 1.585f;
            track.Stems.Add(MusicStem.Presence("arp", ReactiveArp, .25f, .45f));
            track.Stems.Add(MusicStem.Presence("pulse", ReactivePulse));
            track.Stems.Add(MusicStem.Presence("stabs", ReactiveStabs));
            track.Stems.Add(MusicStem.Presence("drone", ReactiveDrone));
            track.Stems.Add(MusicStem.Presence("shimmer", ReactiveShimmer));
            track.Stems.Add(MusicStem.Presence("toms", ReactiveToms));
            foreach (var stem in track.Stems) if (stem.PresenceKey != null) stem.PresenceGain *= ReactiveLayerBoost;
            int hats = track.StemIndex("hats"), arp = track.StemIndex("arp"), pulse = track.StemIndex("pulse"), stabs = track.StemIndex("stabs"),
                drone = track.StemIndex("drone"), shimmer = track.StemIndex("shimmer"), toms = track.StemIndex("toms");

            track.AddLayer(Drum("hats16", DrumSound.ClosedHat, EveryBar(v.Hats, bars), .38f, hats, pan: -.3f));
            track.AddLayer(Synth("arp", ArpPluck(v.ArpPulseWidth, v.ArpCutoff), Arp(chords, Bar, v.ArpRate, v.ArpOrder, v.ArpOctave, 1, .7f),
                .17f, arp, pan: .25f, delay: .3f));
            track.AddLayer(Synth("pulse", new SynthPatch
                {
                    Wave = SynthWave.Saw, Voices = 2, DetuneCents = 6f, StereoSpread = .4f,
                    Attack = .002f, Decay = .07f, Sustain = 0f, Release = .04f,
                    Cutoff = 700f, CutoffEnv = 1400f, FilterDecay = .05f, Resonance = .3f
                },
                Bass(chords, Bar, v.Pulse, 3), .5f, pulse, pump: .55f));
            track.AddLayer(Synth("stabs", new SynthPatch
                {
                    Wave = SynthWave.Saw, Voices = 3, DetuneCents = 12f, StereoSpread = .6f,
                    Attack = .003f, Decay = .16f, Sustain = 0f, Release = .12f,
                    Cutoff = 900f, CutoffEnv = 2600f, FilterDecay = .09f, Resonance = .2f
                },
                Enumerable.Range(0, bars).SelectMany(b => v.StabSteps.SelectMany((step, k) =>
                    Chord(chords[b], 4).Select(p => new MusicNote(b * Bar + step, 1, p, k == 0 ? .9f : .7f)))),
                .3f, stabs, delay: .35f));
            track.AddLayer(Synth("drone", new SynthPatch
                {
                    Wave = SynthWave.Saw, Voices = 3, DetuneCents = 9f, StereoSpread = .7f,
                    Attack = .8f, Decay = .5f, Sustain = .9f, Release = 1f, Cutoff = 380f, Resonance = .35f,
                    VibratoRate = .25f, VibratoCents = 6f
                },
                Enumerable.Range(0, (bars + 7) / 8).Select(i => i * 8).SelectMany(b => new[]
                {
                    new MusicNote(b * Bar, Math.Min(8, bars - b) * Bar, Note(v.DroneLow), .9f),
                    new MusicNote(b * Bar, Math.Min(8, bars - b) * Bar, Note(v.DroneHigh), .6f)
                }),
                .18f, drone));
            track.AddLayer(Synth("shimmer", new SynthPatch
                {
                    Wave = SynthWave.Triangle, Voices = 3, DetuneCents = 8f, StereoSpread = .9f,
                    Attack = .6f, Decay = .4f, Sustain = .8f, Release = .9f, Cutoff = 5000f,
                    VibratoRate = 4.5f, VibratoCents = 8f, VibratoDelay = .4f
                },
                Pad(chords, Bar, v.ShimmerOctave, .6f), .14f, shimmer, delay: .5f));
            track.AddLayer(Drum("bomber-toms", DrumSound.Tom,
                Enumerable.Range(0, bars).SelectMany(b => v.Toms.Select((t, k) => new MusicNote(b * Bar + t.step, 1, t.pitch, k == 0 ? .7f : .9f))),
                .4f, toms, pan: .15f));
        }

        /// <summary>The usual three intensity stems (core, drive from .25, peak from .6) and their indexes.</summary>
        private static (int core, int drive, int peak) ThreeStems(MusicTrack track)
        {
            track.Stems.Clear();
            track.Stems.Add(new MusicStem("core"));
            track.Stems.Add(new MusicStem("drive", .25f, .45f));
            track.Stems.Add(new MusicStem("peak", .6f, .8f));
            return (0, 1, 2);
        }

        /// <summary>A crash at the first bar of each listed bar index.</summary>
        private static IEnumerable<MusicNote> Crashes(params int[] bars) => bars.SelectMany(b => Steps("X", 60, b * Bar));

        /// <summary>A four-hit tom fill in the last beat of each listed bar.</summary>
        private static IEnumerable<MusicNote> TomFills(params int[] bars) => bars.SelectMany(b => new[]
        {
            new MusicNote(b * Bar + 12, 1, 55, .8f), new MusicNote(b * Bar + 13, 1, 52, .8f),
            new MusicNote(b * Bar + 14, 1, 48, .9f), new MusicNote(b * Bar + 15, 1, 45, 1f)
        });

        /// <summary>Airy choir-like pad for the Chorus material (triangle + breath).</summary>
        private static SynthPatch ChoirPad(float cutoff) => new SynthPatch
        {
            Wave = SynthWave.Triangle, Voices = 4, DetuneCents = 11f, StereoSpread = .85f, Attack = .5f, Decay = .5f, Sustain = .85f,
            Release = 1.1f, Cutoff = cutoff, BreathNoise = .05f, VibratoRate = 4.6f, VibratoCents = 9f, VibratoDelay = .4f,
        };
    }
}
