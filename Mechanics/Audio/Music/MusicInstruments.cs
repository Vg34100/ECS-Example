namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// Ready-made acoustic-ish patches (2026-12-24) that do not sound like VECTOR's saw synth: mallets, plucked strings,
    /// breathy winds, warm pads and soft basses. Each call returns a fresh patch; tweak the copy freely.
    /// </summary>
    public static class MusicInstruments
    {
        // ---------------------------------------------------------------- mallets and bells (FM)

        public static SynthPatch Marimba(float decay = .38f) => new SynthPatch
        {
            Model = SynthModel.Fm, FmRatio = 4f, FmIndex = 1.7f, FmIndexDecay = .035f, ExpDecay = true,
            Attack = .001f, Decay = decay, Sustain = 0f, Release = .12f, Cutoff = 7000f,
        };

        public static SynthPatch Kalimba() => new SynthPatch
        {
            Model = SynthModel.Fm, FmRatio = 5.9f, FmIndex = 1.3f, FmIndexDecay = .025f, ExpDecay = true,
            Attack = .001f, Decay = .55f, Sustain = 0f, Release = .2f, Cutoff = 6500f,
        };

        public static SynthPatch Vibraphone() => new SynthPatch
        {
            Model = SynthModel.Fm, FmRatio = 4f, FmIndex = .9f, FmIndexDecay = .12f, FmIndexSustain = .08f, ExpDecay = true,
            Attack = .002f, Decay = 1.3f, Sustain = 0f, Release = .5f, Cutoff = 6000f, TremoloRate = 5.2f, TremoloDepth = .22f,
        };

        public static SynthPatch Celesta() => new SynthPatch
        {
            Model = SynthModel.Fm, FmRatio = 4f, FmIndex = 2.2f, FmIndexDecay = .05f, FmIndexSustain = .15f, ExpDecay = true,
            Attack = .001f, Decay = .8f, Sustain = 0f, Release = .35f, Cutoff = 8000f,
        };

        public static SynthPatch MusicBox() => new SynthPatch
        {
            Model = SynthModel.Fm, FmRatio = 7f, FmIndex = 1.4f, FmIndexDecay = .04f, ExpDecay = true,
            Attack = .001f, Decay = .9f, Sustain = 0f, Release = .4f, Cutoff = 9000f,
        };

        public static SynthPatch Glockenspiel() => new SynthPatch
        {
            Model = SynthModel.Fm, FmRatio = 3.5f, FmIndex = 1.8f, FmIndexDecay = .09f, FmIndexSustain = .2f, ExpDecay = true,
            Attack = .001f, Decay = 1.0f, Sustain = 0f, Release = .45f, Cutoff = 9000f,
        };

        public static SynthPatch Bell() => new SynthPatch
        {
            Model = SynthModel.Fm, FmRatio = 3.5f, FmIndex = 3f, FmIndexDecay = .5f, FmIndexSustain = .3f, ExpDecay = true,
            Attack = .002f, Decay = 2f, Sustain = 0f, Release = 1f, Cutoff = 7000f,
        };

        public static SynthPatch ElectricPiano() => new SynthPatch
        {
            Model = SynthModel.Fm, FmRatio = 1f, FmIndex = 1.6f, FmIndexDecay = .35f, FmIndexSustain = .2f, ExpDecay = true,
            Attack = .002f, Decay = 1.3f, Sustain = .08f, Release = .35f, Cutoff = 5000f, TremoloRate = 4.5f, TremoloDepth = .1f,
        };

        // ---------------------------------------------------------------- plucked strings (Karplus-Strong)

        public static SynthPatch Harp() => new SynthPatch
        {
            Model = SynthModel.Pluck, PluckBrightness = .5f, PluckDecay = 2.4f, Gain = 2.4f,
            Attack = .002f, Decay = .1f, Sustain = 1f, Release = .8f, Cutoff = 5200f,
        };

        public static SynthPatch NylonGuitar() => new SynthPatch
        {
            Model = SynthModel.Pluck, PluckBrightness = .38f, PluckDecay = 1.7f, Gain = 2.4f,
            Attack = .002f, Decay = .1f, Sustain = 1f, Release = .3f, Cutoff = 3800f,
        };

        public static SynthPatch Pizzicato() => new SynthPatch
        {
            Model = SynthModel.Pluck, PluckBrightness = .3f, PluckDecay = .45f, Gain = 2.4f,
            Attack = .002f, Decay = .1f, Sustain = 1f, Release = .12f, Cutoff = 3200f,
        };

        /// <summary>Bright, short pluck (banjo / mandolin-ish).</summary>
        public static SynthPatch BrightPluck() => new SynthPatch
        {
            Model = SynthModel.Pluck, PluckBrightness = .8f, PluckDecay = .8f, Gain = 3f,
            Attack = .001f, Decay = .1f, Sustain = 1f, Release = .15f, Cutoff = 6500f,
        };

        public static SynthPatch UprightBass() => new SynthPatch
        {
            Model = SynthModel.Pluck, PluckBrightness = .22f, PluckDecay = 1.1f, SubOctave = .25f,
            Attack = .003f, Decay = .1f, Sustain = 1f, Release = .12f, Cutoff = 1100f,
        };

        // ---------------------------------------------------------------- winds

        public static SynthPatch Flute() => new SynthPatch
        {
            Wave = SynthWave.Sine, BreathNoise = .11f, Attack = .07f, Decay = .3f, Sustain = .85f, Release = .22f, Cutoff = 5000f,
            VibratoRate = 5f, VibratoCents = 14f, VibratoDelay = .3f,
        };

        public static SynthPatch Ocarina() => new SynthPatch
        {
            Wave = SynthWave.Triangle, BreathNoise = .07f, Attack = .045f, Decay = .25f, Sustain = .85f, Release = .18f, Cutoff = 1500f,
            VibratoRate = 5.5f, VibratoCents = 11f, VibratoDelay = .25f,
        };

        /// <summary>Hollow, reedy (clarinet-ish): a narrow pulse, darkened.</summary>
        public static SynthPatch Clarinet() => new SynthPatch
        {
            Wave = SynthWave.Square, BreathNoise = .04f, Attack = .04f, Decay = .3f, Sustain = .8f, Release = .15f, Cutoff = 1700f,
            VibratoRate = 4.8f, VibratoCents = 8f, VibratoDelay = .35f,
        };

        /// <summary>Squeeze-box: two detuned reeds with a slow wobble.</summary>
        public static SynthPatch Accordion() => new SynthPatch
        {
            Wave = SynthWave.Pulse, PulseWidth = .3f, Voices = 2, DetuneCents = 9f, StereoSpread = .3f, Attack = .03f, Decay = .2f,
            Sustain = .85f, Release = .12f, Cutoff = 2300f, TremoloRate = 6f, TremoloDepth = .12f,
        };

        public static SynthPatch Fiddle() => new SynthPatch
        {
            Wave = SynthWave.Saw, Attack = .06f, Decay = .2f, Sustain = .85f, Release = .15f, Cutoff = 2600f, BreathNoise = .02f,
            VibratoRate = 5.6f, VibratoCents = 18f, VibratoDelay = .18f,
        };

        /// <summary>Soft round brass (horn section stabs and swells).</summary>
        public static SynthPatch Horn() => new SynthPatch
        {
            Wave = SynthWave.Saw, Voices = 2, DetuneCents = 6f, StereoSpread = .3f, Attack = .05f, Decay = .25f, Sustain = .75f,
            Release = .2f, Cutoff = 900f, CutoffEnv = 1400f, FilterDecay = .18f, ExpDecay = false, BreathNoise = .015f,
        };

        // ---------------------------------------------------------------- pads and basses

        public static SynthPatch WarmPad(float cutoff = 1300f) => new SynthPatch
        {
            Wave = SynthWave.Saw, Voices = 4, DetuneCents = 9f, StereoSpread = .8f, Attack = .9f, Decay = .6f, Sustain = .85f,
            Release = 1.6f, Cutoff = cutoff, TremoloRate = .3f, TremoloDepth = .08f,
        };

        public static SynthPatch StringPad(float cutoff = 2400f) => new SynthPatch
        {
            Wave = SynthWave.Saw, Voices = 5, DetuneCents = 12f, StereoSpread = .9f, Attack = .45f, Decay = .5f, Sustain = .85f,
            Release = 1f, Cutoff = cutoff, VibratoRate = 5f, VibratoCents = 7f, VibratoDelay = .4f, BreathNoise = .01f,
        };

        /// <summary>Airy "ooh" pad.</summary>
        public static SynthPatch Choir() => new SynthPatch
        {
            Wave = SynthWave.Triangle, Voices = 3, DetuneCents = 10f, StereoSpread = .7f, Attack = .7f, Decay = .5f, Sustain = .85f,
            Release = 1.2f, Cutoff = 1600f, BreathNoise = .06f, VibratoRate = 4.5f, VibratoCents = 9f, VibratoDelay = .5f,
        };

        public static SynthPatch SoftBass() => new SynthPatch
        {
            Wave = SynthWave.Triangle, SubOctave = .3f, ExpDecay = true, Attack = .008f, Decay = .45f, Sustain = .45f, Release = .12f, Cutoff = 650f,
        };

        /// <summary>Round, bouncy bass (tuba / bassoon-ish blip): FM with the modulator an octave down.</summary>
        public static SynthPatch BouncyBass() => new SynthPatch
        {
            Model = SynthModel.Fm, FmRatio = 1f, FmIndex = 2.2f, FmIndexDecay = .07f, FmIndexSustain = .4f, ExpDecay = true,
            Attack = .006f, Decay = .3f, Sustain = .35f, Release = .08f, Cutoff = 1400f,
        };
    }
}
