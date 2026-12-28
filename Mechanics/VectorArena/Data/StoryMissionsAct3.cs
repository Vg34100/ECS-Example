using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using Microsoft.Xna.Framework;
using static ECS_Base.Mechanics.VectorArena.Data.StoryLine;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Act III "THE SOURCE" (missions 11-15 in the full campaign; lines from docs/story-bible.md and the approved revision
    /// docs/story-bible-rewrite.md: the Chorus writes back, and the final is a rewrite). The final act: taking THE CHORUS
    /// back plays the ending card and the credits. Registered in <see cref="VectorStory.Campaign"/>.
    /// Mission ids are save keys: never rename one that shipped.
    /// </summary>
    public static class VectorStoryAct3
    {
        public static readonly StoryAct[] Acts =
        {
            new StoryAct
            {
                Number = 3, Title = "THE SOURCE", IntroLine = "The Chorus is listening. So is NOVA.",
                CompleteTitle = "THE CHORUS IS HOME", CompleteLine = "The Source answers. Every shape is going home.",
                IsFinal = true
            },
        };

        public static readonly StoryMission[] Missions =
        {
            new StoryMission
            {
                Id = "false-signal", Act = 3, Name = "FALSE SIGNAL",
                Briefing = "The signal splits in two below the Deep Grid. Two voices will guide you; only one is NOVA. The False Mind copies itself: copies take REWRITE, the real one won't. Beat it, then take the true exit.",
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
                    new StoryTrigger { Id = "clones", Lines = new[] { FalseNova("VECTOR, rewrite the left one. quick.") } },
                    new StoryTrigger { Id = "rejected", Lines = new[] { Nova("It refused you. That one is real. Copies take the rewrite.") } },
                    new StoryTrigger { Id = "clone", Lines = new[] { Nova("A copy takes the rewrite. Find the one that won't.") } },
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
                Briefing = "The Insect's lair. Burn the three egg clusters or rewrite them to hatch for you, then deal with what guards them. Their keeper is held in the middle.",
                Objective = "BURN OR REWRITE THE CLUSTERS",
                Script = new HiveMission(), Boss = ArenaBossKind.Insect,
                Secret = new StorySecret
                {
                    Id = StoryRouteMap.HiveFive, Opens = "the-quiet", Label = "ALLIES",
                    Hint = new[] { Nova("Five of them alive at once while the Insect is out, and the King's court won't hear us coming.") },
                    Open = new[] { Nova("Five voices. That's enough to walk past a sleeping court. The quiet way is open.") },
                },
                Sector = new Rectangle(0, 0, 2200, 1500), PlayerSpawn = new Vector2(1086, 1360),
                Accent = new Color(196, 168, 72), ParSeconds = 190f,
                Opening = new[] { Nova("Something is breeding the shapes down here. Burn them, or teach them. Your choice.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "taught", Lines = new[] { Nova("That cluster hatches for us now. Short-lived, but ours.") } },
                    new StoryTrigger { Id = "tether", Lines = new[] { Nova("The keeper was holding every cluster at once. TETHER is yours.") } },
                    new StoryTrigger { Id = "cluster-1", Lines = new[] { Nova("One cluster down. The swarm is getting angry.") } },
                    new StoryTrigger { Id = "cluster-2", Lines = new[] { Nova("Two down. One left.") } },
                    new StoryTrigger { Id = "clusters-down", Lines = new[] { Nova("That's all three. Something big is coming out of the walls.") } },
                    new StoryTrigger { Id = "insect", Lines = new[] { Nova("The Insect. Watch its lanes: it charges straight across.") } },
                },
                Debrief = new[] { Echo("...nice flying. The core is past the throne. I'll take that door with you.") },
                RewardWeapons = new[] { ArenaLoadoutWeapon.ArcGun },
            },
            new StoryMission
            {
                Id = "last-relay", Act = 3, Name = "LAST RELAY",
                Briefing = "Three relays at once. Stand in a ring to charge it; at 100% it locks. Enemies near an open relay drain it. Casters will try to write your allies back: shoot them. You can hold five allies here.",
                Objective = "LOCK ALL THREE RELAYS",
                Script = new LastRelayMission(), RewriteAllyCap = 5,
                Secret = new StorySecret
                {
                    Id = StoryRouteMap.RelayGhost, Opens = "ghost-relay", Label = "GHOST RELAY",
                    Hint = new[] { Nova("There's a fourth relay on this band. Faint, north-east. It isn't on my map.") },
                    Open = new[] { Nova("The fourth relay answers. Someone built it after I stopped looking.") },
                },
                Sector = new Rectangle(0, 0, 2400, 1700), PlayerSpawn = new Vector2(1186, 900),
                Accent = new Color(80, 196, 220), ParSeconds = 230f,
                Opening = new[] { Nova("Light every relay at once and the Grid can hold the Chorus on its own. This is the plan."), Nova("Five allies this time. I can hold the thread.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "relay-1", Lines = new[] { Nova("Relay locked. Two to go.") } },
                    new StoryTrigger { Id = "relay-2", Lines = new[] { Chorus("so many voices. we only need one."), Nova("Ignore it. One relay left.") } },
                    new StoryTrigger { Id = "relay-a-50", Lines = new[] { Nova("Relay A is under attack. It's at half.") } },
                    new StoryTrigger { Id = "relay-a-25", Lines = new[] { Nova("Relay A is failing! Clear the shapes around it!") } },
                    new StoryTrigger { Id = "relay-b-50", Lines = new[] { Nova("Relay B is under attack. It's at half.") } },
                    new StoryTrigger { Id = "relay-b-25", Lines = new[] { Nova("Relay B is failing! Clear the shapes around it!") } },
                    new StoryTrigger { Id = "relay-c-50", Lines = new[] { Nova("Relay C is under attack. It's at half.") } },
                    new StoryTrigger { Id = "relay-c-25", Lines = new[] { Nova("Relay C is failing! Clear the shapes around it!") } },
                    new StoryTrigger { Id = "caster", Lines = new[] { Nova("It's writing them back! One hit on the caster breaks it.") } },
                    new StoryTrigger { Id = "taken-back", Lines = new[] { Nova("That's my key. REWRITE is how the Chorus began. It ran wild.") } },
                    new StoryTrigger { Id = "broken", Lines = new[] { Chorus("...you hold them... we held them first...") } },
                },
                Debrief = new[] { Nova("The Grid is ready. One thing left: the one sitting on the throne.") },
                RewardAbilities = new[] { ArenaLoadoutAbility.Drone },
            },
            new StoryMission
            {
                Id = "the-throne", Act = 3, Name = "THE THRONE",
                Briefing = "The King holds the Chorus's door. Its throne room closes in while you fight: the edges flash, then push. Its guards can be rewritten: they hold the walls back.",
                Objective = "DETHRONE THE KING",
                Script = new ThroneMission(), Boss = ArenaBossKind.King,
                Sector = new Rectangle(0, 0, 2000, 1400), PlayerSpawn = new Vector2(986, 1160),
                Accent = new Color(226, 188, 84), ParSeconds = 150f,
                Opening = new[] { Nova("The King keeps the Chorus's door. It's the biggest thing I've ever seen move."), Echo("...right off your wing, rookie. Take its guards.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "walls", Lines = new[] { Nova("The walls are moving. Stay inside the light.") } },
                    new StoryTrigger { Id = "guard", Lines = new[] { Echo("...that guard's ours. Feel the walls give? Again.") } },
                    new StoryTrigger { Id = "boss-50", Lines = new[] { Nova("It's shrinking. Keep it busy and keep moving.") } },
                },
                Debrief = new[] { Echo("...door's open. I'm still on your wing. Let's finish it.") },
            },
            new StoryMission
            {
                Id = "the-chorus", Act = 3, Name = "THE CHORUS",
                Briefing = "The Source. A ring of fragments shields the Chorus core: break or rewrite the ring, then wear the core down. It changes its song twice. The last hit is a REWRITE.",
                Objective = "TAKE THE CHORUS BACK",
                Script = new ChorusMission(), Boss = ArenaBossKind.Chorus,
                Secret = new StorySecret
                {
                    Id = StoryRouteMap.TrueRoute, Opens = StoryRouteMap.TrueEnding,
                    Hint = new[] { Echo("...you took the quiet ways, rookie. There's a door under this one.") },
                    Open = new[] { Nova("Under the Source. The seal I wrote. We open it next.") },
                },
                Sector = new Rectangle(0, 0, 1800, 1200), PlayerSpawn = new Vector2(886, 1010),
                // Walls stay a dim violet: magenta belongs to the Chorus fragments.
                Accent = new Color(96, 70, 128), ParSeconds = 240f,
                Opening = new[] { Chorus("you came all this way to be quiet with us."), Nova("Not quiet. Loud. Show them, VECTOR.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "fragments", Lines = new[] { Nova("Those fragments were shapes once. Rewrite one: it turns on the ring.") } },
                    new StoryTrigger { Id = "phase-2", Lines = new[] { Echo("...it's pulling your shapes back. Hit the core to break its hold.") } },
                    new StoryTrigger { Id = "phase-3", Lines = new[] { Chorus("we... are... many...") } },
                    new StoryTrigger { Id = "pinned", Lines = new[] { Nova("Its own key, VECTOR. Hold REWRITE on the core. Write it home.") } },
                },
                Debrief = new[]
                {
                    Chorus("...we... remember... the Grid..."),
                    Echo("...thanks, rookie..."),
                    Nova("Grid online. Every relay. Every sector."),
                    Nova("Welcome back, VECTOR."),
                },
            },
        };
    }
}
