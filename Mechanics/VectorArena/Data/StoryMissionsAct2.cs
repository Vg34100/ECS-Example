using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using Microsoft.Xna.Framework;
using static ECS_Base.Mechanics.VectorArena.Data.StoryLine;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Act II // THE DEEP GRID (missions 06-10), lines from docs/story-bible.md. Registered in <see cref="VectorStory"/>.
    /// Mission ids are save keys: never rename one that shipped. Par times are first guesses (not playtested for balance).
    /// Harder than Act I through enemy mixes (Chargers + Bombers in the dark, flanking Sprayers, Tanks + Turrets on a
    /// collapsing floor), not through raw HP.
    /// </summary>
    public static class VectorStoryAct2
    {
        public static readonly StoryAct Act = new StoryAct
        {
            Number = 2, Title = "ACT II // THE DEEP GRID", IntroLine = "Below the relays, nothing has been lit in years.",
            CompleteTitle = "ACT II COMPLETE // THE DEEP GRID IS OPEN", CompleteLine = "The way down is open. The Chorus heard you take it.",
        };

        public static readonly StoryMission[] Missions =
        {
            new StoryMission
            {
                Id = "dark-sector", Act = 2, Name = "DARK SECTOR",
                Briefing = "No light below the relays. Wake four beacons by standing in their rings; each one lights its area for good. Then find the exit.",
                Objective = "LIGHT THE BEACONS",
                Script = new DarkSectorMission(),
                Sector = new Rectangle(0, 0, 2600, 1600), PlayerSpawn = new Vector2(160, 800),
                Accent = new Color(70, 96, 150), ParSeconds = 150f,
                RewardWeapons = new[] { ArenaLoadoutWeapon.Ricochet },
                Opening = new[] { Nova("No light down here. Every beacon you wake gives you eyes.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "beacon-1", Lines = new[] { Nova("Beacon lit. It stays lit. Three to go.") } },
                    new StoryTrigger { Id = "beacon-2", Lines = new[] { Nova("Halfway. Something keeps following your light.") } },
                    new StoryTrigger { Id = "beacon-3", Lines = new[] { Nova("Three lit. One more.") } },
                    new StoryTrigger { Id = "beacons-done", Lines = new[] { Nova("All four awake. The exit is open on the east wall.") } },
                    new StoryTrigger { Id = "bombers", AtSeconds = 20f, Lines = new[] { Nova("Bombers glow before they burst. In the dark, that glow is your warning.") } },
                },
                Checkpoints = new[]
                {
                    new StoryCheckpoint { Area = new Rectangle(868, 24, 300, 1552), Respawn = new Vector2(940, 770) },
                    new StoryCheckpoint { Area = new Rectangle(1648, 24, 300, 1552), Respawn = new Vector2(1720, 630) },
                },
                Debrief = new[]
                {
                    Echo("...light... someone's flying down there..."),
                    Nova("That's a unit ID I haven't seen since the shutdown."),
                },
            },
            new StoryMission
            {
                Id = "courier", Act = 2, Name = "COURIER",
                Briefing = "A data courier carries the old Grid maps. It only moves while you stay close, and stops when anything touches it. Get it to the dock.",
                Objective = "ESCORT THE COURIER",
                Script = new CourierMission(),
                Sector = new Rectangle(0, 0, 3400, 1400), PlayerSpawn = new Vector2(200, 800),
                Accent = new Color(70, 150, 160), ParSeconds = 165f,
                RewardAbilities = new[] { ArenaLoadoutAbility.Blink },
                Opening = new[] { Nova("This courier carries the old Grid maps. Keep it close; it won't move without you.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "flanks", AtSeconds = 12f, Lines = new[] { Nova("Shooters on the flanks. The drones go for the courier, not you.") } },
                    new StoryTrigger { Id = "courier-half", Lines = new[] { Nova("The maps are decoding. There's a unit signature in them: ECHO.") } },
                    new StoryTrigger { Id = "courier-damaged", Lines = new[] { Nova("The courier is breaking up. Keep them off it.") } },
                },
                Checkpoints = new[]
                {
                    new StoryCheckpoint { Area = new Rectangle(1150, 24, 200, 1352), Respawn = new Vector2(1200, 470) },
                    new StoryCheckpoint { Area = new Rectangle(2150, 24, 200, 1352), Respawn = new Vector2(2200, 940) },
                },
                Debrief = new[] { Nova("ECHO was the first VECTOR. I thought it was lost in the shutdown.") },
            },
            new StoryMission
            {
                Id = "echo", Act = 2, Name = "ECHO",
                Briefing = "A VECTOR unit is waiting in a pillared vault: ECHO, flying your own weapons. Watch for the glow before each shot, then move.",
                Objective = "DUEL ECHO",
                Script = new EchoMission(), Boss = ArenaBossKind.Brain,
                Sector = new Rectangle(0, 0, 1800, 1200), PlayerSpawn = new Vector2(886, 980),
                Accent = new Color(170, 80, 160), ParSeconds = 120f,
                RewardWeapons = new[] { ArenaLoadoutWeapon.Pulse },
                Opening = new[] { Echo("...still flying, rookie? Let's see what NOVA built this time.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "tells", AtSeconds = 6f, Lines = new[] { Nova("It telegraphs like you do: a glow before it fires. Move on the glow.") } },
                    new StoryTrigger { Id = "boss-50", Lines = new[] { Echo("...they're in my head... don't hold back...") } },
                },
                Debrief = new[]
                {
                    Echo("...the Chorus isn't a virus... it's what NOVA locked away... ask her..."),
                    Nova("...VECTOR. I will explain. Not now."),
                },
            },
            new StoryMission
            {
                Id = "collapse", Act = 2, Name = "COLLAPSE",
                Briefing = "The sector is tearing apart from the edges in. Flashing sections are about to fall. Push to the core and destroy the three anchors, in order.",
                Objective = "DESTROY THE ANCHORS",
                Script = new CollapseMission(),
                Sector = new Rectangle(0, 0, 2160, 1440), PlayerSpawn = new Vector2(360, 1170),
                Accent = new Color(180, 110, 70), ParSeconds = 150f,
                RewardAbilities = new[] { ArenaLoadoutAbility.Overdrive },
                Opening = new[] { Nova("The sector is tearing itself apart. Get to the core before it goes.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "collapse-warning", Lines = new[] { Nova("The edges are going. Stay off the flashing sections.") } },
                    new StoryTrigger { Id = "edges", Lines = new[] { Chorus("you broke the seal a little. we can feel the edges now.") } },
                    new StoryTrigger { Id = "anchor-1", Lines = new[] { Nova("Anchor down. The next one is exposed.") } },
                    new StoryTrigger { Id = "anchor-2", Lines = new[] { Nova("One anchor left. It's in the core.") } },
                    new StoryTrigger { Id = "fell", Lines = new[] { Nova("You dropped. I pulled you back onto solid floor.") } },
                },
                Debrief = new[]
                {
                    Nova("I sealed them in, VECTOR. Long ago. I shut the Grid down to do it."),
                    Nova("ECHO stayed behind to hold the door."),
                },
            },
            new StoryMission
            {
                Id = "the-divider", Act = 2, Name = "THE DIVIDER",
                Briefing = "The Divider guards the trench down. It splits when hit: use the side alcoves to let it pass, open the gates, and destroy every piece.",
                Objective = "DESTROY THE DIVIDER",
                Script = new DividerMission(), Boss = ArenaBossKind.Worm,
                Sector = new Rectangle(0, 0, 4400, 720), PlayerSpawn = new Vector2(760, 346),
                Accent = new Color(96, 110, 150), ParSeconds = 180f,
                RewardWeapons = new[] { ArenaLoadoutWeapon.Lance },
                Opening = new[] { Nova("The Divider guards the way down. It splits; don't let the pieces surround you.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "alcoves", AtSeconds = 9f, Lines = new[] { Nova("Alcoves in the walls. Duck in and let it pass.") } },
                    new StoryTrigger { Id = "gate-1-open", Lines = new[] { Nova("Gate open. It will follow you through.") } },
                    new StoryTrigger { Id = "boss-50", Lines = new[] { Nova("Half of it is gone. Keep the pieces in front of you.") } },
                    new StoryTrigger { Id = "gate-2-open", Lines = new[] { Nova("Last gate down.") } },
                    new StoryTrigger { Id = "divider-down", Lines = new[] { Nova("It's down. The way down is at the end of the trench.") } },
                },
                Checkpoints = new[]
                {
                    new StoryCheckpoint { Area = new Rectangle(1640, 110, 160, 500), Respawn = new Vector2(1700, 346) },
                    new StoryCheckpoint { Area = new Rectangle(3040, 110, 160, 500), Respawn = new Vector2(3100, 346) },
                },
                Debrief = new[]
                {
                    Chorus("you took our body. we will take your voice."),
                    Nova("...I'm still here. Keep moving."),
                },
            },
        };
    }
}
