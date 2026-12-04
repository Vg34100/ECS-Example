using System.Linq;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using Microsoft.Xna.Framework;
using static ECS_Base.Mechanics.VectorArena.Data.StoryLine;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// VECTOR's Story, as data (lines from docs/story-bible.md). Add a mission = add an entry (and a script in
    /// Story/Missions if it plays differently); add an act = an entry in <see cref="Acts"/> plus its missions.
    /// Mission ids are save keys: never rename one that shipped.
    /// </summary>
    public static class VectorStory
    {
        public static readonly StoryAct[] Acts =
        {
            new StoryAct
            {
                Number = 1, Title = "ACT I // WAKE", IntroLine = "A dead network. One signal left.",
                CompleteTitle = "ACT I COMPLETE // THE WATCHER IS SILENT", CompleteLine = "The first relay answers. Something deeper heard it too."
            },
        };

        public static readonly StoryMission[] Missions =
        {
            new StoryMission
            {
                Id = "signal-wake", Act = 1, Name = "SIGNAL WAKE",
                Briefing = "A dead relay is calling from inside the quiet grid. Sync its three pylons by standing in their rings, then reach the exit gate.",
                Objective = "SYNC THE PYLONS",
                Script = new SignalWakeMission(),
                Sector = new Rectangle(0, 0, 1920, 1080), PlayerSpawn = new Vector2(160, 520),
                Accent = new Color(91, 145, 185), ParSeconds = 120f,
                Opening = new[] { Nova("VECTOR, wake up. You've been offline a long time."), Nova("Stand in each pylon's ring. I need their signal.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "pylon-1", Lines = new[] { Nova("First pylon synced. Two to go.") } },
                    new StoryTrigger { Id = "pylon-2", Lines = new[] { Nova("Two of three. The shapes are noticing you.") } },
                    new StoryTrigger { Id = "pylons-done", Lines = new[] { Nova("All three synced. Exit gate open on the east side.") } },
                },
                Checkpoints = new[]
                {
                    new StoryCheckpoint { Area = new Rectangle(628, 24, 652, 1032), Respawn = new Vector2(780, 520) },
                    new StoryCheckpoint { Area = new Rectangle(1328, 24, 568, 1032), Respawn = new Vector2(1400, 520) },
                },
                Debrief = new[] { Nova("Signal holding. That's the first light in this sector in years.") },
            },
            new StoryMission
            {
                Id = "debris-run", Act = 1, Name = "DEBRIS RUN",
                Briefing = "The route collapses behind you. Fly the trench east: shoot the generator nodes to open the blast gates and time the security lasers.",
                Objective = "REACH THE EXIT BEACON",
                Script = new DebrisRunMission(),
                Sector = new Rectangle(0, 0, 3600, 720), PlayerSpawn = new Vector2(120, 346),
                Accent = new Color(110, 140, 185), ParSeconds = 100f,
                Opening = new[] { Nova("The route behind you is collapsing. Don't stop.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "gate-1", Area = new Rectangle(1100, 0, 350, 720), Lines = new[] { Nova("Shoot the generator node. Gates don't open politely.") } },
                    new StoryTrigger { Id = "gate-1-open", Lines = new[] { Nova("Gate open. Keep moving.") } },
                    new StoryTrigger { Id = "lasers", Area = new Rectangle(1700, 0, 300, 720), Lines = new[] { Nova("Security lasers ahead. Wait for the blink, then go.") } },
                    new StoryTrigger { Id = "gate-2-open", Lines = new[] { Nova("Second gate down. Beacon ahead.") } },
                },
                Checkpoints = new[]
                {
                    new StoryCheckpoint { Area = new Rectangle(1500, 24, 140, 672), Respawn = new Vector2(1540, 346) },
                    new StoryCheckpoint { Area = new Rectangle(2110, 24, 140, 672), Respawn = new Vector2(2160, 346) },
                    new StoryCheckpoint { Area = new Rectangle(2950, 24, 140, 672), Respawn = new Vector2(3000, 346) },
                },
                Debrief = new[] { Nova("Drive stable. You fly like the old units did.") },
            },
            new StoryMission
            {
                Id = "relay-siege", Act = 1, Name = "RELAY SIEGE",
                Briefing = "A relay core is exposed. Destroy the two carrier pods feeding drones into the field, then hold the relay. Stand in its ring to repair it.",
                Objective = "DEFEND AND REPAIR THE RELAY",
                Script = new RelaySiegeMission(),
                Sector = new Rectangle(0, 0, 2400, 1600), PlayerSpawn = new Vector2(1186, 840),
                Accent = new Color(80, 210, 225), ParSeconds = 150f,
                Opening = new[] { Nova("This relay is our voice. If it falls, we go quiet again.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "carriers", AtSeconds = 4f, Lines = new[] { Nova("Two carrier pods are feeding drones in. Destroy both.") } },
                    new StoryTrigger { Id = "relay-damaged", Lines = new[] { Nova("Relay at half. Stand in its ring to repair it.") } },
                    new StoryTrigger { Id = "carriers-down", Lines = new[] { Nova("Carriers down. Hold the field."), Nova("Forty seconds and the relay is ours.") } },
                },
                Debrief = new[] { Chorus("...noise..."), Nova("Did you hear that? ...Never mind. Good work.") },
            },
            new StoryMission
            {
                Id = "the-fork", Act = 1, Name = "THE FORK",
                Briefing = "Two vectors open ahead. Your choice is saved and shapes the final approach.",
                BriefingByRoute = new[]
                {
                    "ASSAULT: break three fortress sub-cores behind laser gates. Fast and loud.",
                    "RESCUE: sync three survivor pods across the outpost ruins. Slower, and more of the Grid survives.",
                },
                Routes = new[]
                {
                    new StoryRoute { Name = "ASSAULT VECTOR", Detail = "Fast, hostile route: Chargers and Sprayers. Lighter, faster Watcher." },
                    new StoryRoute { Name = "RESCUE VECTOR", Detail = "Longer protective route: Warders and Shielders. Tougher, slower Watcher." },
                },
                Objective = "CHOOSE YOUR VECTOR",
                ObjectiveByRoute = new[] { "ASSAULT VECTOR", "RESCUE VECTOR" },
                Script = new ForkMission(),
                Sector = new Rectangle(0, 0, 3200, 1800),
                PlayerSpawnByRoute = new[] { new Vector2(160, 480), new Vector2(160, 1350) }, PlayerSpawn = new Vector2(160, 480),
                Accent = new Color(245, 120, 70), AccentByRoute = new[] { new Color(245, 120, 70), new Color(90, 230, 170) },
                ParSeconds = 170f,
                Opening = new[] { Nova("Two routes. Assault is fast. Rescue keeps more of the Grid alive."), Nova("Your vector decides what survives.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "core-1", Route = ForkMission.Assault, Lines = new[] { Nova("Sub-core down. Two left.") } },
                    new StoryTrigger { Id = "core-2", Route = ForkMission.Assault, Lines = new[] { Nova("One sub-core left. Their shield is failing.") } },
                    new StoryTrigger { Id = "cores-done", Route = ForkMission.Assault, Lines = new[] { Nova("Fortress open. Reach the extraction gate.") } },
                    new StoryTrigger { Id = "pod-1", Route = ForkMission.Rescue, Lines = new[] { Nova("Survivor pod synced. Two left.") } },
                    new StoryTrigger { Id = "pod-2", Route = ForkMission.Rescue, Lines = new[] { Nova("One pod left.") } },
                    new StoryTrigger { Id = "pods-done", Route = ForkMission.Rescue, Lines = new[] { Nova("Everyone's aboard. Get to the extraction gate.") } },
                },
                Checkpoints = new[]
                {
                    new StoryCheckpoint { Route = ForkMission.Assault, Area = new Rectangle(870, 24, 200, 1752), Respawn = new Vector2(900, 886) },
                    new StoryCheckpoint { Route = ForkMission.Assault, Area = new Rectangle(1670, 24, 200, 1752), Respawn = new Vector2(1700, 886) },
                    new StoryCheckpoint { Route = ForkMission.Rescue, Area = new Rectangle(1560, 24, 300, 1752), Respawn = new Vector2(1600, 886) },
                    new StoryCheckpoint { Route = ForkMission.Rescue, Area = new Rectangle(2360, 24, 300, 1752), Respawn = new Vector2(2400, 1300) },
                },
                DebriefByRoute = new[]
                {
                    new[] { Nova("Fast and loud. They know where we are now.") },
                    new[] { Nova("You brought them home. The Grid remembers that.") },
                },
            },
            new StoryMission
            {
                Id = "the-watcher", Act = 1, Name = "THE WATCHER",
                Briefing = "The Watcher is locked onto the relay. Break its two shield pylons, destroy it, then escape the meltdown.",
                BriefingByRoute = new[]
                {
                    "Assault vector: a lighter but faster Watcher. Break its shield pylons, read its dash, then escape the meltdown.",
                    "Rescue vector: a reinforced Watcher lock. Break its shield pylons, hold your ground, then escape the meltdown.",
                },
                RouteFrom = "the-fork",
                Objective = "BREAK THE WATCHER LOCK",
                Script = new WatcherMission(), Boss = ArenaBossKind.Eye,
                Sector = new Rectangle(0, 0, 2400, 2400), PlayerSpawn = new Vector2(1186, 2136),
                Accent = new Color(215, 80, 130), ParSeconds = 180f,
                Opening = new[] { Nova("Something big is locked onto the relay. It has been watching since you woke.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "shield-down", Lines = new[] { Nova("Shield pylons down. Its core is open: fire!") } },
                    new StoryTrigger { Id = "boss-50", Lines = new[] { Nova("Its shell is fracturing. Keep pressure on it.") } },
                    new StoryTrigger { Id = "meltdown", Lines = new[] { Nova("It's coming apart. Thirty-five seconds: get to the gate!") } },
                },
                Debrief = new[]
                {
                    Chorus("we were quiet. you made noise. we are coming to listen."),
                    Nova("That came from deep inside the Grid. VECTOR... we need to go down there."),
                },
            },
        };

        /// <summary>Joins act / mission arrays, ordered by act (stable: missions keep their order inside an act).</summary>
        private static T[] InActOrder<T>(System.Func<T, int> act, params T[][] parts) =>
            System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.SelectMany(parts, p => p), act));

        public static readonly StoryCampaign Campaign = new StoryCampaign
        {
            Title = "VECTOR",
            // Later acts register here, one array each; missions are put in act order, so the order of the arrays does not matter.
            Acts = InActOrder(a => a.Number, Acts, new[] { VectorStoryAct2.Act }, VectorStoryAct3.Acts),
            Missions = InActOrder(m => m.Act, Missions, VectorStoryAct2.Missions, VectorStoryAct3.Missions),
            PlannedActs = 3,
            EndingTitle = "THE GRID IS LIT",
            EndingLine = "Every relay. Every sector.",
            CreditsTitle = "CREDITS",
            Credits = new[] { "VECTOR", "", "A Game Lab production", "Built with MonoGame", "Music & sound: procedural", "", "Thank you for flying." },
            ToBeContinuedTitle = "TO BE CONTINUED",
            InDevelopmentLine = "ACT {0} IN DEVELOPMENT",
        };
    }
}
