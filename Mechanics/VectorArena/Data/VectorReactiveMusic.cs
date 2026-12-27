using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// "The arena is the song" for GRID RUN, as data: which enemy roles bring in which reactive layer, how many of them
    /// make it fully present, and the quantized one-shots (kill pluck, shot tick). Music only: nothing here feeds
    /// back into gameplay. The mixer side is generic (Mechanics/Audio/Music: presence stems, MusicOneShot).
    /// </summary>
    public static class VectorReactiveMusic
    {
        /// <summary>One reactive layer: its presence key, and how many living enemies make it fully present.</summary>
        public readonly struct Layer
        {
            public readonly string Key;
            public readonly int Cap;
            public readonly string Description;
            public Layer(string key, int cap, string description) { Key = key; Cap = Math.Max(1, cap); Description = description; }
        }

        /// <summary>The 7 layers, in table order (index = position in <see cref="Keys"/>).</summary>
        public static readonly Layer[] Layers =
        {
            new Layer(VectorMusicTracks.ReactivePulse, 4, "swarmers: muted 16th pulse"),
            new Layer(VectorMusicTracks.ReactiveHats, 3, "shooters: 16th hi-hats"),
            new Layer(VectorMusicTracks.ReactiveArp, 2, "agile movers: pulse arpeggio"),
            new Layer(VectorMusicTracks.ReactiveStabs, 2, "heavies: offbeat chord stabs"),
            new Layer(VectorMusicTracks.ReactiveDrone, 1, "Sweeper: low A/E drone"),
            new Layer(VectorMusicTracks.ReactiveShimmer, 2, "Shielder/Warder: high shimmer pad"),
            new Layer(VectorMusicTracks.ReactiveToms, 1, "Bomber: falling tom pair"),
        };

        public static readonly string[] Keys = Layers.Select(l => l.Key).ToArray();
        public static int LayerCount => Layers.Length;

        /// <summary>Every enemy role's layer. A new role must be added here (ReactiveMusicTests checks the table is complete).</summary>
        public static readonly IReadOnlyDictionary<ArenaEnemyRole, string> RoleLayer = new Dictionary<ArenaEnemyRole, string>
        {
            [ArenaEnemyRole.Chaser] = VectorMusicTracks.ReactivePulse,
            [ArenaEnemyRole.Seeker] = VectorMusicTracks.ReactivePulse,
            [ArenaEnemyRole.Hunter] = VectorMusicTracks.ReactivePulse,
            [ArenaEnemyRole.Splitter] = VectorMusicTracks.ReactivePulse,
            [ArenaEnemyRole.Shooter] = VectorMusicTracks.ReactiveHats,
            [ArenaEnemyRole.Sprayer] = VectorMusicTracks.ReactiveHats,
            [ArenaEnemyRole.Turret] = VectorMusicTracks.ReactiveHats,
            [ArenaEnemyRole.Rayer] = VectorMusicTracks.ReactiveHats,
            [ArenaEnemyRole.Orbiter] = VectorMusicTracks.ReactiveArp,
            [ArenaEnemyRole.Charger] = VectorMusicTracks.ReactiveArp,
            [ArenaEnemyRole.Tank] = VectorMusicTracks.ReactiveStabs,
            [ArenaEnemyRole.Walls] = VectorMusicTracks.ReactiveStabs,
            [ArenaEnemyRole.Spikes] = VectorMusicTracks.ReactiveStabs,
            [ArenaEnemyRole.Sweeper] = VectorMusicTracks.ReactiveDrone,
            [ArenaEnemyRole.Shielder] = VectorMusicTracks.ReactiveShimmer,
            [ArenaEnemyRole.Warder] = VectorMusicTracks.ReactiveShimmer,
            [ArenaEnemyRole.Bomber] = VectorMusicTracks.ReactiveToms,
        };

        private static readonly Dictionary<ArenaEnemyRole, int> RoleIndex =
            RoleLayer.ToDictionary(p => p.Key, p => Array.IndexOf(Keys, p.Value));

        /// <summary>Index into <see cref="Layers"/> of a role's layer, -1 for an unmapped role.</summary>
        public static int LayerOf(ArenaEnemyRole role) => RoleIndex.TryGetValue(role, out int i) ? i : -1;

        /// <summary>Level of the first enemy of a layer; more enemies climb linearly to 1 at the layer's cap.</summary>
        public const float FirstEnemyLevel = .6f;
        /// <summary>Seconds for a layer to fall from full to silent once its enemies are gone (then the mixer waits for a bar line).</summary>
        public const float ReleaseSeconds = 1.5f;
        /// <summary>One-shots under the boss track: quieter, the boss theme leads.</summary>
        public const float BossOneShotGain = .5f;

        /// <summary>Presence level (0..1) of a layer with <paramref name="count"/> living enemies.</summary>
        public static float Level(int layer, int count)
        {
            if (count <= 0 || layer < 0 || layer >= Layers.Length) return 0f;
            int cap = Layers[layer].Cap;
            if (cap <= 1) return 1f;
            return Math.Min(1f, FirstEnemyLevel + (1f - FirstEnemyLevel) * (count - 1) / (cap - 1f));
        }

        /// <summary>Smoothing toward the counted levels: rises at once (the mixer quantizes the entry), falls over <see cref="ReleaseSeconds"/>.</summary>
        public static void Smooth(float[] levels, int[] counts, float deltaTime)
        {
            for (int i = 0; i < levels.Length && i < counts.Length; i++)
            {
                float target = Level(i, counts[i]);
                levels[i] = target >= levels[i] ? target : Math.Max(target, levels[i] - Math.Max(0f, deltaTime) / ReleaseSeconds);
            }
        }

        // ------------------------------------------------------------------ one-shots

        public const string KillPluck = "kill-pluck", ShotTick = "shot-tick";
        /// <summary>Highest chord-tone index of the kill pluck (two octaves and a bit over the root).</summary>
        public const int MaxKillIndex = 6;

        /// <summary>Kill pluck chord tone for a style chain: 1 kill = root, each further kill one chord tone up.</summary>
        public static int KillPluckIndex(int chain) => Math.Clamp(chain - 1, 0, MaxKillIndex);

        /// <summary>Shot ticks alternate root and fifth.</summary>
        public static int ShotTickIndex(int shot) => (shot & 1) == 0 ? 0 : 2;

        private static IReadOnlyList<MusicOneShot> _oneShots;
        public static IReadOnlyList<MusicOneShot> OneShots => _oneShots ??= new[]
        {
            new MusicOneShot
            {
                // A bright, short pulse pluck with a resonant filter blip: a "note" for every kill.
                Name = KillPluck, Gain = .2f, Octave = 4, LowestPitch = 57, HighestPitch = 96, NoteSeconds = .06f,
                GridSteps = 1, ToleranceSeconds = .025f, MaxVoices = 4, MinIntervalSeconds = .1f, MaxDelayGrids = 3,
                Patch = new SynthPatch
                {
                    Wave = SynthWave.Pulse, PulseWidth = .35f, Voices = 2, DetuneCents = 7f, StereoSpread = .5f,
                    Attack = .002f, Decay = .22f, Sustain = 0f, Release = .25f,
                    Cutoff = 1400f, CutoffEnv = 4200f, FilterDecay = .08f, Resonance = .35f
                }
            },
            new MusicOneShot
            {
                // Player shots: a soft, very short sine tick on the 8th grid, one at a time. Kept far under the laser.
                Name = ShotTick, Gain = .06f, Octave = 5, LowestPitch = 69, HighestPitch = 88, NoteSeconds = .02f,
                GridSteps = 2, ToleranceSeconds = .025f, MaxVoices = 1, MinIntervalSeconds = .2f, MaxDelayGrids = 0, Pan = -.1f,
                Patch = new SynthPatch { Wave = SynthWave.Sine, Attack = .002f, Decay = .05f, Sustain = 0f, Release = .04f, Cutoff = 3000f }
            },
            // Appended 2026-12-27 (never reorder: the first two are pinned by MusicEnginePinTests).
            new MusicOneShot
            {
                // Kill streak: a glassy FM pluck that climbs one scale degree per kill (see StreakRules).
                Name = KillStreak, Gain = .19f, Octave = 4, LowestPitch = 55, HighestPitch = 100, NoteSeconds = .05f,
                GridSteps = 1, ToleranceSeconds = .025f, MaxVoices = 3, MinIntervalSeconds = .085f, MaxDelayGrids = 2, Pan = .05f,
                Patch = new SynthPatch
                {
                    Model = SynthModel.Fm, FmRatio = 2f, FmIndex = 1.8f, FmIndexDecay = .05f, FmIndexSustain = .2f, ExpDecay = true,
                    Voices = 1, Attack = .002f, Decay = .28f, Sustain = 0f, Release = .2f, Cutoff = 6000f
                }
            },
        };

        // ------------------------------------------------------------------ kill streak (2026-12-27)

        public const string KillStreak = "kill-streak";
        /// <summary>Kill streak: a gap over 2 s starts from the bottom, climbs 12 scale degrees (just under two octaves), accent every 10th kill.</summary>
        public static readonly MusicStreak.Rules StreakRules = new MusicStreak.Rules(2f, 12, 10);
        /// <summary>Velocity of a normal / accented streak note.</summary>
        public const float StreakVelocity = .8f, StreakAccentVelocity = 1f;

        /// <summary>The quantized request for a streak note (scale degree of the playing track; accents an octave up).</summary>
        public static MusicOneShotRequest StreakRequest(MusicStreak.Note note) =>
            new MusicOneShotRequest(KillStreak, note.Accent ? note.Degree + 7 : note.Degree, note.Accent ? StreakAccentVelocity : StreakVelocity, MusicPitchMode.ScaleDegree);

        // ------------------------------------------------------------------ showcase

        /// <summary>One scripted arena event of the showcase "fight".</summary>
        public readonly struct FightEvent
        {
            public readonly double At;
            public readonly ArenaEnemyRole Role;
            /// <summary>+n spawns, -n kills (player kills, or self-destructs when <see cref="SelfDestruct"/>).</summary>
            public readonly int Change;
            public readonly bool SelfDestruct;
            public FightEvent(double at, ArenaEnemyRole role, int change, bool selfDestruct = false) { At = at; Role = role; Change = change; SelfDestruct = selfDestruct; }
        }

        public const double ShowcaseSeconds = 88, ShowcaseBossAt = 76;

        /// <summary>The scripted fight: waves of different roles arriving and dying, a multikill, an empty arena, then the boss.</summary>
        public static IReadOnlyList<FightEvent> ShowcaseFight()
        {
            var e = new List<FightEvent>();
            void Spawn(double t, ArenaEnemyRole r, int n = 1) => e.Add(new FightEvent(t, r, n));
            void Kill(double t, ArenaEnemyRole r, int n = 1) => e.Add(new FightEvent(t, r, -n));
            // Wave 1: chasers, then shooters.
            Spawn(1, ArenaEnemyRole.Chaser); Spawn(2, ArenaEnemyRole.Chaser); Spawn(3, ArenaEnemyRole.Chaser);
            Kill(6, ArenaEnemyRole.Chaser); Kill(7.2, ArenaEnemyRole.Chaser);
            Spawn(8, ArenaEnemyRole.Shooter, 2);
            Kill(9.1, ArenaEnemyRole.Chaser);
            Spawn(11, ArenaEnemyRole.Chaser, 2);
            Kill(13.5, ArenaEnemyRole.Chaser); Kill(14.6, ArenaEnemyRole.Shooter); Kill(15.4, ArenaEnemyRole.Chaser); Kill(17.2, ArenaEnemyRole.Shooter);
            // Wave 2: orbiters and seekers, a quick chain, then a Sweeper and a Tank.
            Spawn(19, ArenaEnemyRole.Orbiter, 2); Spawn(20, ArenaEnemyRole.Seeker, 3);
            Kill(23.0, ArenaEnemyRole.Seeker); Kill(23.4, ArenaEnemyRole.Seeker); Kill(23.9, ArenaEnemyRole.Seeker); Kill(24.6, ArenaEnemyRole.Orbiter);
            Spawn(26, ArenaEnemyRole.Sweeper); Spawn(27, ArenaEnemyRole.Tank);
            Kill(29.5, ArenaEnemyRole.Orbiter);
            // Wave 3: shield escorts and shooters around the heavies.
            Spawn(32, ArenaEnemyRole.Shielder); Spawn(32.5, ArenaEnemyRole.Warder); Spawn(33, ArenaEnemyRole.Shooter, 2);
            Kill(36, ArenaEnemyRole.Shooter); Kill(38, ArenaEnemyRole.Tank); Kill(39.5, ArenaEnemyRole.Shielder);
            Spawn(41, ArenaEnemyRole.Bomber, 2); Spawn(42, ArenaEnemyRole.Charger);
            Kill(43, ArenaEnemyRole.Shooter); Kill(44.5, ArenaEnemyRole.Warder);
            e.Add(new FightEvent(46.5, ArenaEnemyRole.Bomber, -1, selfDestruct: true));
            Kill(47.2, ArenaEnemyRole.Bomber); Kill(48, ArenaEnemyRole.Charger);
            // Wave 4: a crowd, ending in a five-kill burst (the rate limit keeps it musical).
            Spawn(50, ArenaEnemyRole.Chaser, 5); Spawn(51, ArenaEnemyRole.Sprayer, 2); Spawn(52, ArenaEnemyRole.Turret); Spawn(53, ArenaEnemyRole.Spikes);
            Kill(55, ArenaEnemyRole.Chaser); Kill(56.3, ArenaEnemyRole.Sprayer);
            Kill(58.0, ArenaEnemyRole.Chaser); Kill(58.1, ArenaEnemyRole.Chaser); Kill(58.25, ArenaEnemyRole.Chaser); Kill(58.4, ArenaEnemyRole.Chaser); Kill(58.6, ArenaEnemyRole.Sprayer);
            Kill(61, ArenaEnemyRole.Turret); Kill(62.5, ArenaEnemyRole.Spikes);
            // Only the Sweeper is left: drone and core.
            Kill(70, ArenaEnemyRole.Sweeper);
            return e.OrderBy(x => x.At).ToList();
        }

        public const double LayerTourStart = 4, LayerTourSlot = 5, LayerTourOn = 4;

        /// <summary>
        /// A ~40 s tour of the layers: GRID RUN's core loop alone for 4 s, then each layer (table order) on its own for
        /// 4 s with a 1 s gap of core only before the next. Exits use a 1-beat line and fade so the gaps stay clean.
        /// </summary>
        public static MusicShowcaseRender LayersRender(string fileName)
        {
            var presence = new List<MusicPresenceCue>();
            for (int i = 0; i < LayerCount; i++)
            {
                double on = LayerTourStart + i * LayerTourSlot;
                presence.Add(new MusicPresenceCue(on, Keys[i], 1f));
                presence.Add(new MusicPresenceCue(on + LayerTourOn, Keys[i], 0f));
            }
            return new MusicShowcaseRender
            {
                FileName = fileName, Seconds = LayerTourStart + LayerCount * LayerTourSlot + 1,
                Cues = new[] { new MusicCue(0, VectorMusicTracks.Combat, VectorMusicTracks.CombatIntensity(1, 0)) },
                PresenceEnabled = true, Presence = presence.ToArray(), OneShots = Array.Empty<MusicOneShotCue>(),
                PresenceExitBeats = 1, PresenceExitFadeBeats = 1f
            };
        }

        /// <summary>Wave number at a time of the scripted fight.</summary>
        public static int ShowcaseWave(double t) => t < 19 ? 1 : t < 32 ? 2 : t < 50 ? 3 : t < 66 ? 4 : 5;

        /// <summary>
        /// Turns the scripted fight into music cues exactly as <c>ArenaMusicSystem</c> does in game (same role table,
        /// smoothing, kill-pluck chain and intensity), sampled at 60 Hz. <paramref name="reactive"/> false renders the
        /// same fight with reactive music off.
        /// </summary>
        public static MusicShowcaseRender ShowcaseRender(string fileName, bool reactive)
        {
            var fight = ShowcaseFight();
            var counts = new int[LayerCount];
            var levels = new float[LayerCount];
            var sent = Enumerable.Repeat(-1f, LayerCount).ToArray();
            var cues = new List<MusicCue>();
            var presence = new List<MusicPresenceCue>();
            var shots = new List<MusicOneShotCue>();
            int next = 0, alive = 0, chain = 0, shotCount = 0;
            double chainUntil = 0, nextShot = 2.0;
            float lastIntensity = -1f;
            const double dt = 1.0 / 60.0;
            for (int frame = 0; frame * dt < ShowcaseSeconds; frame++)
            {
                double t = frame * dt;
                bool boss = t >= ShowcaseBossAt;
                while (next < fight.Count && fight[next].At <= t)
                {
                    var ev = fight[next++];
                    int layer = LayerOf(ev.Role);
                    counts[layer] = Math.Max(0, counts[layer] + ev.Change);
                    alive = Math.Max(0, alive + ev.Change);
                    if (ev.Change < 0 && !ev.SelfDestruct)
                        for (int k = 0; k < -ev.Change; k++)
                        {
                            chain = t <= chainUntil ? chain + 1 : 1;
                            chainUntil = t + Math.Min(5.0, 2.4 + chain * .12);
                            shots.Add(new MusicOneShotCue(t, new MusicOneShotRequest(KillPluck, KillPluckIndex(chain), .9f)));
                        }
                }
                // The player holds fire for 3 s, rests 1 s (a shot every 150 ms), until the boss arrives.
                if (!boss && t >= nextShot)
                {
                    if ((t - 2.0) % 4.0 < 3.0) shots.Add(new MusicOneShotCue(t, new MusicOneShotRequest(ShotTick, ShotTickIndex(shotCount++), 1f)));
                    nextShot += .15;
                }
                if (boss) Array.Clear(counts, 0, counts.Length);
                Smooth(levels, counts, (float)dt);
                for (int i = 0; i < LayerCount; i++)
                    if (Math.Abs(levels[i] - sent[i]) > .01f || (levels[i] == 0f && sent[i] != 0f))
                    {
                        presence.Add(new MusicPresenceCue(t, Keys[i], levels[i]));
                        sent[i] = levels[i];
                    }
                float intensity = boss ? VectorMusicTracks.BossIntensity(1f) : VectorMusicTracks.CombatIntensity(ShowcaseWave(t), alive);
                if (Math.Abs(intensity - lastIntensity) > .001f || (boss && cues.Count > 0 && cues[^1].Track != VectorMusicTracks.Boss))
                {
                    cues.Add(new MusicCue(t, boss ? VectorMusicTracks.Boss : VectorMusicTracks.Combat, intensity));
                    lastIntensity = intensity;
                }
            }
            // Kill plucks under the boss are ducked (none in this script, but keep the rule visible).
            var oneShots = shots.Select(s => new MusicOneShotCue(s.At, s.Request, s.At >= ShowcaseBossAt ? BossOneShotGain : 1f)).ToArray();
            return new MusicShowcaseRender
            {
                FileName = fileName, Seconds = ShowcaseSeconds, Cues = cues.ToArray(),
                PresenceEnabled = reactive, Presence = presence.ToArray(), OneShots = oneShots
            };
        }
    }
}
