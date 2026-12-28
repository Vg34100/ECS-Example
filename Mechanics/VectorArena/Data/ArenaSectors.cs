using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>What a sector adds on top of its walls.</summary>
    public enum ArenaSectorHazard { None, Lasers, Darkness, Strikes, SweepLasers }

    /// <summary>A blinking hazard laser of a sector (HazardLaserComponent numbers).</summary>
    public readonly struct ArenaSectorLaser
    {
        public readonly Vector2 Start, End;
        public readonly float Cycle, On, Warning, Phase, Sweep;
        public ArenaSectorLaser(Vector2 start, Vector2 end, float cycle, float on, float warning, float phase = 0f, float sweep = 0f)
        { Start = start; End = end; Cycle = cycle; On = on; Warning = warning; Phase = phase; Sweep = sweep; }
    }

    /// <summary>One Arcade sector: a name, a colour, walls, a hazard and its music track (null = the wave-band rotation).</summary>
    public sealed class ArenaSectorDefinition
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        /// <summary>The banner's one plain line ("Pillars break up the open floor.").</summary>
        public string Line { get; init; } = "";
        public Color Accent { get; init; } = Color.White;
        public Rectangle[] Walls { get; init; } = Array.Empty<Rectangle>();
        public ArenaSectorHazard Hazard { get; init; }
        public ArenaSectorLaser[] Lasers { get; init; } = Array.Empty<ArenaSectorLaser>();
        /// <summary>Music track id (VectorMusicTracks), or null for the wave-band rotation (sector 1 keeps today's music).</summary>
        public string Track { get; init; }
    }

    /// <summary>
    /// Arcade SECTORS (vr2, approved plan): every 10 waves the arena changes. Sector 1 (waves 1-10) is today's open arena;
    /// sectors 2-6 add walls and one hazard each, then the list repeats as a variation (mirrored walls, faster hazards).
    /// Walls and hazards lower for every boss fight and come back after it. All numbers live here.
    /// </summary>
    public static class ArenaSectors
    {
        public const int WavesPerSector = 10;
        /// <summary>The Arcade arena (VectorArenaConfig).</summary>
        public static readonly Rectangle Arena = new(0, 0, 960, 540);

        /// <summary>Seconds the new walls show as outlines before they turn solid (the banner shows meanwhile; waves wait).</summary>
        public const float TransitionSeconds = 1.8f;
        /// <summary>Seconds the walls take to come back after a boss (outline first, no banner).</summary>
        public const float RaiseSeconds = 1.0f;
        /// <summary>Hazard damage per touch / strike.</summary>
        public const float HazardDamage = 1f;
        /// <summary>BOMBARD strikes: every N seconds one strike aimed near the ship, with this warning and radius.</summary>
        public const float StrikeInterval = 3.0f, StrikeWarning = 1.15f, StrikeRadius = 48f, StrikeLead = .35f;
        /// <summary>BLACKOUT: overlay far from light, the cap near the ship, and the ship's light.</summary>
        public const float Darkness = .78f, DarknessNearViewer = .45f, DarknessViewerRadius = 240f, ShipLightRadius = 300f;
        /// <summary>Later cycles (sector 7+): hazards run this much faster each time round (floor <see cref="MinCycleScale"/>).</summary>
        public const float CycleSpeedUp = .85f, MinCycleScale = .6f;

        private static Rectangle R(int x, int y, int w, int h) => new(x, y, w, h);

        public static readonly ArenaSectorDefinition[] All =
        {
            new() { Id = "grid", Name = "THE GRID", Line = "Open floor. Learn the waves.", Accent = new Color(120, 232, 255) },
            new()
            {
                Id = "pillars", Name = "PILLARS", Line = "Pillars break up the floor. Shots stop on them, yours too.", Accent = new Color(96, 214, 226),
                Walls = new[] { R(176, 104, 52, 52), R(454, 74, 52, 52), R(732, 104, 52, 52), R(176, 384, 52, 52), R(454, 414, 52, 52), R(732, 384, 52, 52) },
                Track = VectorMusicTracks.Overclock,
            },
            new()
            {
                Id = "lanes", Name = "LANES", Line = "Three lanes. The outer ones fill with lasers: watch the flicker.", Accent = new Color(255, 196, 92),
                Walls = new[] { R(110, 168, 300, 22), R(550, 168, 300, 22), R(110, 350, 300, 22), R(550, 350, 300, 22) },
                Hazard = ArenaSectorHazard.Lasers,
                Lasers = new[]
                {
                    new ArenaSectorLaser(new Vector2(24, 84), new Vector2(936, 84), 7f, 1.4f, 1.1f, 0f),
                    new ArenaSectorLaser(new Vector2(24, 456), new Vector2(936, 456), 7f, 1.4f, 1.1f, 3.5f),
                },
                Track = VectorMusicTracks.Redline,
            },
            new()
            {
                Id = "blackout", Name = "BLACKOUT", Line = "The lights are out. Your ship carries the only one.", Accent = new Color(170, 120, 255),
                Walls = new[] { R(226, 146, 72, 72), R(662, 146, 72, 72), R(226, 322, 72, 72), R(662, 322, 72, 72) },
                Hazard = ArenaSectorHazard.Darkness,
                Track = VectorMusicTracks.LowLight,
            },
            new()
            {
                Id = "bombard", Name = "BOMBARD", Line = "Strikes fall where you stand. Keep moving.", Accent = new Color(255, 140, 72),
                Walls = new[] { R(296, 110, 40, 130), R(624, 300, 40, 130) },
                Hazard = ArenaSectorHazard.Strikes,
                Track = VectorMusicTracks.Fallout,
            },
            new()
            {
                Id = "crossfire", Name = "CROSSFIRE", Line = "Two beams sweep out of the core. Cross when they blink off.", Accent = new Color(255, 96, 110),
                Walls = new[] { R(452, 242, 56, 56), R(150, 112, 100, 36), R(710, 112, 100, 36), R(150, 392, 100, 36), R(710, 392, 100, 36) },
                Hazard = ArenaSectorHazard.SweepLasers,
                Lasers = new[]
                {
                    new ArenaSectorLaser(new Vector2(452, 270), new Vector2(40, 270), 6f, 2f, 1.1f, 0f, .9f),
                    new ArenaSectorLaser(new Vector2(508, 270), new Vector2(920, 270), 6f, 2f, 1.1f, 3f, .9f),
                },
                Track = VectorMusicTracks.Pressure,
            },
        };

        public static int Count => All.Length;

        /// <summary>0-based sector number of a wave (waves 1-10 = 0, 11-20 = 1...; wave 0 counts as the first).</summary>
        public static int IndexForWave(int wave) => Math.Max(0, wave - 1) / WavesPerSector;
        /// <summary>The first wave of sector number <paramref name="index"/>.</summary>
        public static int FirstWave(int index) => Math.Max(0, index) * WavesPerSector + 1;
        public static ArenaSectorDefinition Definition(int index) => All[Math.Max(0, index) % All.Length];
        /// <summary>How many times the list has gone round before this sector (0 the first time).</summary>
        public static int Cycle(int index) => Math.Max(0, index) / All.Length;
        public static ArenaSectorDefinition ForWave(int wave) => Definition(IndexForWave(wave));

        /// <summary>Hazard timers scale (1 the first time round, faster on later cycles).</summary>
        public static float CycleScale(int index) => Math.Max(MinCycleScale, MathF.Pow(CycleSpeedUp, Cycle(index)));

        /// <summary>Later cycles mirror the walls top to bottom (a variation on the same sector).</summary>
        public static bool Mirrored(int index) => Cycle(index) % 2 == 1;

        public static Rectangle[] WallsFor(int index)
        {
            var walls = Definition(index).Walls;
            if (!Mirrored(index)) return walls;
            return walls.Select(w => new Rectangle(w.X, Arena.Bottom - (w.Y - Arena.Top) - w.Height, w.Width, w.Height)).ToArray();
        }

        public static ArenaSectorLaser[] LasersFor(int index)
        {
            var lasers = Definition(index).Lasers;
            float scale = CycleScale(index);
            bool mirror = Mirrored(index);
            Vector2 M(Vector2 p) => mirror ? new Vector2(p.X, Arena.Bottom - (p.Y - Arena.Top)) : p;
            return lasers.Select(l => new ArenaSectorLaser(M(l.Start), M(l.End), l.Cycle * scale, l.On, l.Warning * Math.Max(.8f, scale), l.Phase * scale, l.Sweep / scale)).ToArray();
        }

        /// <summary>"SECTOR 3" (1-based).</summary>
        public static string Label(int index) => $"SECTOR {index + 1}";

        /// <summary>The sector's name, with a mark on later cycles ("PILLARS", "PILLARS MK 2").</summary>
        public static string NameOf(int index) => Cycle(index) == 0 ? Definition(index).Name : $"{Definition(index).Name} MK {Cycle(index) + 1}";

        /// <summary>True when <paramref name="point"/> (padded by <paramref name="pad"/>) is inside one of the sector's walls.</summary>
        public static bool InsideWall(int index, Vector2 point, float pad = 0f)
        {
            foreach (var w in WallsFor(index))
                if (point.X >= w.Left - pad && point.X <= w.Right + pad && point.Y >= w.Top - pad && point.Y <= w.Bottom + pad) return true;
            return false;
        }

        /// <summary>Where to put something that ended up inside a wall: the nearest point just outside it (inside the arena).</summary>
        public static Vector2 PushOut(IEnumerable<Rectangle> walls, Vector2 point, float pad)
        {
            foreach (var w in walls)
            {
                if (point.X < w.Left - pad || point.X > w.Right + pad || point.Y < w.Top - pad || point.Y > w.Bottom + pad) continue;
                float left = point.X - (w.Left - pad), right = w.Right + pad - point.X, up = point.Y - (w.Top - pad), down = w.Bottom + pad - point.Y;
                float min = Math.Min(Math.Min(left, right), Math.Min(up, down));
                if (min == left && w.Left - pad > Arena.Left + pad) point.X = w.Left - pad - 1f;
                else if (min == right && w.Right + pad < Arena.Right - pad) point.X = w.Right + pad + 1f;
                else if (min == up && w.Top - pad > Arena.Top + pad) point.Y = w.Top - pad - 1f;
                else point.Y = w.Bottom + pad + 1f;
            }
            return point;
        }
    }
}
