using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>Which sides of a room open into its neighbours.</summary>
    [Flags]
    public enum DigExits : byte { None = 0, Left = 1, Right = 2, Up = 4, Down = 8 }

    /// <summary>What a template is for: a plain room, the entry (top of the route), the lift (bottom), a station lift
    /// room (lift + shop), a shop off the route, or a special detour (relic, nest, rescue, cache).</summary>
    public enum DigRoomKind { Room, Entry, Lift, Station, Shop, Special }

    /// <summary>One hand-made room (or chunk): rows of chars, the exits it guarantees, the biomes it appears in.</summary>
    public sealed class DigRoomTemplate
    {
        public string Name { get; init; }
        /// <summary>Biome letters it can appear in: T (TOPSOIL), C (STONE CAVERNS), D (MAGMA DEEP).</summary>
        public string Biomes { get; init; }
        public DigExits Exits { get; init; }
        public DigRoomKind Kind { get; init; }
        public string[] Rows { get; init; }

        public int Width => Rows.Length == 0 ? 0 : Rows[0].Length;
        public int Height => Rows.Length;

        public bool AllowsBiome(int biomeIndex) => biomeIndex >= 0 && biomeIndex < DigRoomTemplates.BiomeLetters.Length && Biomes.IndexOf(DigRoomTemplates.BiomeLetters[biomeIndex]) >= 0;

        /// <summary>Char at (x, y), read right to left when mirrored.</summary>
        public char At(int x, int y, bool mirrored) => Rows[y][mirrored ? Width - 1 - x : x];

        public DigExits ExitsFor(bool mirrored) => mirrored ? DigRoomTemplates.Mirror(Exits) : Exits;
    }

    /// <summary>
    /// Spelunky-style room templates for Dig's levels. A level is a grid of rooms (4 x 3), each room 40x22 chars of
    /// 8x8 cells (320x176 cells, about one screen at 4x zoom). The text is rasterised by <see cref="DigLevelGenerator"/>
    /// with noise on every edge, so it reads as carved pixel terrain, not blocks.
    /// <para>Legend:
    /// <c>.</c> open air, <c>#</c> the biome's rock, <c>d</c> dirt, <c>s</c> hard stone, <c>B</c> bedrock (no tool cuts it),
    /// <c>m</c> magma (MAGMA DEEP only; stone elsewhere), <c>g</c>/<c>i</c>/<c>c</c> gold / iron / crystal pocket, <c>o</c> the
    /// biome's ore, <c>=</c> ore bar (in rock), <c>e</c> enemy of the biome, <c>b</c> bat, <c>?</c> chunk slot (a 5x3 block of
    /// <c>?</c>, filled with a random chunk), <c>E</c> entry (player spawn), <c>L</c> lift, <c>S</c> shop ware, <c>R</c> relic,
    /// <c>N</c> nest heart, <c>H</c> rescue spot (placeholder), <c>F</c> fuel canister, <c>*</c> bomb charge.</para>
    /// <para>Exits: a listed side exit keeps rows 10-12 open on that edge (cols 0-1 / 38-39); a listed up/down exit keeps
    /// cols 17-22 open (rows 0-1 / 20-21). Neighbouring exits line up, so tunnels run on across room borders. Within a
    /// template every listed exit (and the E / L marker) connects without crossing <c>B</c> or <c>m</c>: the pickaxe can
    /// always dig the rest, so bedrock never blocks the route. Chunks never contain <c>B</c> or <c>m</c>.</para>
    /// </summary>
    public static partial class DigRoomTemplates
    {
        public const int Width = 40;
        public const int Height = 22;
        public const int CellsPerChar = 8;
        public const int RoomCellsX = Width * CellsPerChar;   // 320
        public const int RoomCellsY = Height * CellsPerChar;  // 176
        public const int ChunkWidth = 5;
        public const int ChunkHeight = 3;
        public const int SideExitTop = 10, SideExitBottom = 12;
        public const int VerticalExitLeft = 17, VerticalExitRight = 22;
        public const string BiomeLetters = "TCD";
        /// <summary>Chars that rasterise to open air (markers sit in open space).</summary>
        public const string OpenChars = ".ELSRNHF*eb";

        // Lazy (thread-safe): the next shift level is generated on a background thread (DigLevelPrefetcher).
        private static readonly Lazy<List<DigRoomTemplate>> _all = new Lazy<List<DigRoomTemplate>>(() => Parse(RoomText, Width, Height));
        private static readonly Lazy<List<DigRoomTemplate>> _chunks = new Lazy<List<DigRoomTemplate>>(() => Parse(ChunkText, ChunkWidth, ChunkHeight));
        public static IReadOnlyList<DigRoomTemplate> All => _all.Value;
        public static IReadOnlyList<DigRoomTemplate> Chunks => _chunks.Value;

        public static bool IsOpen(char c) => OpenChars.IndexOf(c) >= 0;
        public static bool IsUncuttable(char c) => c == 'B' || c == 'm';

        public static DigExits Mirror(DigExits exits)
        {
            var result = exits & (DigExits.Up | DigExits.Down);
            if ((exits & DigExits.Left) != 0) result |= DigExits.Right;
            if ((exits & DigExits.Right) != 0) result |= DigExits.Left;
            return result;
        }

        /// <summary>The template chars an exit keeps open.</summary>
        public static IEnumerable<Point> ExitStrip(DigExits exit)
        {
            switch (exit)
            {
                case DigExits.Left:
                case DigExits.Right:
                    int x0 = exit == DigExits.Left ? 0 : Width - 2;
                    for (int y = SideExitTop; y <= SideExitBottom; y++)
                        for (int x = x0; x < x0 + 2; x++) yield return new Point(x, y);
                    break;
                case DigExits.Up:
                case DigExits.Down:
                    int y0 = exit == DigExits.Up ? 0 : Height - 2;
                    for (int x = VerticalExitLeft; x <= VerticalExitRight; x++)
                        for (int y = y0; y < y0 + 2; y++) yield return new Point(x, y);
                    break;
            }
        }

        public static DigExits ParseExits(string text)
        {
            var exits = DigExits.None;
            foreach (char c in text)
                exits |= char.ToUpperInvariant(c) switch { 'L' => DigExits.Left, 'R' => DigExits.Right, 'U' => DigExits.Up, 'D' => DigExits.Down, _ => DigExits.None };
            return exits;
        }

        /// <summary>Parses <c>@ name | biomes | exits | kind</c> blocks (chunks only need name and biomes). Throws on a
        /// block with the wrong size, so a broken template fails loudly in tests.</summary>
        public static List<DigRoomTemplate> Parse(string text, int width, int height)
        {
            var result = new List<DigRoomTemplate>();
            string[] header = null;
            var rows = new List<string>();
            void Flush()
            {
                if (header == null) return;
                if (rows.Count != height) throw new FormatException($"room '{header[0]}': {rows.Count} rows, expected {height}");
                foreach (var row in rows)
                    if (row.Length != width) throw new FormatException($"room '{header[0]}': row '{row}' is {row.Length} wide, expected {width}");
                result.Add(new DigRoomTemplate
                {
                    Name = header[0],
                    Biomes = header.Length > 1 ? header[1] : BiomeLetters,
                    Exits = header.Length > 2 ? ParseExits(header[2]) : DigExits.None,
                    Kind = header.Length > 3 ? ParseKind(header[3]) : DigRoomKind.Room,
                    Rows = rows.ToArray(),
                });
                rows.Clear();
            }
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.StartsWith("@"))
                {
                    Flush();
                    header = line.Substring(1).Split('|');
                    for (int i = 0; i < header.Length; i++) header[i] = header[i].Trim();
                }
                else if (line.Trim().Length > 0 && header != null) rows.Add(line.Trim());
            }
            Flush();
            return result;
        }

        private static DigRoomKind ParseKind(string text) => text.ToLowerInvariant() switch
        {
            "entry" => DigRoomKind.Entry,
            "lift" => DigRoomKind.Lift,
            "station" => DigRoomKind.Station,
            "shop" => DigRoomKind.Shop,
            "special" => DigRoomKind.Special,
            _ => DigRoomKind.Room,
        };
    }
}
