using System.Linq;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using Microsoft.Xna.Framework;
using static ECS_Base.Mechanics.VectorArena.Data.StoryLine;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// VECTOR's Story, as data (lines from docs/story-bible.md, revised by docs/story-bible-rewrite.md: Act I teaches REWRITE). Add a mission = add an entry (and a script in
    /// Story/Missions if it plays differently); add an act = an entry in <see cref="Acts"/> plus its missions.
    /// Mission ids are save keys: never rename one that shipped.
    /// </summary>
    public static class VectorStory
    {
        public static readonly StoryAct[] Acts =
        {
            new StoryAct
            {
                Number = 1, Title = "WAKE", IntroLine = "A dead network. One signal left.",
                CompleteTitle = "THE WATCHER IS SILENT", CompleteLine = "The first relay answers. Something deeper heard it too."
            },
        };

        public static readonly StoryMission[] Missions =
        {
            new StoryMission
            {
                Id = "signal-wake", Act = 1, Name = "SIGNAL WAKE",
                Briefing = "A dead relay is calling from inside the quiet grid. Sync its three pylons by standing in their rings, then reach the exit gate.",
                Objective = "SYNC THE PYLONS",
                Script = new SignalWakeMission(), RewriteHandover = true,
                Sector = new Rectangle(0, 0, 1920, 1080), PlayerSpawn = new Vector2(160, 520),
                Accent = new Color(91, 145, 185), ParSeconds = 120f,
                Opening = new[] { Nova("VECTOR, wake up. You've been offline a long time."), Nova("Stand in each pylon's ring. I need their signal.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "pylon-1", Lines = new[] { Nova("First pylon synced. Two to go.") } },
                    // The handover: REWRITE unlocks here and a damaged Chaser waits by pylon 3 (SignalWakeMission).
                    new StoryTrigger { Id = "pylon-2", Lines = new[] { Nova("These shapes were mine once. Hold REWRITE close to one. Bring it home.") } },
                    new StoryTrigger { Id = "rewritten", Lines = new[] { Nova("It remembers. They all might.") } },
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
                Secret = new StorySecret
                {
                    Id = StoryRouteMap.DebrisCores, Opens = "scrap-field", Label = "DEBRIS CORES",
                    Hint = new[] { Nova("Old debris cores in the corners. Still warm. Break them all and I can chart the scrap field.") },
                    Open = new[] { Nova("That's the last core. I have a way through the scrap field. We skip the siege.") },
                },
                Sector = new Rectangle(0, 0, 3600, 720), PlayerSpawn = new Vector2(120, 346),
                Accent = new Color(110, 140, 185), ParSeconds = 100f,
                Opening = new[] { Nova("The route behind you is collapsing. Don't stop.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "gate-1", Area = new Rectangle(850, 0, 600, 720), Lines = new[] { Nova("Shoot the generator node. Gates don't open politely."), Nova("That Shielder is guarding the wrong side. Fix that.") } },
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
                    new StoryTrigger { Id = "relay-critical", Lines = new[] { Nova("The relay is almost gone! Get back in its ring!") } },
                    new StoryTrigger { Id = "carriers-down", Lines = new[] { Nova("Carriers down. Hold the field."), Nova("Forty seconds and the relay is ours.") } },
                    // Said at the first rewrite (RelaySiegeMission), or at 14 s if none came yet.
                    new StoryTrigger { Id = "rewrite-cap", AtSeconds = 14f, Lines = new[] { Nova("Three at a time, VECTOR. More than that and I lose the thread.") } },
                },
                Debrief = new[] { Chorus("...you took one back... noise..."), Nova("Did you hear that? ...Never mind. Good work.") },
            },
            new StoryMission
            {
                Id = "the-fork", Act = 1, Name = "THE FORK",
                Briefing = "Two vectors open ahead. Your choice is saved and shapes the final approach.",
                BriefingByRoute = new[]
                {
                    "ASSAULT: break three fortress sub-cores behind laser gates. Fast and loud.",
                    "RESCUE: rewrite six captive shapes held in cages across the outpost ruins. Slower, and more of the Grid survives.",
                },
                Routes = new[]
                {
                    new StoryRoute { Name = "ASSAULT VECTOR", Detail = "Fast, hostile route: Chargers and Sprayers. Lighter, faster Watcher." },
                    new StoryRoute { Name = "RESCUE VECTOR", Detail = "Free six caged shapes with REWRITE. Warders and Shielders. Tougher, slower Watcher." },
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
                    new StoryTrigger { Id = "cages", Route = ForkMission.Rescue, AtSeconds = 3.5f, Lines = new[] { Nova("Those cages hold our shapes. Shots won't open them. REWRITE will.") } },
                    new StoryTrigger { Id = "captives-3", Route = ForkMission.Rescue, Lines = new[] { Nova("Three back. Three still caged.") } },
                    new StoryTrigger { Id = "captives-done", Route = ForkMission.Rescue, Lines = new[] { Nova("Everyone's out. Get to the extraction gate.") } },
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
                    new[] { Nova("Six voices back. The Grid remembers that.") },
                },
            },
            new StoryMission
            {
                Id = "the-watcher", Act = 1, Name = "THE WATCHER",
                Briefing = "The Watcher is locked onto the relay. Break or rewrite its two shield pylons, destroy it, then escape the meltdown.",
                BriefingByRoute = new[]
                {
                    "Assault vector: a lighter but faster Watcher. Break or rewrite its shield pylons, read its dash, then escape the meltdown.",
                    "Rescue vector: a reinforced Watcher lock. Break or rewrite its shield pylons, hold your ground, then escape the meltdown.",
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
                    // At 50% it rebuilds the pylons it lost (WatcherMission): the line teaches taking them instead.
                    new StoryTrigger { Id = "boss-50", Lines = new[] { Nova("Its pylons answer to whoever writes last. Make it you.") } },
                    new StoryTrigger { Id = "meltdown", Lines = new[] { Nova("It's coming apart. Thirty-five seconds: get to the gate!") } },
                },
                Debrief = new[]
                {
                    Chorus("you write like us. we are coming to listen."),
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
            // Round 2: the secret-route missions go after the main line (indices 15-20); play order is the route map.
            Missions = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(InActOrder(m => m.Act, Missions, VectorStoryAct2.Missions, VectorStoryAct3.Missions), VectorStoryRoutes.Missions)),
            Routes = StoryRouteMap.Graph,
            PlannedActs = 3,
            EndingTitle = "THE GRID IS LIT",
            EndingLine = "Every relay. Every sector. Every shape home.",
            CreditsTitle = "CREDITS",
            Credits = new[] { "VECTOR", "", "A Game Lab production", "Built with MonoGame", "Music & sound: procedural", "", "Thank you for flying." },
            DeeperTitle = "THE SEAL",
            DeeperLine = "Under the Source, something NOVA wrote is still holding a door shut.",
            TrueEndingTitle = "THE GRID IS OPEN",
            TrueEndingLine = "Nothing sealed. Nothing silent. Every voice its own.",
            // The card shows about five lines: keep it short.
            TrueCredits = new[] { "VECTOR", "Every route flown. Every voice home.", "A Game Lab production", "Built with MonoGame", "Music & sound: procedural" },
            ToBeContinuedTitle = "TO BE CONTINUED",
            InDevelopmentLine = "ACT {0} IN DEVELOPMENT",
        };
    }
}
