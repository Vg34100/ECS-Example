using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Data
{
    public enum PipTheme : byte { Meadow, Sky, Ridge, Grove, Hollow, Cave, Den, Dusk, Falls }

    /// <summary>What kind of map stop a level is (main A-to-B, secret, boss, challenge trial, bonus room, gauntlet).</summary>
    public enum PipLevelKind : byte { Main, Secret, Boss, Challenge, Bonus, Gauntlet }

    /// <summary>A platform moving between two tile positions (top-left), size in tiles.</summary>
    public sealed class PipMoverDef
    {
        public Point From, To;
        public int Width = 3;
        public float Period = 4f;
        public float Phase;
        public bool OneWay;
        public PipMoverDef(int x, int y, int toX, int toY, int width = 3, float period = 4f, float phase = 0f, bool oneWay = false)
        {
            From = new Point(x, y); To = new Point(toX, toY); Width = width; Period = period; Phase = phase; OneWay = oneWay;
        }
    }

    /// <summary>A wind zone in tiles; gusts on for <see cref="OnFraction"/> of <see cref="Period"/> seconds.</summary>
    public sealed class PipWindDef
    {
        public Rectangle Tiles;
        public Vector2 Push;
        public float Period;
        public float OnFraction;
        public float Phase;
        public PipWindDef(int x, int y, int w, int h, float pushX, float pushY, float period = 4f, float onFraction = 0.5f, float phase = 0f)
        {
            Tiles = new Rectangle(x, y, w, h); Push = new Vector2(pushX, pushY); Period = period; OnFraction = onFraction; Phase = phase;
        }
    }

    /// <summary>One line of dialogue.</summary>
    public readonly struct PipLine
    {
        public readonly string Speaker;
        public readonly string Text;
        public PipLine(string speaker, string text) { Speaker = speaker; Text = text; }
    }

    /// <summary>
    /// One level as data. <see cref="Rows"/> is the map, one char per 16 px tile (legend in <see cref="PipLegend"/>);
    /// extras (moving platforms, wind, sign texts, NPC talk) are listed in order of appearance.
    /// </summary>
    public sealed class PipLevelDef
    {
        public string Id = "";
        public string Name = "";
        public string Gimmick = "";
        public PipTheme Theme;
        public string[] Rows = Array.Empty<string>();
        public List<PipMoverDef> Movers = new List<PipMoverDef>();
        public List<PipWindDef> Winds = new List<PipWindDef>();
        /// <summary>Texts of the '!' signs, left to right / top to bottom.</summary>
        public List<string> Signs = new List<string>();
        /// <summary>Lines of the '@' characters, in reading order.</summary>
        public List<PipLine[]> Talks = new List<PipLine[]>();
        /// <summary>Shown once when the level starts for the first time.</summary>
        public PipLine[] Intro = Array.Empty<PipLine>();
        public bool Dark;
        public bool Boss;
        public PipLevelKind Kind;
        /// <summary>Bonus room: seconds on the clock (0 = no timer).</summary>
        public float TimeLimit;
        /// <summary>Gauntlet: hearts for the whole run (0 = normal).</summary>
        public int Hearts;
        /// <summary>Challenge trial: the badge it awards (index in <see cref="PipBadges.All"/>, -1 = none).</summary>
        public int RewardBadge = -1;
        /// <summary>Sunstones hidden in the level (3 in main, secret and gauntlet levels, none in trials and the bonus room).</summary>
        public int SunstoneCount => Kind is PipLevelKind.Main or PipLevelKind.Secret or PipLevelKind.Gauntlet ? 3 : 0;
        public string Music = PipMusic.Level;
        /// <summary>Par time in seconds (results screen).</summary>
        public float Par = 120f;

        public int Width => Rows.Length == 0 ? 0 : Rows[0].Length;
        public int Height => Rows.Length;
    }
}
