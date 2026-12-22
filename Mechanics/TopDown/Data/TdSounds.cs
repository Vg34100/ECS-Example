using ECS_Base.Mechanics.Audio;

namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>THORNVALE's sound effects (synthesized on first use; silent under autoplay and tests).</summary>
    public static class TdSounds
    {
        public const string Swing = "swing", Hit = "hit", Clink = "clink", Kill = "kill", Hurt = "hurt", Glint = "glint",
            Heart = "heart", Key = "key", Item = "item", Unlock = "unlock", Blast = "blast", Dash = "dash", Hook = "hook",
            HookHit = "hookhit", Cut = "cut", Fall = "fall", Menu = "menu", Confirm = "confirm", Text = "text", Stairs = "stairs",
            Roar = "roar", Secret = "secret", Deny = "deny", Shutter = "shutter", Plant = "plant", Spit = "spit", Smash = "smash";

        private static SynthSfxBank _bank;

        public static SynthSfxBank Bank => _bank ??= Build();

        public static void Play(string name, float volume = 1f, float pitch = 0f) => Bank.Play(name, volume, pitch);

        private static SynthSfxBank Build()
        {
            var bank = new SynthSfxBank { Volume = () => TdSaveStore.Settings.SfxVolume };
            bank.Register(Swing, () => SynthSfxBank.Tone(900f, 300f, 0.09f, wave: 0, noise: 0.55f, volume: 0.35f, decay: 5f))
                .Register(Hit, () => SynthSfxBank.Tone(320f, 90f, 0.11f, wave: 1, noise: 0.35f, volume: 0.45f, decay: 6f))
                .Register(Clink, () => SynthSfxBank.Tone(1800f, 1500f, 0.12f, wave: 2, volume: 0.35f, decay: 9f))
                .Register(Kill, () => SynthSfxBank.Tone(500f, 60f, 0.25f, wave: 1, noise: 0.5f, volume: 0.45f, decay: 4f))
                .Register(Hurt, () => SynthSfxBank.Tone(260f, 120f, 0.22f, wave: 3, noise: 0.2f, volume: 0.5f, decay: 3f))
                .Register(Glint, () => SynthSfxBank.Jingle(new[] { (1320f, 0.05f), (1760f, 0.08f) }, wave: 0, volume: 0.3f))
                .Register(Heart, () => SynthSfxBank.Jingle(new[] { (660f, 0.06f), (880f, 0.1f) }, wave: 2, volume: 0.35f))
                .Register(Key, () => SynthSfxBank.Jingle(new[] { (988f, 0.06f), (1319f, 0.06f), (1568f, 0.1f) }, wave: 2, volume: 0.35f))
                .Register(Item, () => SynthSfxBank.Jingle(new[] { (523f, 0.12f), (659f, 0.12f), (784f, 0.12f), (1047f, 0.35f) }, wave: 2, volume: 0.42f))
                .Register(Secret, () => SynthSfxBank.Jingle(new[] { (784f, 0.08f), (740f, 0.08f), (622f, 0.08f), (440f, 0.08f), (415f, 0.08f), (659f, 0.08f), (831f, 0.08f), (1047f, 0.2f) }, wave: 2, volume: 0.35f))
                .Register(Unlock, () => SynthSfxBank.Tone(200f, 420f, 0.18f, wave: 1, noise: 0.3f, volume: 0.4f, decay: 4f))
                .Register(Shutter, () => SynthSfxBank.Tone(140f, 90f, 0.2f, wave: 1, noise: 0.5f, volume: 0.4f, decay: 4f))
                .Register(Blast, () => SynthSfxBank.Tone(120f, 30f, 0.45f, wave: 0, noise: 0.85f, volume: 0.6f, decay: 3f))
                .Register(Dash, () => SynthSfxBank.Tone(300f, 700f, 0.14f, wave: 0, noise: 0.7f, volume: 0.3f, decay: 4f))
                .Register(Hook, () => SynthSfxBank.Tone(600f, 1200f, 0.12f, wave: 1, volume: 0.25f, decay: 5f))
                .Register(HookHit, () => SynthSfxBank.Tone(1400f, 900f, 0.08f, wave: 2, volume: 0.35f, decay: 8f))
                .Register(Cut, () => SynthSfxBank.Tone(2000f, 800f, 0.07f, wave: 0, noise: 0.9f, volume: 0.25f, decay: 6f))
                .Register(Smash, () => SynthSfxBank.Tone(200f, 60f, 0.3f, wave: 1, noise: 0.8f, volume: 0.5f, decay: 4f))
                .Register(Fall, () => SynthSfxBank.Tone(700f, 120f, 0.45f, wave: 2, volume: 0.35f, decay: 2f))
                .Register(Menu, () => SynthSfxBank.Tone(880f, 880f, 0.04f, wave: 1, volume: 0.18f, decay: 6f))
                .Register(Confirm, () => SynthSfxBank.Jingle(new[] { (880f, 0.05f), (1320f, 0.08f) }, wave: 1, volume: 0.22f))
                .Register(Text, () => SynthSfxBank.Tone(620f, 620f, 0.025f, wave: 1, volume: 0.12f, decay: 6f))
                .Register(Stairs, () => SynthSfxBank.Jingle(new[] { (392f, 0.07f), (330f, 0.07f), (262f, 0.12f) }, wave: 2, volume: 0.3f))
                .Register(Roar, () => SynthSfxBank.Tone(110f, 70f, 0.7f, wave: 3, noise: 0.4f, volume: 0.5f, decay: 2f))
                .Register(Deny, () => SynthSfxBank.Tone(180f, 160f, 0.15f, wave: 1, volume: 0.3f, decay: 3f))
                .Register(Plant, () => SynthSfxBank.Tone(400f, 250f, 0.06f, wave: 2, volume: 0.3f, decay: 6f))
                .Register(Spit, () => SynthSfxBank.Tone(500f, 900f, 0.08f, wave: 0, noise: 0.4f, volume: 0.25f, decay: 6f));
            return bank;
        }
    }
}
