using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Presentation;
using ECS_Base.Mechanics.TopDown.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Pitches
{
    /// <summary>Round 4: three story/world directions for THORNVALE, each playable or visible on its own (never saved).</summary>
    public enum TdPitch : byte { None, Lamplighter, Changeling, WalkingTown }

    /// <summary>Names, start areas and one-line pitches.</summary>
    public static class TdPitchInfo
    {
        public static readonly TdPitch[] All = { TdPitch.Lamplighter, TdPitch.Changeling, TdPitch.WalkingTown };

        public static string Name(TdPitch p) => p switch
        {
            TdPitch.Lamplighter => "THE LAST LAMPLIGHTER",
            TdPitch.Changeling => "CHANGELING",
            TdPitch.WalkingTown => "THE WALKING TOWN",
            _ => "",
        };

        public static string Blurb(TdPitch p) => p switch
        {
            TdPitch.Lamplighter => "The Hush is erasing the vale. Relight the lamps and people remember.",
            TdPitch.Changeling => "You are not human. Take creatures' shapes; win over a village that fears you.",
            TdPitch.WalkingTown => "Home is a town on the back of an old beast crossing the vale. Scout ahead.",
            _ => "",
        };

        public static TdPitch Parse(string text) => (text ?? "").ToLowerInvariant() switch
        {
            "lamplighter" or "lamp" or "lastlamplighter" => TdPitch.Lamplighter,
            "changeling" or "change" => TdPitch.Changeling,
            "walkingtown" or "town" or "beast" or "walking-town" => TdPitch.WalkingTown,
            _ => TdPitch.None,
        };

        /// <summary>Where a pitch starts (area, global tile) for a stage ("" = the beginning).</summary>
        public static (string area, Point tile) StartFor(TdPitch p, string stage) => (p, stage ?? "") switch
        {
            (TdPitch.Lamplighter, "dungeon") => (TdWorld.LampHouse, new Point(9, 28)),
            (TdPitch.Lamplighter, "dark") => (TdWorld.LampHouse, new Point(9, 17)),
            (TdPitch.Lamplighter, "boss") => (TdWorld.LampHouse, new Point(22, 5)),
            (TdPitch.Lamplighter, "lamp") => (TdWorld.LampVale, new Point(30, 16)),
            (TdPitch.Lamplighter, "ribbon") => (TdWorld.LampVale, new Point(8, 14)),
            (TdPitch.Lamplighter, _) => (TdWorld.LampVale, new Point(8, 26)),
            (TdPitch.Changeling, "village") => (TdWorld.ChangeVale, new Point(17, 14)),
            (TdPitch.Changeling, "islet") => (TdWorld.ChangeVale, new Point(23, 6)),
            (TdPitch.Changeling, _) => (TdWorld.ChangeVale, new Point(2, 10)),
            (TdPitch.WalkingTown, "scout") => (TdWorld.TownScout, new Point(20, 7)),
            (TdPitch.WalkingTown, _) => (TdWorld.TownBack, new Point(20, 10)),
            _ => (TdWorld.StartArea, TdWorld.StartTile()),
        };
    }

    public enum TdBeastPhase : byte { Walking, Slowing, Stopped }

    /// <summary>A short line that floats above someone (villagers reacting to the changeling).</summary>
    public struct TdBark
    {
        public Vector2 At;
        public string Text;
        public float Age;
        public Color Color;
    }

    /// <summary>Per-session pitch state (story beats live in the transient save's flags).</summary>
    public sealed class TdPitchState
    {
        public TdPitch Active;
        /// <summary>The title screen's pitch picker is open (DevMode PITCHES row).</summary>
        public bool Picker;
        public string Stage = "";
        public float Clock;
        // THE LAST LAMPLIGHTER
        public bool Restoring;
        public float RestoreTime;
        public List<Point> WaveCells = new List<Point>();
        public int WaveNext;
        // CHANGELING
        public TdChangelingDesign Design;
        public bool Lineup;
        public float LineupTime;
        public float BarkTimer;
        public readonly List<TdBark> Barks = new List<TdBark>();
        public float BeaconTimer = -1f;
        // THE WALKING TOWN
        public bool Scene;
        public float SceneTime;
        public float Travel;
        public float Speed;
        public TdBeastPhase Beast = TdBeastPhase.Walking;
        public float BeastTime;
        public float EndTimer = -1f;

        public void Reset()
        {
            Active = TdPitch.None; Picker = false; Stage = ""; Clock = 0f;
            Restoring = false; RestoreTime = 0f; WaveCells.Clear(); WaveNext = 0;
            Lineup = false; LineupTime = 0f; BarkTimer = 0f; Barks.Clear(); BeaconTimer = -1f;
            Scene = false; SceneTime = 0f; Travel = 0f; Speed = 0f; Beast = TdBeastPhase.Walking; BeastTime = 0f; EndTimer = -1f;
        }
    }

    /// <summary>Pitch rules on the session: what an area looks like when it loads, starting a pitch.</summary>
    public static class TdPitchRules
    {
        public const string Lantern = "ll:lantern", Flame = "ll:flame", Restored = "ll:restored", Ribbon = "ll:ribbon", RibbonGiven = "ll:ribbon-given",
            MusicBox = "ll:musicbox", MusicBoxGiven = "ll:musicbox-given", Oil = "ll:oil", WardenMet = "ll:warden-met", Lit = "ll:lit";
        public const string BeaconLit = "cg:beacon", GateOpen = "cg:gate", HookHeard = "cg:hook", GranTalked = "cg:gran";
        public const string ScoutReached = "wt:scout", ScoutDone = "wt:done", Stopped = "wt:stopped";

        /// <summary>Called at the end of <see cref="TdSession.LoadArea"/>.</summary>
        public static void OnAreaLoaded(TdSession s)
        {
            if (s.Area == null) return;
            if (s.Area.Id == TdWorld.LampVale) TdLamplighter.OnAreaLoaded(s);
            else if (s.Area.Id == TdWorld.ChangeVale) TdChangeling.OnAreaLoaded(s);
            else if (s.Area.Id == TdWorld.TownBack) TdWalkingTown.OnAreaLoaded(s);
        }

        public static bool IsPitchArea(TdSession s) => s.Area != null && s.Area.Id is TdWorld.LampVale or TdWorld.LampHouse or TdWorld.ChangeVale or TdWorld.TownBack or TdWorld.TownScout;

        /// <summary>The changeling has no sword (it is not a person with a blade).</summary>
        public static bool NoSword(TdSession s) => s.Pitch.Active == TdPitch.Changeling;

        /// <summary>Starts a pitch from scratch (a fresh, never-saved adventure) at an optional footage stage.</summary>
        public static void Start(World world, TdSession session, TdPitch pitch, string stage = "", TdChangelingDesign design = TdChangelingDesign.Fern)
        {
            var save = TdSave.NewGame();
            save.Transient = true;
            save.TutorialDone = true;
            var (area, tile) = TdPitchInfo.StartFor(pitch, stage);
            save.Area = area;
            save.TileX = tile.X;
            save.TileY = tile.Y;
            switch (pitch)
            {
                case TdPitch.Lamplighter:
                    save.Hearts = 4;
                    if (stage is "dungeon" or "dark" or "boss" or "lamp") save.Flags.Add(Lantern);
                    if (stage is "dark" or "boss") save.SmallKeys[TdWorld.LampHouse] = 1;
                    if (stage == "boss") { save.Flags.Add(Oil); save.Flags.Add("open:" + TdWorld.LampHouse + ":9,10"); save.Flags.Add("open:" + TdWorld.LampHouse + ":10,10"); }
                    if (stage == "lamp") { save.Flags.Add(Flame); save.Flags.Add(Oil); save.Flags.Add(Ribbon); }
                    break;
                case TdPitch.WalkingTown:
                    if (stage == "scout") { save.Flags.Add(Stopped); save.Flags.Add(ScoutReached); }
                    break;
            }
            save.Health = save.MaxHealth;
            TdFlowSystem.StartGame(world, session, save);
            var p = session.Pitch;
            p.Reset();
            p.Active = pitch;
            p.Stage = stage ?? "";
            p.Design = design;
            switch (pitch)
            {
                case TdPitch.Changeling: TdChangeling.Begin(world, session, stage); break;
                case TdPitch.WalkingTown: TdWalkingTown.Begin(world, session, stage); break;
                case TdPitch.Lamplighter: TdLamplighter.Begin(world, session, stage); break;
            }
            System.Console.WriteLine($"[thornvale-pitch] start {pitch} stage={stage} design={design} area={session.Area?.Id}");
        }

        /// <summary>The interactable tile in front of the hero (same reach as the main game), any char.</summary>
        public static Point? FacingTile(TdSession session, Vector2 center, Vector2 facing, System.Func<char, bool> wanted)
        {
            var dir = TdQuery.FacingStep(facing);
            foreach (float reach in new[] { 10f, 16f })
            {
                var tile = TdSession.TileAt(center + dir.ToVector2() * reach);
                if (wanted(session.Tile(tile))) return tile;
            }
            return null;
        }

        /// <summary>Plain text of a sign with erased words restored (once the Hush is lifted).</summary>
        public static string Unerase(string text) => (text ?? "").Replace("{erase}", "").Replace("{/erase}", "").Replace("{/}", "");

        internal static IEnumerable<Entity> Enemies(World world) => world.Query<Components.TdEnemyComponent>().ToList();
    }
}
