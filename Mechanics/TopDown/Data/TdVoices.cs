using System.Collections.Generic;
using ECS_Base.Mechanics.Audio;

namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>A speaker's voice: which blip, its pitch (-1..1), loudness, and how far each blip wanders in pitch.</summary>
    public readonly struct TdVoice
    {
        public readonly string Sound;
        public readonly float Pitch, Volume, Wobble;
        public TdVoice(string sound, float pitch, float volume = 0.5f, float wobble = 0.08f) { Sound = sound; Pitch = pitch; Volume = volume; Wobble = wobble; }
    }

    /// <summary>
    /// Voice blips per portrait id (round 4): a short synthesized tone played every couple of letters while a page types.
    /// Each speaker gets a blip shape and pitch so they sound different without words. Silent under autoplay and tests.
    /// </summary>
    public static class TdVoices
    {
        public const string Soft = "voice-soft", Reed = "voice-reed", Pluck = "voice-pluck", Hollow = "voice-hollow", Chirp = "voice-chirp", Rumble = "voice-rumble";

        private static readonly TdVoice Default = new TdVoice(Soft, 0f, 0.4f);

        /// <summary>Portrait id -> voice. Ids without an entry use a soft middle voice.</summary>
        public static readonly Dictionary<string, TdVoice> ById = new Dictionary<string, TdVoice>
        {
            // main game
            [TdWorld.ElderId] = new TdVoice(Reed, -0.35f),
            [TdWorld.FisherId] = new TdVoice(Soft, -0.15f),
            [TdWorld.ScoutId] = new TdVoice(Pluck, 0.25f),
            [TdWorld.ShopkeeperId] = new TdVoice(Pluck, 0.05f),
            [TdWorld.HermitId] = new TdVoice(Rumble, -0.2f),
            ["sign"] = new TdVoice(Soft, -0.5f, 0.25f, 0f),
            // pitches (ids in Pitches/TdPitchText)
            ["ansel"] = new TdVoice(Rumble, -0.45f, 0.5f, 0.05f),
            ["moll"] = new TdVoice(Soft, 0.2f, 0.45f, 0.12f),
            ["tamsin"] = new TdVoice(Chirp, 0.55f, 0.45f, 0.15f),
            ["warden"] = new TdVoice(Hollow, -0.6f, 0.55f, 0.25f),
            ["hush"] = new TdVoice(Hollow, -0.3f, 0.4f, 0.3f),
            ["lamp"] = new TdVoice(Pluck, 0.4f, 0.3f, 0f),
            ["changeling-fern"] = new TdVoice(Chirp, 0.35f),
            ["changeling-soot"] = new TdVoice(Hollow, 0.2f, 0.45f, 0.1f),
            ["changeling-burl"] = new TdVoice(Pluck, 0.15f),
            ["reeve"] = new TdVoice(Reed, -0.25f, 0.5f, 0.04f),
            ["dilly"] = new TdVoice(Chirp, 0.6f),
            ["gran"] = new TdVoice(Soft, -0.3f),
            ["mossling"] = new TdVoice(Chirp, 0.8f, 0.35f, 0.2f),
            ["hob"] = new TdVoice(Rumble, -0.35f),
            ["vey"] = new TdVoice(Pluck, 0.1f),
            ["kit"] = new TdVoice(Chirp, 0.5f),
            ["beast"] = new TdVoice(Rumble, -0.9f, 0.6f, 0.05f),
        };

        public static TdVoice For(string id) => id != null && ById.TryGetValue(id, out var v) ? v : Default;

        private static int _blips;

        /// <summary>One blip in the speaker's voice (a small pitch wander so a run of blips sounds like talking).</summary>
        public static void Blip(string id)
        {
            var v = For(id);
            EnsureRegistered();
            float wander = ((_blips++ * 7919) % 5 - 2) / 2f * v.Wobble;
            TdSounds.Play(v.Sound, v.Volume, System.Math.Clamp(v.Pitch + wander, -1f, 1f));
        }

        private static bool _registered;

        private static void EnsureRegistered()
        {
            if (_registered) return;
            _registered = true;
            var bank = TdSounds.Bank;
            if (!bank.Has(Soft)) bank.Register(Soft, () => SynthSfxBank.Tone(520f, 500f, 0.045f, wave: 2, volume: 0.16f, decay: 7f));
            if (!bank.Has(Reed)) bank.Register(Reed, () => SynthSfxBank.Tone(400f, 380f, 0.05f, wave: 1, volume: 0.13f, decay: 6f));
            if (!bank.Has(Pluck)) bank.Register(Pluck, () => SynthSfxBank.Tone(700f, 560f, 0.035f, wave: 3, volume: 0.15f, decay: 10f));
            if (!bank.Has(Hollow)) bank.Register(Hollow, () => SynthSfxBank.Tone(260f, 240f, 0.09f, wave: 0, noise: 0.25f, volume: 0.16f, decay: 4f));
            if (!bank.Has(Chirp)) bank.Register(Chirp, () => SynthSfxBank.Tone(900f, 1150f, 0.03f, wave: 2, volume: 0.14f, decay: 9f));
            if (!bank.Has(Rumble)) bank.Register(Rumble, () => SynthSfxBank.Tone(220f, 200f, 0.06f, wave: 1, noise: 0.1f, volume: 0.15f, decay: 5f));
        }
    }
}
