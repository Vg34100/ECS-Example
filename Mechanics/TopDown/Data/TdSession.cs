using System.Collections.Generic;
using ECS_Base.Mechanics.Exploration.Data;
using ECS_Base.Mechanics.PixelTerrain.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Data
{
    public enum TdScreen { Title, Play, Pause, Settings, Controls, Map, Dead, Ending }

    public enum TdTransition { None, Scroll, FadeOut, FadeIn }

    public struct TdSpawn
    {
        public Point Tile;
        public char Letter;
    }

    /// <summary>
    /// A conversation on screen: pages of rich text (markup in <see cref="Dialogue.Data.RichText"/>), each with an optional
    /// speaker name, portrait id (also picks the voice) and expression; one typewriter for the current page.
    /// </summary>
    public sealed class TdDialogue
    {
        public string Speaker;
        public string[] Pages;
        public int Page;
        public System.Action OnClose;
        /// <summary>Round 4: portrait / voice id for every page (null = none), per-page overrides, expressions.</summary>
        public string Portrait;
        public string[] Speakers, Portraits, Expressions;
        public readonly Dialogue.Data.Typewriter Typer = new Dialogue.Data.Typewriter();
        public int TypedPage = -1;

        public string NameOf(int page) => Speakers != null && page < Speakers.Length && Speakers[page] != null ? Speakers[page] : Speaker;
        public string PortraitOf(int page) => Portraits != null && page < Portraits.Length && Portraits[page] != null ? Portraits[page] : Portrait;
        public string ExpressionOf(int page) => Expressions != null && page < Expressions.Length && Expressions[page] != null ? Expressions[page] : "neutral";

        /// <summary>Starts the typewriter on the current page if it has not started yet.</summary>
        public void EnsureTyping()
        {
            if (TypedPage == Page || Pages == null || Page >= Pages.Length) return;
            TypedPage = Page;
            Typer.Start(Dialogue.Data.RichText.Parse(Pages[Page]));
        }
    }

    /// <summary>One line of a conversation (round 4): who says it (portrait / voice id), the name shown, the face, the text.</summary>
    public readonly struct TdLine
    {
        public readonly string Who, Name, Face, Text;
        public TdLine(string who, string name, string face, string text) { Who = who; Name = name; Face = face; Text = text; }
    }

    /// <summary>
    /// Everything about the running adventure that is not an entity: the save, the loaded area (a mutable copy of its
    /// tile grid with the save's flags applied), the special tiles' data, and the flow state (screen, transitions,
    /// banner, dialogue, menus). One per world, held by <see cref="Components.TdSessionComponent"/>.
    /// </summary>
    public sealed class TdSession
    {
        public TdSave Save = TdSave.NewGame();
        public readonly Systems.TdInput Input = new Systems.TdInput();
        public TdAreaDef Area;
        public char[,] Grid;
        public Point Room;
        public TdScreen Screen = TdScreen.Title;
        public TdScreen SettingsReturn = TdScreen.Title;
        public int MenuIndex;
        public int SubIndex;
        public string RebindAction;

        public TdTransition Transition;
        public float TransitionTime;
        public TdWarp PendingWarp;
        public Point ScrollTarget;
        public Vector2 ScrollPlayerTo;
        public Vector2 ScrollPlayerFrom;

        public string Banner;
        public string BannerSub;
        public float BannerTime;
        public TdDialogue Dialogue;
        public string Toast;
        public float ToastTime;
        public string AreaTitle;
        public float AreaTitleTime;

        public readonly Dictionary<Point, string> Chests = new Dictionary<Point, string>();
        public readonly Dictionary<Point, string> Npcs = new Dictionary<Point, string>();
        public readonly Dictionary<Point, string> Signs = new Dictionary<Point, string>();
        public readonly Dictionary<Point, string> Wares = new Dictionary<Point, string>();
        public readonly Dictionary<Point, TdWarp> Warps = new Dictionary<Point, TdWarp>();
        public readonly Dictionary<Point, List<TdSpawn>> Spawns = new Dictionary<Point, List<TdSpawn>>();
        /// <summary>Rooms cleared during this visit of the area (no respawn until the area is left).</summary>
        public readonly HashSet<Point> Cleared = new HashSet<Point>();
        /// <summary>Rooms whose shutters are closed right now (enemies alive).</summary>
        public bool ShuttersClosed;
        /// <summary>Edge shutters wait for the hero to step off the edge tiles before they close (no trapping in the doorway).</summary>
        public bool ShuttersPending;
        public float EndingTime;
        public bool BossAlive;
        public float BossHealthFraction;
        public string BossName;
        public float NoMoveTime;
        /// <summary>Entities (and tiles) the current sword swing already hit.</summary>
        public readonly HashSet<int> SwordHits = new HashSet<int>();
        public readonly HashSet<Point> SwordTiles = new HashSet<Point>();
        public int SwordSwing;
        public float DoorPush;
        public Vector2 LastKillSpot;
        /// <summary>Player top-left when the room was entered (pit falls come back here).</summary>
        public Vector2 RoomEntrySpot;
        /// <summary>Standing on the stairs the player arrived on: no warp until they step off.</summary>
        public bool ArrivedOnStairs;
        public bool RoomHadEnemies;
        public float PlayTimeAccumulator;
        /// <summary>Tutorial counters (this session).</summary>
        public float Walked;
        public int Cuts;
        /// <summary>Where the current area was entered (death returns here).</summary>
        public string EntryArea;
        public Point EntryTile;
        public float DeadTime;

        // ---------------------------------------------------------------- open overworld
        /// <summary>The current open-map region (null in rooms).</summary>
        public TdRegion Region;
        /// <summary>Where shots and room things live this frame (world px): the room, or the view plus a margin outside.</summary>
        public Rectangle ActiveRect;
        /// <summary>Tiles the shared NavigationField covers right now (open maps: a window around the hero).</summary>
        public Rectangle NavWindow;
        /// <summary>Open maps: spawn points by proximity to the view (tags index <see cref="OpenSpawns"/>).</summary>
        public readonly ProximitySpawner Spawner = new ProximitySpawner();
        public readonly List<TdSpawn> OpenSpawns = new List<TdSpawn>();
        /// <summary>Open maps: the map screen's fog (4x4-tile cells), saved in <see cref="TdSave.Seen"/>.</summary>
        public DiscoveryGrid Seen;
        public const int SeenCell = 4;

        public bool IsOpen => Area?.Open == true;

        // ---------------------------------------------------------------- gimmick prototypes (round 2)
        public readonly Gimmicks.TdGimmickState Gim = new Gimmicks.TdGimmickState();
        public Gimmicks.TdGimmick Gimmick { get => Gim.Active; set => Gim.Active = value; }
        /// <summary>Wind zones of the loaded area (from the rooms' data).</summary>
        public readonly List<BodyWeight.Components.AirCurrentComponent> Winds = new List<BodyWeight.Components.AirCurrentComponent>();
        /// <summary>The hero walks on the bottom of water (HEFT: STONE).</summary>
        public bool HeroWadesWater;

        // ---------------------------------------------------------------- world-scale power prototypes (round 3)
        public readonly Powers.TdPowerState Pow = new Powers.TdPowerState();
        /// <summary>Round 4: the direction pitch running (none in the real game).</summary>
        public readonly Pitches.TdPitchState Pitch = new Pitches.TdPitchState();
        /// <summary>SHRINK: the hero is small (root cracks are open, tall grass is a wall).</summary>
        public bool HeroSmall;
        public Rectangle AreaRect => new Rectangle(0, 0, Width * TdTiles.Size, Height * TdTiles.Size);
        /// <summary>Where non-player bodies may go: their room, or the whole open map.</summary>
        public Rectangle BodyBounds => IsOpen ? AreaRect : RoomRect(Room);

        public int Width => Grid?.GetLength(0) ?? 0;
        public int Height => Grid?.GetLength(1) ?? 0;

        public char Tile(int x, int y) => Grid == null || x < 0 || y < 0 || x >= Width || y >= Height ? TdTiles.Wall : Grid[x, y];
        public char Tile(Point p) => Tile(p.X, p.Y);
        public void SetTile(Point p, char c) { if (Grid != null && p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height) Grid[p.X, p.Y] = c; }

        public static Point TileAt(Vector2 world) => new Point((int)System.MathF.Floor(world.X / TdTiles.Size), (int)System.MathF.Floor(world.Y / TdTiles.Size));
        public static Vector2 TileCenter(Point tile) => new Vector2(tile.X * TdTiles.Size + TdTiles.Size / 2f, tile.Y * TdTiles.Size + TdTiles.Size / 2f);
        public static Rectangle RoomRect(Point room) => new Rectangle(room.X * TdTiles.RoomW * TdTiles.Size, room.Y * TdTiles.RoomH * TdTiles.Size, TdTiles.RoomW * TdTiles.Size, TdTiles.RoomH * TdTiles.Size);
        public static Point RoomOfWorld(Vector2 world) => TdAreaDef.RoomOfTile(TileAt(world));

        public string FlagKey(string kind, Point tile) => $"{kind}:{Area?.Id}:{tile.X},{tile.Y}";
        public string RoomKey(string kind, Point room) => $"{kind}:{Area?.Id}:{room.X},{room.Y}";
        public bool Has(string flag) => Save.Flags.Contains(flag);
        public bool SetFlag(string flag) => Save.Flags.Add(flag);

        public bool IsDungeon => Area?.Dungeon != null;
        public TdRoomDef RoomDef => Area != null && Area.Rooms.TryGetValue(Room, out var def) ? def : null;

        /// <summary>
        /// Loads an area: a fresh copy of its grid, entity letters lifted into <see cref="Spawns"/>, special tiles
        /// indexed, and the save's flags applied (opened doors, blown walls, opened chests, beaten bosses...).
        /// </summary>
        public void LoadArea(string areaId)
        {
            Area = TdWorld.Get(areaId);
            Grid = Area.BuildRawGrid();
            Chests.Clear(); Npcs.Clear(); Signs.Clear(); Wares.Clear(); Warps.Clear(); Spawns.Clear(); Cleared.Clear();
            ShuttersClosed = false;
            ShuttersPending = false;
            Region = null;
            Spawner.Clear();
            OpenSpawns.Clear();
            Seen = null;
            Winds.Clear();
            foreach (var room in Area.Rooms.Values)
                foreach (var (rect, force) in room.Winds)
                    Winds.Add(new BodyWeight.Components.AirCurrentComponent(
                        new Rectangle((room.Cell.X * TdTiles.RoomW + rect.X) * TdTiles.Size, (room.Cell.Y * TdTiles.RoomH + rect.Y) * TdTiles.Size, rect.Width * TdTiles.Size, rect.Height * TdTiles.Size), force));
            foreach (var (rect, force) in Area.OpenWinds)
                Winds.Add(new BodyWeight.Components.AirCurrentComponent(new Rectangle(rect.X * TdTiles.Size, rect.Y * TdTiles.Size, rect.Width * TdTiles.Size, rect.Height * TdTiles.Size), force));
            foreach (var room in Area.Rooms.Values)
            {
                int chest = 0, npc = 0, sign = 0, ware = 0, warp = 0;
                var origin = new Point(room.Cell.X * TdTiles.RoomW, room.Cell.Y * TdTiles.RoomH);
                bool switchRoom = false;
                for (int ly = 0; ly < TdTiles.RoomH; ly++)
                    for (int lx = 0; lx < TdTiles.RoomW; lx++)
                        if (Grid[origin.X + lx, origin.Y + ly] == TdTiles.Switch) switchRoom = true;
                for (int ly = 0; ly < TdTiles.RoomH; ly++)
                {
                    for (int lx = 0; lx < TdTiles.RoomW; lx++)
                    {
                        var p = new Point(origin.X + lx, origin.Y + ly);
                        char c = Grid[p.X, p.Y];
                        if (TdTiles.IsEntityLetter(c))
                        {
                            if (!Spawns.TryGetValue(room.Cell, out var list)) Spawns[room.Cell] = list = new List<TdSpawn>();
                            list.Add(new TdSpawn { Tile = p, Letter = c });
                            Grid[p.X, p.Y] = TdTiles.Floor;
                            continue;
                        }
                        switch (c)
                        {
                            case TdTiles.Chest:
                                if (chest < room.Chests.Count) Chests[p] = room.Chests[chest];
                                chest++;
                                if (Has(FlagKey("chest", p))) Grid[p.X, p.Y] = TdTiles.ChestOpen;
                                break;
                            case TdTiles.Npc: if (npc < room.Npcs.Count) Npcs[p] = room.Npcs[npc]; npc++; break;
                            case TdTiles.Sign: if (sign < room.Signs.Count) Signs[p] = room.Signs[sign]; sign++; break;
                            case TdTiles.Ware:
                                if (ware < room.Wares.Count) Wares[p] = room.Wares[ware];
                                ware++;
                                break;
                            case TdTiles.Stairs:
                            case TdTiles.BushStairs:
                                if (warp < room.Warps.Count) Warps[p] = room.Warps[warp];
                                warp++;
                                if (c == TdTiles.BushStairs && Has(FlagKey("open", p))) Grid[p.X, p.Y] = TdTiles.Stairs;
                                break;
                            case TdTiles.Shutter:
                                bool edge = lx == 0 || ly == 0 || lx == TdTiles.RoomW - 1 || ly == TdTiles.RoomH - 1;
                                if (edge || (switchRoom && Has(RoomKey("switch", room.Cell)))) Grid[p.X, p.Y] = TdTiles.ShutterOpen;
                                break;
                            case TdTiles.Switch:
                                if (Has(RoomKey("switch", room.Cell))) Grid[p.X, p.Y] = TdTiles.SwitchOn;
                                break;
                            case TdTiles.Cracked:
                            case TdTiles.Brittle:
                            case TdTiles.Locked:
                            case TdTiles.GreatDoor:
                                if (Has(FlagKey("open", p))) Grid[p.X, p.Y] = TdTiles.Floor;
                                break;
                        }
                    }
                }
                if (room.BossExitTile.HasValue && Has(RoomKey("boss", room.Cell)))
                {
                    var p = new Point(origin.X + room.BossExitTile.Value.X, origin.Y + room.BossExitTile.Value.Y);
                    Grid[p.X, p.Y] = TdTiles.Stairs;
                    Warps[p] = room.BossExit;
                }
            }
            if (Area.Open)
            {
                foreach (var list in Spawns.Values)
                    foreach (var spawn in list)
                    {
                        OpenSpawns.Add(spawn);
                        Spawner.Add(TileCenter(spawn.Tile), OpenSpawns.Count - 1);
                    }
                Seen = new DiscoveryGrid(Width * TdTiles.Size, Height * TdTiles.Size, SeenCell * TdTiles.Size, SeenCell * TdTiles.Size);
                if (Save.Seen != null && Save.Seen.TryGetValue(Area.Id, out var seen)) Seen.Load(seen);
            }
            Powers.TdPowerRules.OnAreaLoaded(this);
            Pitches.TdPitchRules.OnAreaLoaded(this);
        }

        /// <summary>Writes the open map's fog into the save.</summary>
        public void StoreSeen()
        {
            if (Seen == null || Area == null) return;
            Save.Seen ??= new Dictionary<string, string>();
            Save.Seen[Area.Id] = Seen.Save();
        }

        public void ShowBanner(string title, string sub = null, float seconds = TdTuning.BannerSeconds)
        {
            Banner = title; BannerSub = sub; BannerTime = seconds;
        }

        public void ShowToast(string text, float seconds = 2.2f) { Toast = text; ToastTime = seconds; }

        public void Say(string speaker, string[] pages, System.Action onClose = null)
        {
            if (pages == null || pages.Length == 0) return;
            Dialogue = new TdDialogue { Speaker = speaker, Pages = pages, Page = 0, OnClose = onClose };
        }

        /// <summary>A conversation of several lines, each with its own speaker, portrait and face (round 4).</summary>
        public void Converse(IReadOnlyList<TdLine> lines, System.Action onClose = null)
        {
            if (lines == null || lines.Count == 0) return;
            var d = new TdDialogue { Speaker = lines[0].Name, Page = 0, OnClose = onClose, Portrait = lines[0].Who };
            d.Pages = new string[lines.Count];
            d.Speakers = new string[lines.Count];
            d.Portraits = new string[lines.Count];
            d.Expressions = new string[lines.Count];
            for (int i = 0; i < lines.Count; i++)
            {
                d.Pages[i] = lines[i].Text;
                d.Speakers[i] = lines[i].Name;
                d.Portraits[i] = lines[i].Who;
                d.Expressions[i] = lines[i].Face;
            }
            Dialogue = d;
        }

        public bool IsBossRoomDone(Point room) => Has(RoomKey("boss", room));

        public string RoomVisitKey(Point room) => $"{Area?.Id}:{room.X},{room.Y}";
    }

    /// <summary>The area grid as a pixel solid grid for the shared movers (one rule per body kind).</summary>
    public readonly struct TdSolidGrid : IPixelSolidGrid
    {
        private readonly TdSession _session;
        private readonly Components.TdBodyKind _kind;
        private readonly bool _ignorePits;

        public TdSolidGrid(TdSession session, Components.TdBodyKind kind, bool ignorePits = false)
        {
            _session = session; _kind = kind; _ignorePits = ignorePits;
        }

        public bool IsSolid(int x, int y)
        {
            if (x < 0 || y < 0) return true;
            char c = _session.Tile(x / TdTiles.Size, y / TdTiles.Size);
            return _kind switch
            {
                Components.TdBodyKind.Flyer => TdTiles.BlocksFlyer(c),
                Components.TdBodyKind.Walker => TdTiles.BlocksWalker(c),
                _ => _session.HeroSmall
                    ? c == TdTiles.Grass || (TdTiles.BlocksPlayer(c) && c != TdTiles.Crack && !(c == TdTiles.Water && _session.HeroWadesWater))
                    : TdTiles.BlocksPlayer(c) && !(c == TdTiles.Water && _session.HeroWadesWater),
            };
        }
    }
}
