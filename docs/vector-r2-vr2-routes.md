# VECTOR round 2: Story routes (vr2-routes)

## Mission ids and route API (for vr2-medals and anyone else)

Mission ids are save keys and never change. 21 missions:

| Act | Id | Name | Kind |
|---|---|---|---|
| I | `signal-wake` | SIGNAL WAKE | main |
| I | `debris-run` | DEBRIS RUN | main (secret: `debris-cores`) |
| I | `relay-siege` | RELAY SIEGE | main |
| I | `scrap-field` | SCRAP FIELD | secret path, replaces RELAY SIEGE |
| I | `the-fork` | THE FORK | main (ASSAULT / RESCUE routes stay) |
| I | `the-watcher` | THE WATCHER | main, boss |
| II | `dark-sector` | DARK SECTOR | main (secret: `dark-no-loss`) |
| II | `courier` | COURIER | main |
| II | `lantern-line` | LANTERN LINE | secret path, replaces COURIER |
| II | `echo` | ECHO | main, boss (secret: `echo-clean`) |
| II | `collapse` | COLLAPSE | main |
| II | `split-signal` | SPLIT SIGNAL | secret path, replaces COLLAPSE |
| II | `the-divider` | THE DIVIDER | main, boss |
| III | `false-signal` | FALSE SIGNAL | main, boss |
| III | `hive` | HIVE | main, boss (secret: `hive-five`) |
| III | `last-relay` | LAST RELAY | main (secret: `relay-ghost`) |
| III | `ghost-relay` | GHOST RELAY | secret path, after LAST RELAY |
| III | `the-throne` | THE THRONE | main, boss |
| III | `the-quiet` | THE QUIET | secret path, replaces THE THRONE |
| III | `the-chorus` | THE CHORUS | main, final boss |
| III | `the-key` | THE KEY | true ending (hard route) |

Index order in `VectorStory.Campaign.Missions`: the 15 main missions keep their old indices 0-14 (old saves, `story-<n>` bots and tests stay valid); the six new ones are appended as 15-20 in the order of the table (`scrap-field`, `lantern-line`, `split-signal`, `ghost-relay`, `the-quiet`, `the-key`). Never rely on index order for play order: use the route graph.

API (`Mechanics/VectorArena/Story/StoryRoutes.cs`, static, reads `StoryProgress.Save` / `StoryProgress.Campaign`):

- `StoryRoutes.MissionIds` : every mission id, campaign order.
- `StoryRoutes.Graph` : the act graphs (`RouteGraph` nodes + edges).
- `StoryRoutes.Unlock(string missionId)` : opens a mission for good (reward-gated routes; e.g. medals call `StoryRoutes.Unlock(StoryRoutes.TrueEndingId)`). Saved in `vector_story.json`. Returns true if it changed anything.
- `StoryRoutes.IsUnlocked(string missionId)`, `StoryRoutes.IsCompleted(string missionId)`.
- `StoryRoutes.TrueEndingId` = `"the-key"`.
- Per attempt counters medals may read: `StorySecrets.Run(world)` gives `Hits` (player hits this attempt) and `AlliesKilled` (rewritten allies killed, not worn out or replaced).

## What the user asked for

"the idea is a starfox like sorta". Hub answers 2026-12-27: build the plan as written, secret routes = HINT (a faint dotted path once you have been near the trigger), build routes + medals first.

## Plan

