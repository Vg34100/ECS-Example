using System.Collections.Generic;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.WorldPhase.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Powers
{
    /// <summary>
    /// Round 3: three prototypes of a world-scale main gimmick (one central change to how every screen reads). None is in
    /// progression: a scenario key (gimmick:name) or the dev key F6 turns one on, and each has its own lab.
    /// </summary>
    public enum TdPower : byte { None, TwoVales, Shrink, Imprint }

    /// <summary>Names, pitches and numbers of the powers (one place to tune).</summary>
    public static class TdPowerInfo
    {
        public static readonly TdPower[] All = { TdPower.TwoVales, TdPower.Shrink, TdPower.Imprint };

        public static string Name(TdPower p) => p switch
        {
            TdPower.TwoVales => "TWO VALES",
            TdPower.Shrink => "SHRINK",
            TdPower.Imprint => "IMPRINT",
            _ => "NONE",
        };

        public static string Area(TdPower p) => p switch
        {
            TdPower.TwoVales => TdWorld.ValesLab,
            TdPower.Shrink => TdWorld.ShrinkLab,
            TdPower.Imprint => TdWorld.ImprintLab,
            _ => null,
        };

        public static TdPower Parse(string text) => (text ?? "").ToLowerInvariant() switch
        {
            "twovales" or "vales" or "two-vales" or "flip" => TdPower.TwoVales,
            "shrink" or "small" => TdPower.Shrink,
            "imprint" or "copy" => TdPower.Imprint,
            _ => TdPower.None,
        };

        /// <summary>The dungeon tool each lab's fourth room combines the power with ("seeds" = BLAST SEEDS).</summary>
        public static string ComboItem(TdPower p) => p switch { TdPower.Shrink => "seeds", TdPower.None => null, _ => "heft" };

        public static string Pitch(TdPower p) => p switch
        {
            TdPower.TwoVales => "At rift stones the whole vale flips between WAKING and WITHERED: rivers run dry, dead trees close old paths, other creatures roam.",
            TdPower.Shrink => "At burrows you shrink: through root cracks, under the notice of enemies, around grass taller than you. Grow back where there is room.",
            TdPower.Imprint => "Touch a creature to copy its trait and use it on the world: HOP from a mossling, SPARK from a wisp, SHELL from a shellback.",
            _ => "",
        };

        // TWO VALES
        public const float RiftReach = 26f, FlipCooldown = 0.6f;
        // SHRINK
        public const int SmallBox = 5;
        public const float SmallSpeed = 0.75f, BurrowReach = 20f, ShrinkCooldown = 0.35f;
        // IMPRINT
        public const float ImprintReach = 34f, TakeDaze = 0.9f, UseCooldown = 0.35f, OrbSeconds = 6f;
        public const int HopTilesFeather = 4, HopTiles = 3, HopTilesStone = 2;
        public const float SparkRange = 96f, SparkDamage = 1f, ShellSeconds = 2.4f, ShellCooldown = 3f, ShellBashStun = 1.2f, StoneLandRadius = 28f, StoneLandStun = 1.5f;
        public const string Hop = "HOP", Spark = "SPARK", Shell = "SHELL";

        /// <summary>Which creature gives which trait (IMPRINT).</summary>
        public static string TraitOf(TdEnemyKind kind) => kind switch
        {
            TdEnemyKind.Mossling => Hop,
            TdEnemyKind.Wisp => Spark,
            TdEnemyKind.Shellback => Shell,
            _ => null,
        };
    }

    /// <summary>A short line drawn for a moment (a spark, a flip).</summary>
    public struct TdPowerFlash
    {
        public Vector2 A, B;
        public float Age, Life;
        public Color Color;
    }

    /// <summary>A trait left where a creature was beaten (IMPRINT): POWER next to it copies it.</summary>
    public struct TdTraitOrbComponent
    {
        public string Trait;
        public float Life;
    }

    /// <summary>Per-session power state (no entities except trait orbs).</summary>
    public sealed class TdPowerState
    {
        public TdPower Active;
        public float Cooldown;
        // TWO VALES: the loaded area's cells that differ in the withered vale, the spawn lists of both vales, the rifts.
        public readonly PhaseLayers<char> Layers = new PhaseLayers<char>();
        public readonly Dictionary<Point, List<TdSpawn>> SpawnsA = new Dictionary<Point, List<TdSpawn>>(), SpawnsB = new Dictionary<Point, List<TdSpawn>>();
        public readonly List<Vector2> Rifts = new List<Vector2>();
        public bool Withered => Layers.Phase == 1;
        public float FlipFlash;
        // IMPRINT
        public float ShellTime;
        public readonly HashSet<int> Orbed = new HashSet<int>();
        public readonly List<TdPowerFlash> Flashes = new List<TdPowerFlash>();
    }

    /// <summary>Power rules on the session (no entities): loading an area's two vales, flipping, what is solid where.</summary>
    public static class TdPowerRules
    {
        /// <summary>Called by <see cref="TdSession.LoadArea"/>: builds the two vales of rooms that have an other-vale layout.</summary>
        public static void OnAreaLoaded(TdSession s)
        {
            var pow = s.Pow;
            pow.Layers.Clear();
            pow.SpawnsA.Clear();
            pow.SpawnsB.Clear();
            pow.Rifts.Clear();
            pow.Orbed.Clear();
            pow.Flashes.Clear();
            pow.FlipFlash = 0f;
            foreach (var room in s.Area.Rooms.Values)
            {
                var origin = new Point(room.Cell.X * TdTiles.RoomW, room.Cell.Y * TdTiles.RoomH);
                for (int ly = 0; ly < TdTiles.RoomH; ly++)
                    for (int lx = 0; lx < TdTiles.RoomW; lx++)
                    {
                        var p = new Point(origin.X + lx, origin.Y + ly);
                        char a = s.Tile(p);
                        char b = a;
                        if (room.AltRows != null)
                        {
                            string row = ly < room.AltRows.Length ? room.AltRows[ly] : "";
                            b = lx < row.Length ? row[lx] : TdTiles.Wall;
                            if (b == TdTiles.PlayerStart) b = TdTiles.Floor;
                            else if (TdTiles.IsEntityLetter(b))
                            {
                                if (!pow.SpawnsB.TryGetValue(room.Cell, out var list)) pow.SpawnsB[room.Cell] = list = new List<TdSpawn>();
                                list.Add(new TdSpawn { Tile = p, Letter = b });
                                b = TdTiles.Floor;
                            }
                            pow.Layers.Set(p, a, b);
                        }
                        if (a == TdTiles.Rift || b == TdTiles.Rift) pow.Rifts.Add(TdSession.TileCenter(p));
                    }
                if (room.AltRows != null)
                {
                    pow.SpawnsA[room.Cell] = s.Spawns.TryGetValue(room.Cell, out var la) ? la : new List<TdSpawn>();
                    if (!pow.SpawnsB.ContainsKey(room.Cell)) pow.SpawnsB[room.Cell] = new List<TdSpawn>();
                }
            }
        }

        /// <summary>Would the hero's box be inside something (or over a pit) in the other vale?</summary>
        public static bool HeroFitsAfterFlip(TdSession s, Rectangle heroBox) =>
            PhaseFlipRules.BodyFitsAfter(heroBox, TdTiles.Size, p =>
            {
                char c = s.Pow.Layers.AfterFlip(p, s.Tile(p));
                return TdTiles.BlocksPlayer(c) || c == TdTiles.Pit;
            });

        /// <summary>Flips the loaded area to the other vale: tiles, spawn lists, wind zones. Returns the number of tiles changed.</summary>
        public static int Flip(TdSession s)
        {
            var changed = s.Pow.Layers.Flip();
            foreach (var (cell, value) in changed) s.SetTile(cell, value);
            var spawns = s.Pow.Withered ? s.Pow.SpawnsB : s.Pow.SpawnsA;
            foreach (var kv in spawns) s.Spawns[kv.Key] = kv.Value;
            RebuildWinds(s);
            s.Pow.FlipFlash = 0.45f;
            return changed.Count;
        }

        /// <summary>The wind zones of the vale the area is in now (rooms' own or their other-vale ones, plus the open map's).</summary>
        public static void RebuildWinds(TdSession s)
        {
            s.Winds.Clear();
            foreach (var (rect, force) in s.Area.OpenWinds)
                s.Winds.Add(new BodyWeight.Components.AirCurrentComponent(new Rectangle(rect.X * TdTiles.Size, rect.Y * TdTiles.Size, rect.Width * TdTiles.Size, rect.Height * TdTiles.Size), force));
            foreach (var room in s.Area.Rooms.Values)
                foreach (var (rect, force) in s.Pow.Withered && room.AltRows != null ? room.AltWinds : room.Winds)
                    s.Winds.Add(new BodyWeight.Components.AirCurrentComponent(
                        new Rectangle((room.Cell.X * TdTiles.RoomW + rect.X) * TdTiles.Size, (room.Cell.Y * TdTiles.RoomH + rect.Y) * TdTiles.Size, rect.Width * TdTiles.Size, rect.Height * TdTiles.Size), force));
        }

        /// <summary>Lights a brazier; when every brazier of its room burns, the room's inner shutters open. True when it was unlit.</summary>
        public static bool LightBrazier(TdSession s, Point tile, out bool allLit)
        {
            allLit = false;
            if (s.Tile(tile) != TdTiles.Brazier) return false;
            s.SetTile(tile, TdTiles.BrazierLit);
            var room = TdAreaDef.RoomOfTile(tile);
            var rect = new Rectangle(room.X * TdTiles.RoomW, room.Y * TdTiles.RoomH, TdTiles.RoomW, TdTiles.RoomH);
            for (int y = rect.Top; y < rect.Bottom; y++)
                for (int x = rect.Left; x < rect.Right; x++)
                    if (s.Tile(x, y) == TdTiles.Brazier) return true;
            allLit = true;
            for (int y = rect.Top + 1; y < rect.Bottom - 1; y++)
                for (int x = rect.Left + 1; x < rect.Right - 1; x++)
                    if (s.Tile(x, y) == TdTiles.Shutter) s.SetTile(new Point(x, y), TdTiles.ShutterOpen);
            return true;
        }

        /// <summary>
        /// HOP landing: the tile <paramref name="tiles"/> away along <paramref name="step"/>, or the nearest open one before
        /// it; nothing solid may stand in between (pits and water are fine). Null when no landing lies past the first tile.
        /// </summary>
        public static Point? HopLanding(TdSession s, Point from, Point step, int tiles)
        {
            for (int k = 1; k <= tiles; k++)
            {
                char c = s.Tile(new Point(from.X + step.X * k, from.Y + step.Y * k));
                if (TdTiles.BlocksPlayer(c) && c != TdTiles.Water) { tiles = k - 1; break; }
            }
            for (int k = tiles; k >= 1; k--)
            {
                var p = new Point(from.X + step.X * k, from.Y + step.Y * k);
                char c = s.Tile(p);
                if (!TdTiles.BlocksPlayer(c) && c != TdTiles.Pit) return p;
            }
            return null;
        }
    }
}
