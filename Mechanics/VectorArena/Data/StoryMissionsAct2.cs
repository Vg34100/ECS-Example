using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using Microsoft.Xna.Framework;
using static ECS_Base.Mechanics.VectorArena.Data.StoryLine;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Act II // THE DEEP GRID (missions 06-10), lines from docs/story-bible.md as revised around REWRITE
    /// (docs/story-bible-rewrite.md, approved 2026-12-12: the Grid itself is rewritten, ships are units you take back).
    /// Registered in <see cref="VectorStory"/>.
    /// Mission ids are save keys: never rename one that shipped. Par times are first guesses (not playtested for balance).
    /// Harder than Act I through enemy mixes (Chargers + Bombers in the dark, flanking Sprayers, Tanks + Turrets on a
    /// collapsing floor), not through raw HP.
    /// </summary>
    public static class VectorStoryAct2
    {
        public static readonly StoryAct Act = new StoryAct
        {
            Number = 2, Title = "THE DEEP GRID", IntroLine = "Below the relays, nothing has been lit in years.",
            CompleteTitle = "THE DEEP GRID IS OPEN", CompleteLine = "The way down is open. The Chorus heard you take it.",
        };

        public static readonly StoryMission[] Missions =
        {
            new StoryMission
            {
                Id = "dark-sector", Act = 2, Name = "DARK SECTOR",
                Briefing = "No light below the relays. Wake four beacons by standing in their rings; each one lights its area for good. Then find the exit.",
                Objective = "LIGHT THE BEACONS",
                Script = new DarkSectorMission(),
                Secret = new StorySecret
                {
                    Id = StoryRouteMap.DarkNoLoss, Opens = "lantern-line", Label = "LOSE NONE",
                    Hint = new[] { Nova("Keep them alive down here. Rewrite two and lose none of them, and they can light another way through.") },
                    Open = new[] { Nova("Not one lost. They know the old lantern line. We go that way.") },
                },
                Sector = new Rectangle(0, 0, 2600, 1600), PlayerSpawn = new Vector2(160, 800),
                Accent = new Color(70, 96, 150), ParSeconds = 150f,
                RewardWeapons = new[] { ArenaLoadoutWeapon.Ricochet },
                Opening = new[] { Nova("No light down here. Every beacon you wake gives you eyes.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "beacon-1", Lines = new[] { Nova("Beacon lit. It stays lit. Three to go.") } },
                    new StoryTrigger { Id = "beacon-2", Lines = new[] { Nova("Halfway. Something keeps following your light.") } },
                    new StoryTrigger { Id = "beacon-3", Lines = new[] { Nova("Three lit. Something small is hiding by this one.") } },
                    new StoryTrigger { Id = "beacons-done", Lines = new[] { Nova("All four awake. The exit is open on the east wall.") } },
                    new StoryTrigger { Id = "bombers", AtSeconds = 20f, Lines = new[] { Nova("Bombers glow before they burst. In the dark, that glow is your warning.") } },
                    // REWRITE in the dark: anything you take back carries light (the one new idea, one line).
                    new StoryTrigger { Id = "rewrite-light", Lines = new[] { Nova("Anything you take back shines. Use them.") } },
                    new StoryTrigger { Id = "needle", Lines = new[] { Nova("A NEEDLE scout. Fast, thin, hates being hit. It's yours now.") } },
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
                Briefing = "The courier is a Tank you took back, carrying the old Grid maps. It trusts only you: it moves while you stay close and stops when anything touches it. Get it to the dock.",
                Objective = "ESCORT THE COURIER",
                Script = new CourierMission(),
                Sector = new Rectangle(0, 0, 3400, 1400), PlayerSpawn = new Vector2(200, 800),
                Accent = new Color(70, 150, 160), ParSeconds = 165f,
                RewardAbilities = new[] { ArenaLoadoutAbility.Blink },
                Opening = new[] { Nova("This courier is a Tank I took back. It trusts you; it only moves near you.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "flanks", AtSeconds = 12f, Lines = new[] { Nova("Shooters on the flanks. The drones go for the courier, not you.") } },
                    new StoryTrigger { Id = "courier-half", Lines = new[] { Nova("The maps mention ECHO. And a key I wrote, a long time ago.") } },
                    new StoryTrigger { Id = "courier-damaged", Lines = new[] { Nova("The courier is breaking up. Keep them off it.") } },
                    new StoryTrigger { Id = "courier-critical", Lines = new[] { Nova("The courier can't take much more!") } },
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
                Briefing = "A VECTOR unit is waiting in a pillared vault: ECHO, flying your own weapons. Break its hull, then hold REWRITE on it to set it free.",
                Objective = "FREE ECHO",
                Script = new EchoMission(), Boss = ArenaBossKind.Brain,
                Secret = new StorySecret
                {
                    Id = StoryRouteMap.EchoClean, Opens = "split-signal", Label = "UNTOUCHED",
                    Hint = new[] { Echo("...land one on me, rookie, and I'll talk. Don't let me land one on you.") },
                    Open = new[] { Echo("...not a scratch. Okay. I know a split in the signal. Follow me.") },
                },
                Sector = new Rectangle(0, 0, 1800, 1200), PlayerSpawn = new Vector2(886, 980),
                Accent = new Color(170, 80, 160), ParSeconds = 120f,
                RewardWeapons = new[] { ArenaLoadoutWeapon.Pulse },
                Opening = new[] { Echo("...still flying, rookie? Let's see what NOVA built this time.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "tells", AtSeconds = 6f, Lines = new[] { Nova("It telegraphs like you do: a glow before it fires. Move on the glow.") } },
                    new StoryTrigger { Id = "boss-50", Lines = new[] { Echo("...you write the way they do, rookie... do it fast...") } },
                    // The boss rewrite finish: damage pins ECHO at zero; one NOVA line teaches the hold.
                    new StoryTrigger { Id = "pinned", Lines = new[] { Nova("It's pinned. Hold REWRITE on ECHO, and don't let go.") } },
                },
                Debrief = new[]
                {
                    Echo("...clean signal. Feels weird. Thanks."),
                    Nova("...ECHO. I'm sorry."),
                },
            },
            new StoryMission
            {
                Id = "collapse", Act = 2, Name = "COLLAPSE",
                Briefing = "The sector is tearing apart from the edges in. Flashing sections are about to fall. Rewrite the three anchors in order; the floor holds around each one you take.",
                Objective = "REWRITE THE ANCHORS",
                Script = new CollapseMission(),
                Sector = new Rectangle(0, 0, 2160, 1440), PlayerSpawn = new Vector2(360, 1170),
                Accent = new Color(180, 110, 70), ParSeconds = 150f,
                RewardAbilities = new[] { ArenaLoadoutAbility.Overdrive },
                Opening = new[] { Nova("The sector is tearing apart. Rewrite the anchors; the floor holds where they do.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "collapse-warning", Lines = new[] { Nova("The edges are going. Stay off the flashing sections.") } },
                    new StoryTrigger { Id = "edges", Lines = new[] { Chorus("you broke the seal a little. we can feel the edges now.") } },
                    new StoryTrigger { Id = "anchor-1", Lines = new[] { Nova("Anchor taken. The floor around it holds. Next one.") } },
                    new StoryTrigger { Id = "anchor-2", Lines = new[] { Nova("The last anchor is in the core. It's a unit. Bring it home.") } },
                    new StoryTrigger { Id = "fell", Lines = new[] { Nova("You dropped. I pulled you back onto solid floor.") } },
                },
                Debrief = new[]
                {
                    Nova("I sealed them in, VECTOR. I used this key to do it. It went wrong."),
                },
            },
            new StoryMission
            {
                Id = "the-divider", Act = 2, Name = "THE DIVIDER",
                Briefing = "The Divider guards the trench down. It splits when hit: use the alcoves, open the gates, and break it. Once it splits, rewrite a half; the lasers too.",
                Objective = "DESTROY THE DIVIDER",
                Script = new DividerMission(), Boss = ArenaBossKind.Worm,
                Sector = new Rectangle(0, 0, 4400, 720), PlayerSpawn = new Vector2(760, 346),
                Accent = new Color(96, 110, 150), ParSeconds = 180f,
                RewardWeapons = new[] { ArenaLoadoutWeapon.Lance },
                Opening = new[] { Nova("The Divider guards the way down. It splits; don't let the pieces surround you.") },
                Triggers = new[]
                {
                    new StoryTrigger { Id = "alcoves", AtSeconds = 9f, Lines = new[] { Nova("Alcoves in the walls. Duck in and let it pass.") } },
                    new StoryTrigger { Id = "pieces", Lines = new[] { Nova("It split. Rewrite the smaller half and turn it on the rest.") } },
                    new StoryTrigger { Id = "lasers", Lines = new[] { Nova("Rewrite a laser's emitter and it burns the Divider, not you.") } },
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
