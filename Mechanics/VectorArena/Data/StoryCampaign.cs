using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>A voice on the radio: the label shown above its lines and the colour of that label/frame.</summary>
    public sealed class StorySpeaker
    {
        public string Id { get; init; }
        /// <summary>The name ("NOVA").</summary>
        public string Label { get; init; }
        /// <summary>Who they are, drawn smaller and dimmer after the name ("RELAY CONTROL"); may be empty.</summary>
        public string Role { get; init; } = string.Empty;
        public Color Color { get; init; }

        public static readonly StorySpeaker Nova = new() { Id = "nova", Label = "NOVA", Role = "RELAY CONTROL", Color = new Color(126, 225, 246) };
        public static readonly StorySpeaker Chorus = new() { Id = "chorus", Label = "THE CHORUS", Color = new Color(236, 92, 214) };
        public static readonly StorySpeaker Echo = new() { Id = "echo", Label = "ECHO", Role = "UNIT 01", Color = new Color(255, 186, 96) };
        /// <summary>Same label as NOVA on purpose (Act 3): the only tell is the slightly shifted colour.</summary>
        public static readonly StorySpeaker FalseNova = new() { Id = "false-nova", Label = "NOVA", Role = "RELAY CONTROL", Color = new Color(150, 214, 236) };

        public static readonly StorySpeaker[] All = { Nova, Chorus, Echo, FalseNova };

        /// <summary>Colour for a speaker label (NOVA's for unknown labels). FALSE NOVA shares NOVA's label, so pass the id when you have it.</summary>
        public static Color ColorOf(string labelOrId)
        {
            foreach (var speaker in All) if (speaker.Id == labelOrId) return speaker.Color;
            foreach (var speaker in All) if (speaker.Label == labelOrId) return speaker.Color;
            return Nova.Color;
        }
    }

    /// <summary>One radio line. Seconds 0 = sized from the text length.</summary>
    public readonly struct StoryLine
    {
        public StorySpeaker Speaker { get; }
        public string Text { get; }
        public float Seconds { get; }

        public StoryLine(StorySpeaker speaker, string text, float seconds = 0f)
        {
            Speaker = speaker ?? StorySpeaker.Nova;
            Text = text ?? string.Empty;
            Seconds = seconds;
        }

        /// <summary>How long the line stays up: long enough to type out (28 ms a letter) and read.</summary>
        public float Duration => Seconds > 0f ? Seconds : Math.Clamp(1.6f + Text.Length * .045f, 2.6f, 6f);

        public static StoryLine Nova(string text, float seconds = 0f) => new(StorySpeaker.Nova, text, seconds);
        public static StoryLine Chorus(string text, float seconds = 0f) => new(StorySpeaker.Chorus, text, seconds);
        public static StoryLine Echo(string text, float seconds = 0f) => new(StorySpeaker.Echo, text, seconds);
        public static StoryLine FalseNova(string text, float seconds = 0f) => new(StorySpeaker.FalseNova, text, seconds);
    }

    /// <summary>
    /// Mid-mission radio. Fires once per attempt, when any of its conditions is met: <see cref="AtSeconds"/> into the
    /// mission, the player entering <see cref="Area"/>, or the mission script calling it by <see cref="Id"/>
    /// (e.g. "carriers-down", "boss-50"). <see cref="Route"/> limits it to one route (-1 = any).
    /// </summary>
    public sealed class StoryTrigger
    {
        public string Id { get; init; }
        public float AtSeconds { get; init; } = -1f;
        public Rectangle Area { get; init; } = Rectangle.Empty;
        public int Route { get; init; } = -1;
        public StoryLine[] Lines { get; init; } = Array.Empty<StoryLine>();
    }

    /// <summary>A branch offered on a mission's briefing (e.g. ASSAULT / RESCUE). The choice is saved per mission.</summary>
    public sealed class StoryRoute
    {
        public string Name { get; init; }
        /// <summary>Text on the briefing button's panel.</summary>
        public string Detail { get; init; }
    }

    /// <summary>
    /// A mission's hidden objective (route map, round 2): meeting it and clearing the mission opens a secret path
    /// (<see cref="Opens"/>). The rule lives in the mission script (<see cref="StoryMissionScript.TrackSecret"/>);
    /// the words live here. <see cref="Id"/> is a save key (VectorStorySaveData.Discovered / SeenNear): never rename.
    /// </summary>
    public sealed class StorySecret
    {
        public string Id { get; init; }
        /// <summary>The mission the secret path leads to.</summary>
        public string Opens { get; init; }
        /// <summary>Objective panel label once the player has been near it ("DEBRIS CORES"); empty = no line.</summary>
        public string Label { get; init; } = string.Empty;
        /// <summary>Radio the first time ever the player gets near it (the route map then shows a dotted path).</summary>
        public StoryLine[] Hint { get; init; } = Array.Empty<StoryLine>();
        /// <summary>Radio when it is earned (ROUTE OPEN).</summary>
        public StoryLine[] Open { get; init; } = Array.Empty<StoryLine>();
    }

    /// <summary>Respawn point inside a mission: entering <see cref="Area"/> moves the respawn to <see cref="Respawn"/>.</summary>
    public sealed class StoryCheckpoint
    {
        public Rectangle Area { get; init; }
        public Vector2 Respawn { get; init; }
        public int Route { get; init; } = -1;
    }

    /// <summary>
    /// One Story mission. Everything a writer or level designer touches lives here; the <see cref="Script"/> only owns
    /// geometry and win/lose rules. Per-route arrays (…ByRoute) override the plain field for that route when set.
    /// </summary>
    public sealed class StoryMission
    {
        /// <summary>Stable id used by saves (never rename one that shipped).</summary>
        public string Id { get; init; }
        public int Act { get; init; }
        public string Name { get; init; }
        /// <summary>Briefing screen text.</summary>
        public string Briefing { get; init; }
        public string[] BriefingByRoute { get; init; }
        /// <summary>Second line of the in-mission title card (e.g. "REACH THE EXIT BEACON").</summary>
        public string Objective { get; init; }
        public string[] ObjectiveByRoute { get; init; }

        /// <summary>Choice offered on the briefing; null = none.</summary>
        public StoryRoute[] Routes { get; init; }
        /// <summary>Use the route saved for another mission (e.g. THE WATCHER follows THE FORK's choice).</summary>
        public string RouteFrom { get; init; }

        /// <summary>Radio as the mission starts.</summary>
        public StoryLine[] Opening { get; init; } = Array.Empty<StoryLine>();
        public StoryLine[][] OpeningByRoute { get; init; }
        public StoryTrigger[] Triggers { get; init; } = Array.Empty<StoryTrigger>();
        /// <summary>Radio once the objective is done, before the debrief screen.</summary>
        public StoryLine[] Debrief { get; init; } = Array.Empty<StoryLine>();
        public StoryLine[][] DebriefByRoute { get; init; }

        /// <summary>World rectangle the camera and spawns are clamped to.</summary>
        public Rectangle Sector { get; init; }
        public Vector2 PlayerSpawn { get; init; }
        public Vector2[] PlayerSpawnByRoute { get; init; }
        public StoryCheckpoint[] Checkpoints { get; init; } = Array.Empty<StoryCheckpoint>();
        public Color Accent { get; init; } = new Color(91, 129, 157);
        public Color[] AccentByRoute { get; init; }

        public int Lives { get; init; } = 3;
        /// <summary>Clear faster than this for the par-time SP bonus.</summary>
        public float ParSeconds { get; init; } = 150f;
        /// <summary>Boss fought in this mission (shown on the radio frame and mission select), or null.</summary>
        public ArenaBossKind? Boss { get; init; }

        /// <summary>Printer items that become printable once this mission is cleared.</summary>
        public ArenaLoadoutWeapon[] RewardWeapons { get; init; } = Array.Empty<ArenaLoadoutWeapon>();
        public ArenaLoadoutAbility[] RewardAbilities { get; init; } = Array.Empty<ArenaLoadoutAbility>();

        /// <summary>
        /// REWRITE in this mission: at most this many rewritten units at once (a new rewrite replaces the oldest).
        /// The Arcade uses <see cref="ArenaRewriteTuning.MaxAllies"/>.
        /// </summary>
        public int RewriteAllyCap { get; init; } = ArenaRewriteTuning.MaxAllies;
        /// <summary>
        /// NOVA hands REWRITE over during this mission (M1): it stays locked until the script unlocks it, except on a
        /// replay. Missions before it never have REWRITE; every mission after it has it from the start.
        /// </summary>
        public bool RewriteHandover { get; init; }

        /// <summary>Arena builder and rules (Story/Missions).</summary>
        public StoryMissionScript Script { get; init; }

        /// <summary>Hidden objective that opens a secret route (null = none).</summary>
        public StorySecret Secret { get; init; }
        /// <summary>Short line for the route map's panel when the mission is not unlocked yet but hinted.</summary>
        public string MapHint { get; init; } = string.Empty;

        public bool HasRoutes => Routes != null && Routes.Length > 0;
        public string BriefingFor(int route) => Pick(BriefingByRoute, route) ?? Briefing;
        public string ObjectiveFor(int route) => Pick(ObjectiveByRoute, route) ?? Objective;
        public StoryLine[] OpeningFor(int route) => Pick(OpeningByRoute, route) ?? Opening;
        public StoryLine[] DebriefFor(int route) => Pick(DebriefByRoute, route) ?? Debrief;
        public Vector2 SpawnFor(int route) => PlayerSpawnByRoute != null && route >= 0 && route < PlayerSpawnByRoute.Length ? PlayerSpawnByRoute[route] : PlayerSpawn;
        public Color AccentFor(int route) => AccentByRoute != null && route >= 0 && route < AccentByRoute.Length ? AccentByRoute[route] : Accent;
        public IEnumerable<StoryCheckpoint> CheckpointsFor(int route) => (Checkpoints ?? Array.Empty<StoryCheckpoint>()).Where(c => c.Route < 0 || c.Route == route);

        private static T Pick<T>(T[] byRoute, int route) where T : class =>
            byRoute != null && route >= 0 && route < byRoute.Length ? byRoute[route] : null;
    }

    /// <summary>An act: its cards and whether finishing it ends the game (ending + credits) instead of "to be continued".</summary>
    public sealed class StoryAct
    {
        public int Number { get; init; }
        /// <summary>The act's name, e.g. "WAKE" (the intro card shows <see cref="Kicker"/> above it).</summary>
        public string Title { get; init; }
        public string IntroLine { get; init; }
        /// <summary>Act complete card title, e.g. "THE WATCHER IS SILENT" (under <see cref="CompleteKicker"/>).</summary>
        public string CompleteTitle { get; init; }
        /// <summary>"ACT I": the small label above the act name.</summary>
        public string Kicker => $"ACT {StoryCampaign.Roman(Number)}";
        public string CompleteKicker => $"ACT {StoryCampaign.Roman(Number)} COMPLETE";
        public string CompleteLine { get; init; } = string.Empty;
        /// <summary>The last act: clearing it plays the ending and credits.</summary>
        public bool IsFinal { get; init; }
    }

    /// <summary>The whole Story: acts, missions in play order, and the end-of-game cards.</summary>
    public sealed class StoryCampaign
    {
        public string Title { get; init; } = "VECTOR";
        public StoryAct[] Acts { get; init; } = Array.Empty<StoryAct>();
        public StoryMission[] Missions { get; init; } = Array.Empty<StoryMission>();
        /// <summary>Acts the game will have; while fewer exist, the last one ends on the in-development card.</summary>
        public int PlannedActs { get; init; } = 3;

        public string EndingTitle { get; init; } = "THE END";
        public string EndingLine { get; init; } = string.Empty;
        /// <summary>After the final act when the true route is open: one card before the true-ending mission.</summary>
        public string DeeperTitle { get; init; } = string.Empty;
        public string DeeperLine { get; init; } = string.Empty;
        /// <summary>The true ending (the last mission off the main line, e.g. THE KEY).</summary>
        public string TrueEndingTitle { get; init; } = string.Empty;
        public string TrueEndingLine { get; init; } = string.Empty;
        public string[] TrueCredits { get; init; }
        /// <summary>
        /// Route graph (Star Fox style map). Null = the missions in order, one after another (tests' small campaigns).
        /// Nodes must be the mission ids.
        /// </summary>
        public ECS_Base.Mechanics.Campaign.Data.RouteGraph Routes { get; init; }
        private ECS_Base.Mechanics.Campaign.Data.RouteGraph _linear;
        /// <summary><see cref="Routes"/>, or a straight line through <see cref="Missions"/>.</summary>
        public ECS_Base.Mechanics.Campaign.Data.RouteGraph Graph => Routes ?? (_linear ??= LinearGraph());

        private ECS_Base.Mechanics.Campaign.Data.RouteGraph LinearGraph()
        {
            var nodes = new List<ECS_Base.Mechanics.Campaign.Data.RouteNode>();
            var edges = new List<ECS_Base.Mechanics.Campaign.Data.RouteEdge>();
            for (int i = 0; i < Missions.Length; i++)
            {
                int column = i - Math.Max(0, FirstIndexOfAct(Missions[i].Act));
                nodes.Add(new ECS_Base.Mechanics.Campaign.Data.RouteNode { Id = Missions[i].Id, Group = Missions[i].Act, Column = column, Row = 0 });
                if (i > 0) edges.Add(new ECS_Base.Mechanics.Campaign.Data.RouteEdge { From = Missions[i - 1].Id, To = Missions[i].Id });
            }
            return new ECS_Base.Mechanics.Campaign.Data.RouteGraph(nodes, edges);
        }

        /// <summary>The mission with this id (null if none).</summary>
        public StoryMission ById(string id) { int i = IndexOf(id); return i >= 0 ? Missions[i] : null; }
        /// <summary>Off the main line (reached by a secret path).</summary>
        public bool IsSecretPath(int index) => IsValidIndex(index) && (Graph.Node(Missions[index].Id)?.Secret ?? false);
        public string CreditsTitle { get; init; } = "CREDITS";
        public string[] Credits { get; init; } = Array.Empty<string>();
        public string ToBeContinuedTitle { get; init; } = "TO BE CONTINUED";
        /// <summary>{0} = the next act's number in roman numerals.</summary>
        public string InDevelopmentLine { get; init; } = "ACT {0} IN DEVELOPMENT";
        /// <summary>Said when a checkpoint is reached.</summary>
        public StoryLine CheckpointLine { get; init; } = StoryLine.Nova("Checkpoint logged.");

        public int Count => Missions.Length;
        public StoryMission this[int index] => Missions[index];
        public bool IsValidIndex(int index) => index >= 0 && index < Missions.Length;
        public int IndexOf(string id) => Array.FindIndex(Missions, m => m.Id == id);
        public StoryAct Act(int number) => Acts.FirstOrDefault(a => a.Number == number);
        public IEnumerable<int> ActNumbers => Missions.Select(m => m.Act).Distinct().OrderBy(a => a);
        public int FirstIndexOfAct(int act) => Array.FindIndex(Missions, m => m.Act == act);
        public int LastIndexOfAct(int act) => Array.FindLastIndex(Missions, m => m.Act == act);
        public bool IsFirstOfAct(int index) => IsValidIndex(index) && FirstIndexOfAct(Missions[index].Act) == index;
        /// <summary>
        /// The act ends after this mission: on the main line (plain edges) nothing follows it in the same act. With a
        /// route graph the last mission in the array is no longer the act's end (secret missions are appended).
        /// </summary>
        public bool IsLastOfAct(int index)
        {
            if (!IsValidIndex(index)) return false;
            if (Routes == null) return LastIndexOfAct(Missions[index].Act) == index;
            string next = Graph.Next(Missions[index].Id, _ => false, preferSecret: false);
            return next == null || ById(next)?.Act != Missions[index].Act;
        }
        /// <summary>The last mission of the act on the main line (the act's boss), or -1.</summary>
        public int MainEndOfAct(int act)
        {
            for (int i = 0; i < Missions.Length; i++) if (Missions[i].Act == act && !IsSecretPath(i) && IsLastOfAct(i)) return i;
            return LastIndexOfAct(act);
        }
        /// <summary>Mission number shown to the player (01, 02 ... across all acts).</summary>
        public static string Number(int index) => (index + 1).ToString("00");

        /// <summary>
        /// Mission code shown to the player: "01".."15" on the main line, "S1".."S6" for missions off it (secret paths
        /// are appended after the main line, so their index is not their place in the story).
        /// </summary>
        public string Code(int index)
        {
            if (!IsSecretPath(index)) return Number(index);
            int n = 0;
            for (int i = 0; i <= index; i++) if (IsSecretPath(i)) n++;
            return "S" + n;
        }

        public static string Roman(int number) => number switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", _ => number.ToString() };

        /// <summary>Mission that unlocks a printer weapon (null = available from the start).</summary>
        public StoryMission RewardSource(ArenaLoadoutWeapon weapon) => Missions.FirstOrDefault(m => m.RewardWeapons != null && m.RewardWeapons.Contains(weapon));
        public StoryMission RewardSource(ArenaLoadoutAbility ability) => Missions.FirstOrDefault(m => m.RewardAbilities != null && m.RewardAbilities.Contains(ability));
    }
}
