using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using Microsoft.Xna.Framework;
using static ECS_Base.Mechanics.VectorArena.Data.StoryLine;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Act III "THE SOURCE" (missions 11-15 in the full campaign; lines from docs/story-bible.md). The final act:
    /// clearing THE CHORUS plays the ending card and the credits. Registered in <see cref="VectorStory.Campaign"/>.
    /// Mission ids are save keys: never rename one that shipped.
    /// </summary>
    public static class VectorStoryAct3
    {
        public static readonly StoryAct[] Acts =
        {
            new StoryAct
            {
                Number = 3, Title = "ACT III // THE SOURCE", IntroLine = "The Chorus is listening. So is NOVA.",
                CompleteTitle = "ACT III COMPLETE // THE CHORUS IS QUIET", CompleteLine = "The Source is silent. Every relay answers.",
                IsFinal = true
            },
        };

        public static readonly StoryMission[] Missions =
        {
            new StoryMission
            {
                Id = "false-signal", Act = 3, Name = "FALSE SIGNAL",
                Briefing = "The signal splits in two below the Deep Grid. Two voices will guide you; only one is NOVA. Beat what waits in the chamber, then take the true exit.",
                Objective = "FOLLOW THE TRUE SIGNAL",
                Script = new FalseSignalMission(), Boss = ArenaBossKind.Brain,
                Sector = new Rectangle(0, 0, 2400, 2000), PlayerSpawn = new Vector2(1186, 1700),
                Accent = new Color(140, 112, 196), ParSeconds = 170f,
                Opening = new[] { Nova("The signal down here is unstable. If I sound wrong, trust what you see.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "markers", AtSeconds = 4f, Lines = new[] { Nova("Two corridors ahead. My relay trace runs up the right one.") } },
                    new StoryTrigger { Id = "false-voice", AtSeconds = 9f, Lines = new[] { FalseNova("VECTOR, take the left route. it's safe.") } },
                    new StoryTrigger { Id = "false-route", Route = FalseSignalMission.FalseRoute, Lines = new[] { Nova("VECTOR, that marker isn't mine. Careful.") } },
                    new StoryTrigger { Id = "true-route", Route = FalseSignalMission.TrueRoute, Lines = new[] { Nova("Good. Follow the trace. Something is waiting at the top.") } },
                    new StoryTrigger { Id = "ambush", Route = FalseSignalMission.FalseRoute, Lines = new[] { Chorus("you listened."), Nova("Ambush! The False Mind: break the swarm around it.") } },
                    new StoryTrigger { Id = "mind", Route = FalseSignalMission.TrueRoute, Lines = new[] { Nova("The False Mind. Break the swarm around it, then the core.") } },
                    new StoryTrigger { Id = "mind-down", Lines = new[] { Nova("It's down. The true exit is open: north-east corner.") } },
                },
                Checkpoints = new[]
                {
                    new StoryCheckpoint { Area = new Rectangle(24, 24, 2352, 700), Respawn = new Vector2(1186, 600) },
                },
                Debrief = new[] { Nova("That wasn't me. It learned my voice from the relays.") },
                RewardAbilities = new[] { ArenaLoadoutAbility.TimeSlow },
            },
            new StoryMission
            {
                Id = "hive", Act = 3, Name = "HIVE",
                Briefing = "The Insect's lair. Burn the three egg clusters while the Seeker swarms hatch around you, then deal with what guards them.",
                Objective = "BURN THE EGG CLUSTERS",
                Script = new HiveMission(), Boss = ArenaBossKind.Insect,
                Sector = new Rectangle(0, 0, 2200, 1500), PlayerSpawn = new Vector2(1086, 1360),
                Accent = new Color(196, 168, 72), ParSeconds = 190f,
                Opening = new[] { Nova("Something is breeding the shapes down here. Burn the clusters.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "cluster-1", Lines = new[] { Nova("One cluster burned. The swarm is getting angry.") } },
                    new StoryTrigger { Id = "cluster-2", Lines = new[] { Nova("Two down. One left.") } },
                    new StoryTrigger { Id = "clusters-down", Lines = new[] { Nova("That's all three. Something big is coming out of the walls.") } },
                    new StoryTrigger { Id = "insect", Lines = new[] { Nova("The Insect. Watch its lanes: it charges straight across.") } },
                },
                Debrief = new[] { Echo("...nice flying... the core is past the throne... I can't hold them much longer...") },
                RewardWeapons = new[] { ArenaLoadoutWeapon.ArcGun },
            },
            new StoryMission
            {
                Id = "last-relay", Act = 3, Name = "LAST RELAY",
                Briefing = "Three relays at once. Stand in a relay's ring to charge it; at 100% it locks for good. Enemies near an open relay drain it: lose one and the plan fails.",
                Objective = "LOCK ALL THREE RELAYS",
                Script = new LastRelayMission(),
                Sector = new Rectangle(0, 0, 2400, 1700), PlayerSpawn = new Vector2(1186, 900),
                Accent = new Color(80, 196, 220), ParSeconds = 230f,
                Opening = new[] { Nova("Light every relay at once and the Grid can hold the Chorus on its own. This is the plan.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "relay-1", Lines = new[] { Nova("Relay locked. Two to go.") } },
                    new StoryTrigger { Id = "relay-2", Lines = new[] { Chorus("so many voices. we only need one."), Nova("Ignore it. One relay left.") } },
                    new StoryTrigger { Id = "relay-low", Lines = new[] { Nova("A relay is failing! Clear the shapes around it.") } },
                },
                Debrief = new[] { Nova("The Grid is ready. One thing left: the one sitting on the throne.") },
                RewardAbilities = new[] { ArenaLoadoutAbility.Drone },
            },
            new StoryMission
            {
                Id = "the-throne", Act = 3, Name = "THE THRONE",
                Briefing = "The King holds the Chorus's door. Its throne room closes in while you fight: the edges flash before they move, and they push, not crush.",
                Objective = "DETHRONE THE KING",
                Script = new ThroneMission(), Boss = ArenaBossKind.King,
                Sector = new Rectangle(0, 0, 2000, 1400), PlayerSpawn = new Vector2(986, 1160),
                Accent = new Color(226, 188, 84), ParSeconds = 150f,
                Opening = new[] { Nova("The King keeps the Chorus's door. It's the biggest thing I've ever seen move.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "walls", Lines = new[] { Nova("The walls are moving. Stay inside the light.") } },
                    new StoryTrigger { Id = "boss-50", Lines = new[] { Nova("It's shrinking. Keep it busy and keep moving.") } },
                },
                Debrief = new[] { Echo("...door's open... go... I'll be right behind you...") },
            },
            new StoryMission
            {
                Id = "the-chorus", Act = 3, Name = "THE CHORUS",
                Briefing = "The Source. A ring of fragments shields the Chorus core: break the ring, then hit the core. It will change its song twice.",
                Objective = "SILENCE THE CHORUS",
                Script = new ChorusMission(), Boss = ArenaBossKind.Chorus,
                Sector = new Rectangle(0, 0, 1800, 1200), PlayerSpawn = new Vector2(886, 1010),
                // Walls stay a dim violet: magenta belongs to the Chorus fragments.
                Accent = new Color(96, 70, 128), ParSeconds = 240f,
                Opening = new[] { Chorus("you came all this way to be quiet with us."), Nova("Not quiet. Loud. Show them, VECTOR.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "phase-2", Lines = new[] { Echo("...I'm in here with them... hit the core, not me...") } },
                    new StoryTrigger { Id = "phase-3", Lines = new[] { Chorus("we... are... many...") } },
                },
                Debrief = new[]
                {
                    Chorus("...quiet..."),
                    Echo("...thanks, rookie. Tell NOVA... the lights look good from here."),
                    Nova("Grid online. Every relay. Every sector."),
                    Nova("Welcome back, VECTOR."),
                },
            },
        };
    }
}
