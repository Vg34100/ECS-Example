using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// Plays <see cref="MusicTrack"/>s through one streaming <see cref="DynamicSoundEffectInstance"/>.
    /// Tracks are rendered on worker threads (<see cref="LoadAsync"/>); a track asked for before it is ready starts
    /// as soon as its render lands. Mixing happens on the game thread in small blocks, a few blocks ahead, so a
    /// slow frame doesn't starve the stream (BufferNeeded is not used: feeding only from Update keeps all mixer
    /// access on one thread apart from the render hand-off). Any audio-device failure just disables music.
    /// </summary>
    public sealed class ProceduralMusicPlayer : IDisposable
    {
        public const int BlockFrames = 2048;     // ~46 ms
        public const int BlocksAhead = 5;        // ~230 ms queued

        private static readonly List<ProceduralMusicPlayer> Live = new List<ProceduralMusicPlayer>();
        /// <summary>Tracks longer than this render through <see cref="LongRenderGate"/>.</summary>
        public const double LongTrackSeconds = 40.0;
        private static readonly System.Threading.SemaphoreSlim LongRenderGate = new System.Threading.SemaphoreSlim(2);

        private readonly object _sync = new object();
        private readonly MusicMixer _mixer = new MusicMixer();
        private readonly float[] _mixBuffer = new float[BlockFrames * 2];
        private readonly byte[][] _blocks = new byte[BlocksAhead + 2][];
        private int _nextBlock;
        private DynamicSoundEffectInstance _instance;
        private bool _failed;
        private bool _disposed;
        private Task _loading;

        public ProceduralMusicPlayer()
        {
            for (int i = 0; i < _blocks.Length; i++) _blocks[i] = new byte[BlockFrames * 4];
            lock (Live) Live.Add(this);
        }

        /// <summary>False once the audio device refused the stream.</summary>
        public bool IsAvailable => !_failed && !_disposed;
        public bool IsLoading => _loading != null && !_loading.IsCompleted;
        public string CurrentTrack { get { lock (_sync) return _mixer.CurrentTrack; } }
        public float CrossfadeSeconds { get => _mixer.CrossfadeSeconds; set { lock (_sync) _mixer.CrossfadeSeconds = value; } }
        public float StemFadeSeconds { get => _mixer.StemFadeSeconds; set { lock (_sync) _mixer.StemFadeSeconds = value; } }

        /// <summary>Renders each track on the thread pool (once). Safe to call before the game window exists.</summary>
        public Task LoadAsync(IEnumerable<MusicTrack> tracks, IEnumerable<MusicOneShot> oneShots = null)
        {
            if (_loading != null) return _loading;
            var jobs = new List<Task>();
            foreach (var oneShot in oneShots ?? Array.Empty<MusicOneShot>())
            {
                var o = oneShot;
                jobs.Add(Task.Run(() =>
                {
                    try
                    {
                        var rendered = MusicRenderer.RenderOneShot(o);
                        lock (_sync) _mixer.RegisterOneShot(rendered);
                    }
                    catch (Exception ex) { Console.WriteLine($"[music] render of one-shot {o.Name} failed: {ex.Message}"); }
                }));
            }
            foreach (var track in tracks)
            {
                var t = track;
                jobs.Add(Task.Run(async () =>
                {
                    // Long arranged tracks (2026-12-24) need ~0.1-0.2 GB of float scratch each while rendering:
                    // at most two of them render at once, so startup doesn't spike memory or hog every core.
                    bool gated = t.LoopSeconds > LongTrackSeconds;
                    if (gated) await LongRenderGate.WaitAsync().ConfigureAwait(false);
                    try
                    {
                        var rendered = MusicRenderer.Render(t);
                        lock (_sync) _mixer.Register(rendered);
                    }
                    catch (Exception ex) { Console.WriteLine($"[music] render of {t.Name} failed: {ex.Message}"); }
                    finally { if (gated) LongRenderGate.Release(); }
                }));
            }
            _loading = Task.WhenAll(jobs);
            return _loading;
        }

        public bool HasTrack(string name) { lock (_sync) return _mixer.HasTrack(name); }

        public void Play(string name, float fadeSeconds = -1f) { lock (_sync) _mixer.Play(name, fadeSeconds); }

        public void SetIntensity(float intensity) { lock (_sync) _mixer.Intensity = Math.Clamp(intensity, 0f, 1f); }

        /// <summary>Reactive layers on/off (off = presence stems use their intensity fallback, one-shots are ignored).</summary>
        public void SetPresenceEnabled(bool enabled) { lock (_sync) _mixer.PresenceEnabled = enabled; }

        public void SetPresence(string key, float level) { lock (_sync) _mixer.SetPresence(key, level); }

        public void SetOneShotGain(float gain) { lock (_sync) _mixer.OneShotGain = gain; }

        /// <summary>Queues a quantized one-shot note (see <see cref="MusicMixer.Trigger"/>). False when dropped.</summary>
        public bool Trigger(MusicOneShotRequest request) { lock (_sync) return _mixer.Trigger(request); }

        /// <summary>
        /// Where the audible music is: the mixer playhead minus the audio still queued in the stream.
        /// Note that one-shots can only land after the queued audio (~<see cref="BlocksAhead"/> blocks).
        /// </summary>
        public MusicClock Clock()
        {
            lock (_sync)
            {
                long queued = 0;
                try { if (_instance != null) queued = (long)_instance.PendingBufferCount * BlockFrames; } catch { }
                return _mixer.GetClock(queued);
            }
        }

        /// <summary>Call once per frame from the game thread: applies volume and keeps the stream fed.</summary>
        public void Update(float volume)
        {
            if (_failed || _disposed || AudioOutput.Silent) return;
            try
            {
                if (_instance == null)
                {
                    _instance = new DynamicSoundEffectInstance(MusicTrack.SampleRate, AudioChannels.Stereo);
                    TopUp();
                    _instance.Play();
                }
                _instance.Volume = Math.Clamp(volume, 0f, 1f);
                TopUp();
            }
            catch (Exception ex)
            {
                _failed = true;
                Console.WriteLine($"[music] disabled: {ex.Message}");
                try { _instance?.Dispose(); } catch { }
                _instance = null;
            }
        }

        private void TopUp()
        {
            lock (_sync)
            {
                var instance = _instance;
                if (instance == null || _disposed) return;
                while (instance.PendingBufferCount < BlocksAhead)
                {
                    _mixer.Mix(_mixBuffer, BlockFrames);
                    var block = _blocks[_nextBlock];
                    _nextBlock = (_nextBlock + 1) % _blocks.Length;
                    ToPcm16(_mixBuffer, block, BlockFrames * 2);
                    instance.SubmitBuffer(block, 0, block.Length);
                }
            }
        }

        public static void ToPcm16(float[] source, byte[] destination, int samples)
        {
            for (int i = 0; i < samples; i++)
            {
                short s = (short)Math.Clamp((int)MathF.Round(source[i] * 32767f), -32767, 32767);
                destination[i * 2] = (byte)(s & 0xFF);
                destination[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed) return;
                _disposed = true;
                try { _instance?.Stop(); _instance?.Dispose(); } catch { }
                _instance = null;
            }
            lock (Live) Live.Remove(this);
        }

        /// <summary>Stops every player (call when the game exits, before the audio device goes away).</summary>
        public static void DisposeAll()
        {
            ProceduralMusicPlayer[] players;
            lock (Live) players = Live.ToArray();
            foreach (var p in players) p.Dispose();
        }
    }
}
