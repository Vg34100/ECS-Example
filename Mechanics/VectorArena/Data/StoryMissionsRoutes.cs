using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using Microsoft.Xna.Framework;
using static ECS_Base.Mechanics.VectorArena.Data.StoryLine;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Round 2 secret-route missions (docs/vector-r2-vr2-routes.md): appended after the 15 main missions (indices 15-20)
    /// so old saves and index-based tools keep their meaning; where they sit in the story is the route map
    /// (<see cref="StoryRouteMap"/>). No printer rewards: every printer item stays on the main line. SP bonuses as usual.
    /// Mission ids are save keys: never rename. Par times are first guesses (not playtested for balance).
    /// </summary>
    public static class VectorStoryRoutes
    {
        public static readonly StoryMission[] Missions =
        {
            new StoryMission
            {
                Id = "scrap-field", Act = 1, Name = "SCRAP FIELD",
                Briefing = "The debris cores showed a way around the siege. A relay is buried in a scrap field, jammed by three scrap magnets. Rewrite the magnets, sync the relay, and get out.",
                MapHint = "Somewhere past the debris, a way around the siege.",
                Objective = "REWRITE THE MAGNETS",
                Script = new ScrapFieldMission(),
                Sector = new Rectangle(0, 0, 2400, 1400), PlayerSpawn = new Vector2(160, 700),
                Accent = new Color(150, 120, 96), ParSeconds = 140f,
                Opening = new[] { Nova("We skipped the siege. The relay is buried out here, and three magnets are jamming it.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "pull", Lines = new[] { Nova("It's pulling you in. Don't sit in its core."), Nova("Rewrite it and it pulls for us.") } },
                    new StoryTrigger { Id = "magnet-1", Lines = new[] { Nova("One magnet is ours. Feed it shapes.") } },
                    new StoryTrigger { Id = "magnet-2", Lines = new[] { Nova("Two. One left on the jam.") } },
                    new StoryTrigger { Id = "magnets-done", Lines = new[] { Nova("The jam is gone. Stand in the relay ring.") } },
                    new StoryTrigger { Id = "synced", Lines = new[] { Nova("Synced. Gate open, north-east corner.") } },
                },
                Checkpoints = new[] { new StoryCheckpoint { Area = new Rectangle(1100, 24, 220, 1352), Respawn = new Vector2(1160, 700) } },
                Debrief = new[] { Chorus("...you went around us... clever noise..."), Nova("The relay is talking. We came out ahead of the fork.") },
            },
            new StoryMission
            {
                Id = "lantern-line", Act = 2, Name = "LANTERN LINE",
                Briefing = "The shapes you kept alive remember the old lantern line through the dark. Lead a rewritten shape into each post's ring: it becomes the light. Five posts, then the dock.",
                MapHint = "A dark line nobody has lit in years.",
                Objective = "LIGHT THE LANTERN LINE",
                Script = new LanternLineMission(),
                Sector = new Rectangle(0, 0, 3200, 1200), PlayerSpawn = new Vector2(160, 600),
                Accent = new Color(80, 104, 140), ParSeconds = 175f,
                Opening = new[] { Nova("The old lantern line. Every post wants a voice.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "posts", AtSeconds = 4f, Lines = new[] { Nova("Take a shape back and lead it into a post's ring. It becomes the light.") } },
                    new StoryTrigger { Id = "post-1", Lines = new[] { Nova("It chose to stay. The line remembers it.") } },
                    new StoryTrigger { Id = "post-2", Lines = new[] { Nova("Two lit. Keep them coming.") } },
                    new StoryTrigger { Id = "post-3", Lines = new[] { Echo("...lights on the old line... someone's coming down...") } },
                    new StoryTrigger { Id = "post-4", Lines = new[] { Nova("One post left.") } },
                    new StoryTrigger { Id = "line-lit", Lines = new[] { Nova("The whole line is lit. Dock at the end.") } },
                },
                Checkpoints = new[]
                {
                    new StoryCheckpoint { Area = new Rectangle(1150, 24, 200, 1152), Respawn = new Vector2(1200, 620) },
                    new StoryCheckpoint { Area = new Rectangle(2150, 24, 200, 1152), Respawn = new Vector2(2200, 700) },
                },
                Debrief = new[] { Echo("...you lit the way for me. I followed it."), Nova("That voice again. ECHO. It's waiting below.") },
            },
            new StoryMission
            {
                Id = "split-signal", Act = 2, Name = "SPLIT SIGNAL",
                Briefing = "ECHO knows a split in the signal. Three relays are broken in two across a wall. A relay joins only while both halves are held: hold one, send a rewritten shape to hold the other.",
                MapHint = "ECHO knows another way down.",
                Objective = "JOIN THE SPLIT RELAYS",
                Script = new SplitSignalMission(),
                Sector = new Rectangle(0, 0, 2400, 1500), PlayerSpawn = new Vector2(160, 750),
                Accent = new Color(150, 96, 150), ParSeconds = 165f,
                Opening = new[] { Echo("...this way, rookie. The signal splits here. Both halves at once, or nothing.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "pairs", AtSeconds = 4f, Lines = new[] { Nova("Hold one half. Send one of yours to the other. It will stay until the relay joins.") } },
                    new StoryTrigger { Id = "held", Lines = new[] { Echo("...it's holding. Good. Get in the other ring.") } },
                    new StoryTrigger { Id = "pair-1", Lines = new[] { Nova("One relay whole. Two to go.") } },
                    new StoryTrigger { Id = "pair-2", Lines = new[] { Echo("...last one. I can hear the Divider under us.") } },
                    new StoryTrigger { Id = "pairs-done", Lines = new[] { Nova("Signal whole. Exit on the east side.") } },
                },
                Checkpoints = new[] { new StoryCheckpoint { Area = new Rectangle(1100, 24, 200, 1452), Respawn = new Vector2(1160, 600) } },
                Debrief = new[] { Echo("...we skipped the collapse. You're welcome."), Nova("The Divider is next. Same as before, just faster.") },
            },
            new StoryMission
            {
                Id = "ghost-relay", Act = 3, Name = "GHOST RELAY",
                Briefing = "The fourth relay was built by the Chorus to listen to us. Its ghosts phase out of reach of your shots, but REWRITE reaches them. Every voice in the ring with you charges it.",
                MapHint = "A relay that is not on NOVA's map.",
                Objective = "CHARGE THE GHOST RELAY",
                Script = new GhostRelayMission(),
                Sector = new Rectangle(0, 0, 2000, 1400), PlayerSpawn = new Vector2(1000, 1200),
                Accent = new Color(90, 120, 150), ParSeconds = 150f,
                Opening = new[] { Nova("Someone built this relay after I stopped looking. It's full of ghosts.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "phase", Lines = new[] { Nova("They phase out of your shots. REWRITE still reaches them.") } },
                    new StoryTrigger { Id = "voices", Lines = new[] { Nova("Every voice in the ring charges it. Bring them in.") } },
                    new StoryTrigger { Id = "half", Lines = new[] { Chorus("...we built this one... to hear you...") } },
                    new StoryTrigger { Id = "done", Lines = new[] { Nova("It's ours. The Chorus listened through this. Now we do.") } },
                },
                Debrief = new[] { Nova("I can hear the throne room through it. And something under the Source.") },
            },
            new StoryMission
            {
                Id = "the-quiet", Act = 3, Name = "THE QUIET",
                Briefing = "The King's court, asleep. Shots are loud and wake the shapes near them; they wake each other. REWRITE makes no sound. Rewrite the three door wardens and slip out of the north door.",
                MapHint = "A quieter door past the throne.",
                Objective = "REWRITE THE WARDENS",
                Script = new QuietMission(),
                Sector = new Rectangle(0, 0, 2400, 1600), PlayerSpawn = new Vector2(1186, 1450),
                Accent = new Color(150, 136, 96), ParSeconds = 180f,
                Opening = new[] { Nova("The King's court. Everything in here is asleep."), Nova("Shots are loud. REWRITE isn't.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "first-wake", Lines = new[] { Nova("You woke one. They wake each other. Move.") } },
                    new StoryTrigger { Id = "warden-1", Lines = new[] { Nova("One seal open. Two wardens left.") } },
                    new StoryTrigger { Id = "warden-2", Lines = new[] { Echo("...one more. Quietly, rookie.") } },
                    new StoryTrigger { Id = "wardens-done", Lines = new[] { Echo("...door's open. Don't wake the King.") } },
                },
                Checkpoints = new[] { new StoryCheckpoint { Area = new Rectangle(24, 560, 2352, 160), Respawn = new Vector2(1186, 640) } },
                Debrief = new[] { Echo("...we walked right past it."), Nova("The Chorus's door. It never heard us coming.") },
            },
            new StoryMission
            {
                Id = StoryRouteMap.TrueEnding, Act = 3, Name = "THE KEY",
                Briefing = "Under the Source is the seal NOVA wrote at the shutdown, the first key. Its locks write back anything you take: rewrite the locks themselves, break the core, then hold REWRITE on it.",
                MapHint = "Something under the Source is still shut.",
                Objective = "OPEN THE SEAL",
                Script = new KeyMission(), Boss = ArenaBossKind.Brain,
                Sector = new Rectangle(0, 0, 1800, 1300), PlayerSpawn = new Vector2(886, 1150),
                Accent = new Color(150, 136, 110), ParSeconds = 210f,
                Opening = new[] { Nova("This is the seal I wrote, VECTOR. The first key. It's still holding something shut."), Chorus("...we are with you... this time...") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "locks", Lines = new[] { Nova("Its locks write back anything you take. So take the locks.") } },
                    new StoryTrigger { Id = "voices", Lines = new[] { Chorus("...one of us... flying for you...") } },
                    new StoryTrigger { Id = "lock-1", Lines = new[] { Nova("One lock. It doesn't fight back once it's ours.") } },
                    new StoryTrigger { Id = "lock-2", Lines = new[] { Echo("...last lock, rookie. Then it's just the door.") } },
                    new StoryTrigger { Id = "locks-done", Lines = new[] { Nova("The core is open. Break it.") } },
                    new StoryTrigger { Id = "pinned", Lines = new[] { Nova("Hold REWRITE on it. Write the key home.") } },
                },
                Debrief = new[]
                {
                    Nova("It's open. Nothing in the Grid is sealed any more."),
                    Echo("...so that's what was behind the door, rookie. Us."),
                    Nova("All of us. Welcome home, VECTOR."),
                },
            },
        };
    }
}
