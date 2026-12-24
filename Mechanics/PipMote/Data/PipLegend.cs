using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>What a level tile looks like and how it blocks.</summary>
    public enum PipTile : byte
    {
        Empty, Ground, Stone, OneWay, Spikes, Cracked, Prize, PrizeCoat, PrizeUsed, Red, Blue, Switch, Lantern, Thorns,
        /// <summary>Soft soil: solid, a ground pound breaks it (and the soil touching it).</summary>
        Soil,
        /// <summary>Nut block: solid; the ACORN HELM breaks it with a head-butt from below or a pound from above.</summary>
        Nut,
        /// <summary>Glowcap mushroom: a one-way platform only while Pip has the FIREFLY.</summary>
        Glowcap,
        /// <summary>Seed pod: solid; a Mote hit pops its power-up out (kind in <see cref="PipLayout.Pods"/>).</summary>
        Pod,
    }

    public enum PipSpawn : byte
    {
        Start, Flag, Goal, Seed, Sunstone, Heart, Coat, Sign, Npc,
        Beetle, Spikeshell, Hopper, Flitter, Spitter, Roller, Boss,
        /// <summary>Second exit (secret gate).</summary>
        SecretGoal,
        /// <summary>A power-up on a stand (Index = <see cref="PipPower"/>).</summary>
        Pedestal,
        /// <summary>Loose ceiling stone (boss arena): a ground pound shakes it down.</summary>
        CeilingStone,
        // Footage-bot hints: keep them last (the bot treats every kind from BotRight on as a hint).
        BotRight, BotLeft, BotJump, BotThrow, BotThrowUp, BotWait, BotDrop, BotShort,
        BotDive, BotJumpDive, BotSlide, BotPound, BotPoundJump, BotCatch, BotStop, BotHop,
    }

    public readonly struct PipSpawnPoint
    {
        public readonly PipSpawn Kind;
        public readonly Point Tile;
        /// <summary>Order among spawns of the same kind (sunstone index, sign index...).</summary>
        public readonly int Index;
        public PipSpawnPoint(PipSpawn kind, Point tile, int index) { Kind = kind; Tile = tile; Index = index; }
    }

    /// <summary>A parsed level: tiles + spawn points.</summary>
    public sealed class PipLayout
    {
        public int Width, Height;
        public PipTile[] Tiles;
        public List<PipSpawnPoint> Spawns = new List<PipSpawnPoint>();
        /// <summary>Seed pod tile -> the power-up inside.</summary>
        public Dictionary<Point, PipPower> Pods = new Dictionary<Point, PipPower>();
        public PipTile At(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? PipTile.Empty : Tiles[y * Width + x];
        public void Set(int x, int y, PipTile t) { if (x >= 0 && y >= 0 && x < Width && y < Height) Tiles[y * Width + x] = t; }
    }

    /// <summary>
    /// The level text legend.
    /// Tiles: <c>#</c> ground, <c>=</c> stone, <c>-</c> one-way (cloud / plank), <c>^</c> spikes, <c>*</c> thorns (hazard, solid),
    /// <c>X</c> cracked block (Mote breaks it), <c>?</c> prize block (seeds), <c>$</c> prize block (thorn coat),
    /// <c>R</c>/<c>B</c> red / blue switch blocks, <c>S</c> switch, <c>L</c> lantern, <c>%</c> soft soil (a ground pound breaks it).
    /// Things: <c>P</c> start, <c>F</c> checkpoint flag, <c>G</c> goal, <c>E</c> secret exit gate, <c>V</c> loose ceiling stone, <c>o</c> seed, <c>1 2 3</c> sunstones, <c>h</c> heart,
    /// <c>c</c> thorn coat (old), <c>!</c> sign, <c>@</c> character.
    /// Power-ups: pedestals <c>C</c> cape, <c>U</c> burr coat, <c>A</c> acorn helm, <c>Y</c> firefly; seed pods (Mote hits them)
    /// <c>5</c> cape, <c>6</c> burr, <c>7</c> helm, <c>8</c> firefly; <c>N</c> nut block (helm), <c>M</c> glowcap (firefly).
    /// Enemies: <c>w</c> beetle, <c>s</c> spikeshell, <c>f</c> hopper, <c>b</c> flitter, <c>p</c> spitter, <c>r</c> roller, <c>K</c> boss.
    /// Footage-bot hints (invisible): <c>&gt;</c> <c>&lt;</c> run right / left, <c>j</c> jump, <c>i</c> short hop, <c>t</c> throw ahead,
    /// <c>u</c> throw up, <c>q</c> wait for a platform then jump, <c>d</c> drop through, <c>k</c> dive now, <c>m</c> jump then dive,
    /// <c>y</c> belly slide, <c>n</c> jump then pound, <c>z</c> jump, pound, pound jump, <c>a</c> jump, throw ahead, dive and catch Mote,
    /// <c>e</c> stop and stand, <c>g</c> slide then slide hop.
    /// </summary>
    public static class PipLegend
    {
        public const int TileSize = 16;

        public static PipLayout Parse(string[] rows)
        {
            int height = rows.Length;
            int width = 0;
            foreach (var r in rows) width = Math.Max(width, r.Length);
            var layout = new PipLayout { Width = width, Height = height, Tiles = new PipTile[width * height] };
            var counts = new Dictionary<PipSpawn, int>();
            void Add(PipSpawn kind, int x, int y, int index = -1)
            {
                counts.TryGetValue(kind, out int n);
                layout.Spawns.Add(new PipSpawnPoint(kind, new Point(x, y), index >= 0 ? index : n));
                counts[kind] = n + 1;
            }
            for (int y = 0; y < height; y++)
            {
                string row = rows[y];
                for (int x = 0; x < width; x++)
                {
                    char ch = x < row.Length ? row[x] : '.';
                    PipTile tile = ch switch
                    {
                        '#' => PipTile.Ground,
                        '=' => PipTile.Stone,
                        '-' => PipTile.OneWay,
                        '^' => PipTile.Spikes,
                        '*' => PipTile.Thorns,
                        'X' => PipTile.Cracked,
                        '?' => PipTile.Prize,
                        '$' => PipTile.PrizeCoat,
                        'R' => PipTile.Red,
                        'B' => PipTile.Blue,
                        'S' => PipTile.Switch,
                        'L' => PipTile.Lantern,
                        '%' => PipTile.Soil,
                        'N' => PipTile.Nut,
                        'M' => PipTile.Glowcap,
                        '5' or '6' or '7' or '8' => PipTile.Pod,
                        _ => PipTile.Empty,
                    };
                    layout.Tiles[y * width + x] = tile;
                    switch (ch)
                    {
                        case 'P': Add(PipSpawn.Start, x, y); break;
                        case 'F': Add(PipSpawn.Flag, x, y); break;
                        case 'G': Add(PipSpawn.Goal, x, y); break;
                        case 'o': Add(PipSpawn.Seed, x, y); break;
                        case '1': Add(PipSpawn.Sunstone, x, y, 0); break;
                        case '2': Add(PipSpawn.Sunstone, x, y, 1); break;
                        case '3': Add(PipSpawn.Sunstone, x, y, 2); break;
                        case 'h': Add(PipSpawn.Heart, x, y); break;
                        case 'c': Add(PipSpawn.Coat, x, y); break;
                        case '!': Add(PipSpawn.Sign, x, y); break;
                        case '@': Add(PipSpawn.Npc, x, y); break;
                        case 'w': Add(PipSpawn.Beetle, x, y); break;
                        case 's': Add(PipSpawn.Spikeshell, x, y); break;
                        case 'f': Add(PipSpawn.Hopper, x, y); break;
                        case 'b': Add(PipSpawn.Flitter, x, y); break;
                        case 'p': Add(PipSpawn.Spitter, x, y); break;
                        case 'r': Add(PipSpawn.Roller, x, y); break;
                        case 'K': Add(PipSpawn.Boss, x, y); break;
                        case 'E': Add(PipSpawn.SecretGoal, x, y); break;
                        case 'V': Add(PipSpawn.CeilingStone, x, y); break;
                        case 'C': case 'U': case 'A': case 'Y': Add(PipSpawn.Pedestal, x, y, (int)PipPowers.PedestalOf(ch)); break;
                        case '5': case '6': case '7': case '8': layout.Pods[new Point(x, y)] = PipPowers.PodOf(ch); break;
                        case 'k': Add(PipSpawn.BotDive, x, y); break;
                        case 'm': Add(PipSpawn.BotJumpDive, x, y); break;
                        case 'y': Add(PipSpawn.BotSlide, x, y); break;
                        case 'n': Add(PipSpawn.BotPound, x, y); break;
                        case 'z': Add(PipSpawn.BotPoundJump, x, y); break;
                        case 'a': Add(PipSpawn.BotCatch, x, y); break;
                        case 'e': Add(PipSpawn.BotStop, x, y); break;
                        case 'g': Add(PipSpawn.BotHop, x, y); break;
                        case '>': Add(PipSpawn.BotRight, x, y); break;
                        case '<': Add(PipSpawn.BotLeft, x, y); break;
                        case 'j': Add(PipSpawn.BotJump, x, y); break;
                        case 'i': Add(PipSpawn.BotShort, x, y); break;
                        case 't': Add(PipSpawn.BotThrow, x, y); break;
                        case 'u': Add(PipSpawn.BotThrowUp, x, y); break;
                        case 'q': Add(PipSpawn.BotWait, x, y); break;
                        case 'd': Add(PipSpawn.BotDrop, x, y); break;
                    }
                }
            }
            return layout;
        }

        /// <summary>How a tile blocks with the switch in <paramref name="redSolid"/> state.</summary>
        public static TileCollision CollisionOf(PipTile tile, bool redSolid, bool glow = false) => tile switch
        {
            PipTile.Ground or PipTile.Stone or PipTile.Cracked or PipTile.Prize or PipTile.PrizeCoat or PipTile.PrizeUsed
                or PipTile.Switch or PipTile.Thorns or PipTile.Soil or PipTile.Nut or PipTile.Pod => TileCollision.Solid,
            PipTile.OneWay => TileCollision.OneWay,
            PipTile.Glowcap => glow ? TileCollision.OneWay : TileCollision.Empty,
            PipTile.Red => redSolid ? TileCollision.Solid : TileCollision.Empty,
            PipTile.Blue => redSolid ? TileCollision.Empty : TileCollision.Solid,
            _ => TileCollision.Empty,
        };

        public static TileCollisionMap BuildCollision(PipLayout layout, bool redSolid, bool glow = false)
        {
            var map = new TileCollisionMap(layout.Width, layout.Height, TileSize);
            for (int y = 0; y < layout.Height; y++)
                for (int x = 0; x < layout.Width; x++)
                    map.Set(x, y, CollisionOf(layout.At(x, y), redSolid, glow));
            return map;
        }
    }
}
