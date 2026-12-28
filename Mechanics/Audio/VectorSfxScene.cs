using System.Collections.Generic;
using System.IO;

namespace ECS_Base.Mechanics.Audio
{
    /// <summary>
    /// Offline before/after mix of VECTOR's combat sounds from a recorded scene (<see cref="SoundEventRecorder"/>; the
    /// simulator writes one with <c>--record-sfx</c>). CLASSIC = the rules before 2026-12-27 (every bounce and beam hit a
    /// full 0.75 hit chirp, deaths and crits never limited); CURRENT = <see cref="VectorSfxRules"/>.
    /// Command line: <c>ECS-Base.exe --render-sfx-scene &lt;events.txt&gt; &lt;out dir&gt;</c> writes before.wav and after.wav.
    /// </summary>
    public static class VectorSfxScene
    {
        public static float[] Mix(IReadOnlyList<SoundEventRecorder.SoundEvent> events, bool classic, out double seconds)
        {
            var laser = VectorSoundSynthesizer.GenerateLaserPcm();
            var explosion = VectorSoundSynthesizer.GenerateExplosionPcm();
            var hit = VectorSoundSynthesizer.GenerateHitPcm();
            var crit = VectorSoundSynthesizer.GenerateCritPingPcm();
            var bounce = VectorSoundSynthesizer.GenerateBounceTickPcm();
            // Fresh throttles with the live parameters (the static ones keep live state).
            SoundThrottle Copy(SoundThrottle t) => new SoundThrottle(t.Window, t.MaxVoices, t.VoiceLength, t.DuckPerVoice, t.DuckFloor);
            var laserRule = Copy(VectorSfxRules.Laser);
            var rules = new Dictionary<string, SoundThrottle>
            {
                ["bounce"] = Copy(VectorSfxRules.Bounce), ["explosion"] = Copy(VectorSfxRules.Explosion),
                ["crit"] = Copy(VectorSfxRules.Crit), ["enemyhit"] = Copy(VectorSfxRules.EnemyHit),
            };
            var voices = new List<SfxSceneRenderer.Voice>();
            seconds = 1.0;
            const float master = .85f * .9f; // default Master x SFX
            foreach (var e in events)
            {
                seconds = System.Math.Max(seconds, e.Time + .5);
                if (e.Sound == "laser")
                {
                    double gap = System.Math.Min(1.0, laserRule.SinceLast(e.Time));
                    if (laserRule.TryPlay(e.Time, out _))
                        voices.Add(new SfxSceneRenderer.Voice(e.Time, laser, master * VectorSfxRules.LaserVolume * (gap < VectorSfxRules.LaserDuckGap ? VectorSfxRules.LaserDuck : 1f)));
                    continue;
                }
                if (e.Sound == "hurt") { voices.Add(new SfxSceneRenderer.Voice(e.Time, hit, master * .75f)); continue; }
                if (classic)
                {
                    switch (e.Sound)
                    {
                        case "bounce": case "enemyhit": voices.Add(new SfxSceneRenderer.Voice(e.Time, hit, master * .75f)); break;
                        case "explosion": voices.Add(new SfxSceneRenderer.Voice(e.Time, explosion, master * .85f)); break;
                        case "crit": voices.Add(new SfxSceneRenderer.Voice(e.Time, crit, master * .6f)); break;
                    }
                    continue;
                }
                if (!rules.TryGetValue(e.Sound, out var rule) || !rule.TryPlay(e.Time, out float duck)) continue;
                switch (e.Sound)
                {
                    case "bounce": voices.Add(new SfxSceneRenderer.Voice(e.Time, bounce, master * VectorSfxRules.BounceVolume * duck)); break;
                    case "enemyhit": voices.Add(new SfxSceneRenderer.Voice(e.Time, hit, master * VectorSfxRules.EnemyHitVolume * duck)); break;
                    case "explosion": voices.Add(new SfxSceneRenderer.Voice(e.Time, explosion, master * VectorSfxRules.ExplosionVolume * duck)); break;
                    case "crit": voices.Add(new SfxSceneRenderer.Voice(e.Time, crit, master * VectorSfxRules.CritVolume * duck)); break;
                }
            }
            return SfxSceneRenderer.Mix(voices, seconds, VectorSoundSynthesizer.SampleRate);
        }

        public static int Render(string eventsPath, string outDir)
        {
            var events = SoundEventRecorder.Load(eventsPath);
            Directory.CreateDirectory(outDir);
            foreach (bool classic in new[] { true, false })
            {
                var mix = Mix(events, classic, out _);
                SfxSceneRenderer.WriteWav(Path.Combine(outDir, classic ? "before.wav" : "after.wav"), mix, VectorSoundSynthesizer.SampleRate);
                System.Console.WriteLine($"[sfx] {(classic ? "before" : "after")}: rms {SfxSceneRenderer.Rms(mix):0.000}, {events.Count} events");
            }
            return 0;
        }
    }
}