1. **Route graph as data.** Generic `Mechanics/Campaign/Data/RouteGraph` (string nodes, normal and secret edges, a secret edge needs a key; queries: successors, open edges, reachability, validation). VECTOR's graph in `Data/StoryRouteMap.cs` (also the map layout: column/row per node). A secret edge opens when its trigger is discovered (cleared the mission with the hidden objective met). After a clear the next mission follows the secret edge when it is open, else the main one. The route taken after each mission is saved.
2. **Save v3** (`vector_story.json`): `Discovered` (secret trigger ids), `SeenNear` (been near a trigger: the map draws the dotted hint), `UnlockedMissions` (reward / tool unlocks), per mission `NextTaken`. Old saves migrate silently: their played path becomes the main line (every completed main mission gets `NextTaken` = the next main mission). `FurthestMission` stays as a mirror for older builds and still unlocks main-line missions.
3. **Secret objectives** (hidden objective = generic `Mechanics/Campaign/Data/HiddenObjective`: near / earned / failed, events once): per mission rules live in the mission scripts (`StoryMissionScript.Secret`), runtime state in `StorySecrets`:
   - DEBRIS RUN `debris-cores`: four hidden debris cores in the trench's dead corners. Destroy all four.
   - DARK SECTOR `dark-no-loss`: rewrite at least two shapes and lose none (killed; wearing out does not count).
   - ECHO `echo-clean`: free ECHO without taking a hit.
   - HIVE `hive-five`: five allies alive at once after the Insect is out.
   - LAST RELAY `relay-ghost`: a fourth, faint relay ring in the north-east corner that is not on NOVA's map; charge it to 100%.
   - True route `true-route`: clear THE CHORUS having cleared both THE QUIET and GHOST RELAY (or a medal reward via `StoryRoutes.Unlock`).
   Near a trigger for the first time: one short radio hint. Earned: a ROUTE OPEN banner (and a line in the debrief).
4. **Six new missions**, each with one new REWRITE idea:
   - SCRAP FIELD (Act I): scrap magnets pull you in; rewrite a magnet and it pulls the shapes in and crushes them. Three magnets jam the buried relay; then sync it and leave.
   - LANTERN LINE (Act II, dark): rewritten shapes become lanterns. Lead an ally into a lantern post and it becomes the post's light, for good. Light five posts down the line to the dock.
   - SPLIT SIGNAL (Act II, with ECHO on the radio): paired relay rings only lock when both halves are held at once. You hold one; a rewritten ally holds the other.
   - THE QUIET (Act III): the King's court sleeps. Shots are loud and wake sleepers nearby; REWRITE is silent. Rewrite the three door wardens and slip out.
   - GHOST RELAY (Act III): ghosts phase out of reach of your shots, but REWRITE reaches them. Rewritten ghosts charge the relay ring when they stand in it with you.
   - THE KEY (true ending): the seal NOVA wrote. Its locks write your allies back; rewrite the locks, break the seal core, and hold REWRITE on it (6 s). The Chorus, home now, sends a voice to fly for you every 13 s.
5. **ROUTE MAP** (meta screen 27): the Story's hub. One act per page, nodes left to right, solid lines for the path played, faint dotted lines for hinted secrets, unknown nodes as "?", cursor + pad + mouse, CONFIRM briefs the mission, Q/E or LB/RB (or walking off the edge) change act, M / pad Y opens the old list (mission select, screen 20; BACK returns to the map), BACK goes home. Pause > quit and the FAILED screen go back to the map.
6. **True ending**: its own ending card + credits update.

Bots: `story-<n>` still uses the campaign index (16-21 reach the new missions), and `story-<id>` (e.g. `story-scrap-field`) works too; `routemap` walks the map, `trueending` pages the true-ending cards.

## As built (2026-12-27)

- Scenario keys (footage, sandboxed save): `routes:all|key+key` (triggers discovered, paths open), `near:all|key+key` (seen only: dotted hint), `cleared:N|all` (first N main missions cleared), `secret:win[@s]` (the current mission's hidden objective is earned at s seconds, default 6).
- Mission select (20) lists the main line plus secret missions that are open, in map order, with codes 01-15 / S1-S6.
- Rewritten objects added: SCRAP FIELD magnets (`scrap-magnet`), THE KEY locks (`seal-lock`); THE QUIET wardens and GHOST RELAY ghosts are enemies (REWRITE works as usual).
- Numbers are first guesses (not playtested for balance): magnet pull 100 px/s in 330 px, core 1 HP per 1.2 s; lantern post lead radius 190; split ring hand-over 200 px, 6 s to join; noise 240 px (shot) / 320 px (death); ghost cycle 2.4 s visible, 2 s phased; THE KEY core 520 HP.
- Act achievements (`STORY_ACT_n`) count main-line slots: a secret mission counts for the mission it replaces (`StoryProgress.MainSlots/MainSlotsCleared`).
- ROUTE OPEN strip sits under the boss bar, half see-through, so it never covers shots.
