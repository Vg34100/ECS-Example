# HIKE round 1 plan: HIGHPINE (working title)

A cozy open-world adventure platformer on one small island mountain. Original hero (Moss, a young marmot with a
red scarf), original NPCs, original world. Programmer art only (flat shapes, one palette).

## Core loop
Explore the connected island -> meet NPCs and take small errands -> errands, the shop and hidden spots give
movement gear and SUNSEEDS (stamina) -> new gear opens old paths (metroidvania gates) -> rest at campfires
(save, refill, respawn point) -> the map fills in as you go -> climb the summit -> ending + credits, then keep
playing. No fail state: water you cannot swim in, brambles and pits put you back on the last safe ground.

## Pillars taken from the references (structure only)
- Small dense open mountain, summit visible from the first second (title camera and a skyline peak), 1-2 h of
  errands and minigames, stamina upgrades hidden around, no fail state (cozy island-hike genre).
- One connected world, a map screen you fill in as you explore with your position and pins, campfires that save,
  heal and set respawn, movement abilities that open old paths, light combat for critters that block paths, no
  bosses (metroidvania structure the user picked).

## Scope this round
- World: one seamless map, 100 x 56 tiles of 32 px (5 x 5 screens at zoom 2). Text map in
  `Mechanics/Hike/Data/HikeWorldMap.cs` (one char = one tile, legend in `HikeLegend`): readable, diffable,
  editable without a tool, and it is also the map screen and the room grid. LDtk was not chosen: the island is
  one level, the editor round trip adds a dependency for no gain, and slopes are easier as characters.
  Tiles include 45 degree and gentle slopes and rounded corners, so the mountain has organic shapes; the tile map
  is rasterized into a 1 px solid grid and the player moves with the shared `PixelTerrain/PixelMover`.
- Gear gates: CLIMB (claws, shop), GLIDE (cape, tailor errand; updrafts lift you), SWIM (goggles, fishing),
  POUND (stone boots, miner delivery; breaks cracked floors), DASH (gust charm, root hollow; breaks cracked walls).
  SUNSEEDS: start with 2 stamina segments, 6 more hidden or earned; the summit face needs 4.
- 8 NPCs with errands (deliver, fetch, find, race, fishing), coins + one shop, 4 critter types bonked with a
  short swipe or a stomp, 5 campfires, map screen with pins and campfire travel, summit ending + credits.
- Shell: title (new game / continue / settings / quit), pause (resume / map / settings / quit to title),
  settings (volumes, controls with rebinding, fullscreen), saves via SafeSaveFile in %LOCALAPPDATA%\Highpine
  (in-memory store in tests), procedural music + sound effects (silent in autoplay/tests), HUD, a first-minutes
  tutorial, keyboard and controller with prompts following the last device.
- Footage bot with scenario keys for each beat, a 60-90 s trailer and raw clips.

## Shared mechanics reused
Input (InputBindingMap, InputDevices, InputDeviceTracker), SaveLoad (SafeSaveFile, SaveLocation), IGameIdentity,
PixelTerrain (PixelMover, PixelHitbox), Stats/StaminaComponent, Dialogue/DialogueComponent (data), Tutorial
(TutorialSequenceSystem), Audio (ProceduralMusicPlayer + MusicTrack data, AudioOutput.Silent), Core/HitStop,
Core/WorldRandom, Rendering (RenderResolution, WhitePixel), UI/UIFonts, Playtest (BotInput, BotKeyPresses).

## New generic mechanics (no game references)
- `Mechanics/PixelPlatformer/`: side-view character motor on a pixel grid (run, coyote/buffered variable jump,
  one-way platforms, glide + updraft, wall climb on stamina, air dash, ground pound, swim), intent component
  filled by any input layer, events out for feedback, safe-ground tracker, tile slope shapes, walker/flyer critter
  movement.
- `Mechanics/Exploration/`: discovery grid for a map screen (cells, visit radius, save as a bit string).
- `Mechanics/Audio/ToneSynth`: small one-shot tone/noise generator for game sound effects.

## Cleanup / known bugs
The old Hike test gym (static game state, raw keys, menu calling the config, spawn inside the hill, Up = jump)
is replaced by the new game. The shared movement systems it used stay for now (no other config uses them);
`GlidingSystem` no longer reads the keyboard (input comes through the component), which fixes the failing
"Hike gliding" test. Hike-only particle code leaves the shared Particles folder.

---

# Round 2 (2026-12-22)

The user watched the round-1 trailer. Notes: the art direction is the part they like least and would like a look
closer to the cozy island-hike genre, "probably via post processing" (later: no art attempt needed, the post
processing alone is enough); one shared side-scroller ECS for both side-view games; an image of the whole playable
map to judge sizing; a world built more like Hollow Knight (larger areas, more height, several mountains that look
like background until you get there, fully open).

## 1. One shared side-scroller
Moss moves onto `Mechanics/SideScroller` (PIP & MOTE's controller: run, coyote/buffer/variable jump, apex hang,
one-way platforms, wall slide/jump off by default for Moss). Highpine's extra moves become generic SideScroller
add-ons in new files, one component per move (owning the component = owning the move, so gear is just components):
`SideClimbComponent` (climb on stamina + vault over the top), `SideGlideComponent` (hold jump to glide; updrafts
lift a glider), `SideDashComponent` (one per airtime; reports the wall it hit), `SideSlamComponent` (slam down;
reports where it landed), `SideSwimComponent` (swim; water without it is reported as cold). State and events in
`SideMoveStateComponent`, extra intent in `SideMoveIntentComponent`, all run by `SideMovesSystem` (which falls back
to the plain `SideScrollerMotion.Step`, so any side-scroller can use it instead of `SideScrollerMotionSystem`).
Terrain that is not made of whole tiles (Highpine's slopes and rounded corners) plugs into `TileCollisionMap`
through a small pixel-layer hook (`IPixelCollisionLayer`); water/updraft/hazard come from an environment singleton.
Safe-ground tracking moves to SideScroller too. Critters use the SideScroller AI (patrol walker, hopper, sine flyer).
`Mechanics/PixelPlatformer` is deleted once nothing uses it.

## 2. Old code cleanup (user approved)
The old shared Movement/Interactive/Platformer pieces that no config (prototype, showcase, debug or archive) uses
any more are deleted in one commit; anything a live or archive config still needs stays, listed with the reason.

## 3. A bigger, taller, connected world (Hollow Knight structure, not content)
What the structure study takes from Hollow Knight: distinct regions with their own color, critters and music; a hub
near the start that every region loops back to; many vertical shafts; loops and one-way shortcuts (here: cracked
walls and floors you break from the far side) back to the hub; rest points at region borders; ability gates you
see long before you can pass them (a high ledge, cold water, a cracked wall right next to the trail); regions stacked
vertically, not only side by side.
- World: about 240 x 140 tiles of 32 px (12 x 12 screens, about 6x round 1). Three peaks: the west OLD WATCH, the
  SUMMIT in the middle, the east GALE RIDGE. The far background is drawn from the real peaks' silhouettes, so a
  peak you see in the distance is a place you can walk to.
- The map is generated by `python tools/highpine-world.py` (code primitives for the big masses, carved caves and
  shafts, auto slopes, markers by coordinate) with a coarse reachability solver that checks the gear chain and every
  collectible before it writes `HikeWorldMap.Rows.cs`.
- More errands (11 NPCs), more sunseeds and campfires, the race kept in and filmed.
- A world-map export (`ECS-Base.exe hike --export-map <dir>`): the whole playable map in one PNG (terrain, regions,
  campfires, gates, NPCs, collectibles) plus a copy with a one-screen rectangle for scale.

## 4. The look: post processing, no new art
A generic post-process stack in `Mechanics/Rendering` configured by data: the world is drawn into a low internal
resolution render target and scaled up with nearest sampling (chunky crisp pixels), then soft color grading
(multiply tint + lifted shadows), depth haze per parallax layer, a soft vignette, additive glows for campfires and
lanterns, and a time-of-day tint. SpriteBatch + render targets only (no shader), so it runs everywhere. Shapes stay
programmer shapes with a softer, warmer palette. The HUD stays sharp on top.

## 5. Round-1 rough spots
Stray text behind the shop title; NPCs hard to read at a distance (name tags + a soft outline/halo when near and a
marker when they have news); ending and feel checks.

## Round 2 status (2026-12-22, branch vector/side-hike2)
- Done: 1 (SideScroller + `SideMoves` add-ons, PixelPlatformer deleted), 2 (cleanup commit), 3 (270 x 140 tiles,
  20 regions, 11 NPCs, 10 sunseeds, 14 campfires, 5-segment summit chimney; generator checks reachability and
  softlocks per gear stage; map PNGs via `--export-map` or the `HikeMapExport` test with `HIKE_MAP_EXPORT=<dir>`),
  4 (`Mechanics/Rendering/PostProcess`, Highpine profiles in `Data/HikeLook`; scenario key `look:off`; altitude and
  region pick the look instead of a day clock: Highpine has no time of day, the ending uses the sunset profile),
  5 (menus hide world-anchored text, NPC halo + name tag within 260 px).

---

# Round 3 (2026-12-22, branch vector/side-hike3)

The user's notes on round 2: the island is still not big enough (compare with Hollow Knight's sizing) and not every
screen has enough to do. This round: "a very well designed 150" screens instead of going for 300 at once. Picks: SIZE
bigger, PIXELS 3 (kept), TIME a real day clock, LOOK = terrain surface detail and color variety (still programmer
shapes) so the cozy island-hike look lands.

## 1. Screen check (generator, first)
`tools/highpine-world.py` counts every screen (20 x 11.25 tiles = what the camera shows at zoom 2) that has a tile
reachable with full gear and classifies it: campfire, NPC, secret/collectible (not plain coins), movement challenge,
critter, landmark/lookout, coins only, or empty. Movement challenges and lookouts get explicit markers so they count
honestly: a CAIRN ('j') at the end of a course only counts if the solver needs several real moves (jumps, climbs,
glides, swims, not walking) to reach it from the course start; a LOOKOUT ('w') must be outdoors with open air in
front. The check prints counts and the empty list and exits 1 if any reachable screen is empty. The classes are
written into `HikeWorldMap.Screens`; the map export draws them as `highpine-screens.png` (one box per screen).
Round-2 baseline with this check: 81 reachable, 37 with something, 16 coins only, 28 empty.

## 2. ~150 well designed screens
The island grows east (a sea strait and a second island with its own peak, the one you see in the skyline from the
start) and down (a deep cave layer under the island), and the dark insides of the mountains get caves. Keeps the
Hollow Knight structure: regions with their own identity, vertical shafts, loops and shortcuts back to campfires,
gates you see before you can pass them, far peaks that become real places. Existing map coordinates stay where they
are (saves key pickups and broken walls by tile), new land is added to the east and below. More NPCs and errands
(trail cairns, lookouts, a lighthouse, fossils, deep lanterns), secrets (coin caches behind cracked rock), movement
challenges and lookouts. Every reachable screen passes the screen check; the gear-stage, softlock and region checks
still pass.

## 3. Day clock
A generic `Mechanics/DayCycle` already exists (GARDEN CREW): if it fits, Highpine uses it; else a small generic clock.
Dawn, day, dusk and a calm blue night drive the post-process profile (data in `HikeLook`, lerped by time of day) and
the sky, sun/moon and skyline tints. Length is data (`HikeTuning`). Resting at a campfire at dusk or night skips to
morning. No fail state, nothing changes rules at night. Time of day is saved.

## 4. Terrain surface detail
The chunk baker gets per-region ground palettes, grass/moss caps with ragged edges, strata bands, darker crevices
and inner corners, speckles and pebbles, edge highlights, foliage tufts, and a color shift with altitude. All
deterministic (hashed from the pixel position), baked once per chunk, numbers in `HikeLook`.

## 5. Rough spots
Map labels overlap (in-game map and the export), campfire glow too bright, hive cave too dark, coin/campfire spacing.

## Not touched
`Mechanics/SideScroller` move code (the PIP & MOTE agent unifies the two move frameworks this round).

## Round 3 result
- Screens: 156 reachable, 156 with something on them (fire 28, NPC 12, secret/collectible 52, challenge 12, critter 75,
  landmark/lookout 18; a screen can count for several kinds). Round 2 had 81 reachable, 28 empty.
- New areas: THE DEEP under the island (root cathedral, glowworm grotto, still water, fossil hall, warm vents, all
  joined by the old tunnel and ladders), the LANTERN ISLE across the strait (driftwood cove, gull cliffs, windy heath,
  lighthouse, tide caves, barrow caves), pockets in the old island (icefall, sunken grotto, wind caves). Loops: tide pool
  to barrow, hive vent to wind caves, sunken grotto to the root cathedral, icefall shortcut.
- New NPCs/errands: SORREL (top 6 cairns = ends of the movement challenges), ASTER (sit at 5 lookouts), LUMEN (3 lamp
  lenses, lights the lighthouse), ROOK (3 fossil pieces, 40 coins), GLIM (light 4 deep lanterns). Coin caches (+10).
- Day clock: generic `DayCycle/TimeOfDay*` (looping); HIGHPINE day = 16 min, grades dawn/day/dusk/night, sky colors,
  stars, sun and moon; rest at night sleeps till morning; saved.
- Terrain detail: `HikeTerrainPainter` (region rock blended across borders, cap, tufts, seams, crevices, rim light,
  pebbles, speckles, altitude tint). `detail:off` = round 2 look.
- Still open: cave shapes are boxy rectangles (no organic roughening yet); the vents chamber is big and empty-looking.

---

# Round 4 (2026-12-24, branch vector/side-hike4)

The user hand-played round 3. Main notes: progression is the biggest issue (one shop at the start, too many coins (500
at the end), too many stamina vessels, stamina only matters for climbing, claws are bought); easy softlocks (a pool
without claws); many screens are plain flat hallways or vertical shafts of floating platforms; some places only reachable
by gliding from the summit; hard sky/back-wall splits between regions; straight 1-tile walls; no quest log/inventory;
frogs bounce into walls; too few enemy and obstacle types; houses look ugly; resting skips the night and night has no
reason; fishing is three timed presses. No map growth this round: make the ~156 screens good.

## 1. Progression (abilities from quests and the world, shops with different jobs, stamina everywhere)
- CLIMBING CLAWS: Bram the miner gives them for Nettle's lunch (start area; the first errand).
- STONE BOOTS: Tansy at the old watch gives them when you bring Wren's letter (needs the claws).
- LEAF CAPE: Juniper's spool (unchanged). DIVE GOGGLES: Ferris after three fish (new fishing). GUST CHARM: found in the
  deep spring (unchanged). Nothing that moves you is sold.
- Four shops in four regions, each its own kind:
  - MARLA (village) TRAIL GOODS: snacks you carry and eat to refill stamina (a new SNACK action), a bigger satchel.
  - FERRIS (east dock) FISHING GEAR: a stronger line, a night lure, a bigger net (fishing only).
  - a cartographer on the high terrace: MAPS + MARKERS (seed compass, cache compass, cairn map, lore notes).
  - a hatter on the lantern isle: HATS AND SCARVES (cosmetics drawn on Moss).
  - plus one shortcut key (a gate that saves a long walk).
  Prices re-set so coins have sinks through the whole game; the generator/tests report coins on the map vs. coins
  spendable.
- STAMINA (numbers in HikeTuning, generic rules in `SideScroller` new files `SideMoveStaminaComponent` +
  `SideMoveStamina` gate/drain systems, no change to existing move files): CLIMB as now; GLIDE drains while held (not
  inside an updraft); DASH costs a chunk (refused without it); SWIM: underwater drains, surface swimming is free but does
  not recharge. Out of stamina underwater = you wash up at the last safe shore (cozy, no death screen).
- Fewer vessels (sunseeds), each one opens something: start 2 segments, max 7; the summit gate needs 5; long dives and
  long glides to optional secrets need 6 and 7. Other old seed rewards give coins, hats, maps or keys instead.

## 2. No softlocks
- Generator: the trap check runs for every gear stage (swim-aware: water states carry breath left in tiles, from the
  segments), so every reachable standing spot can get back to a campfire with the gear you can have there.
- Fallbacks in the game: washing up when out of breath; pause menu RETURN TO CAMPFIRE (always safe).
- The peak-vessel roof and the watchtower area get real routes (no summit glide needed).

## 3. Screen quality (generator --check, enforced)
Rules per reachable screen (20 x 11.25 tiles): (a) not a plain corridor: the walkable floor must change height or have
gaps; (b) not a bare shaft of floating platforms: a shaft screen needs wall features (alcoves, bumps, hazards to dodge);
(c) at least N terrain features (ledges, overhangs, slopes, pits, pillars, alcoves, one-way ledges); (d) content: a
secret, challenge, NPC, landmark, enemy group (2+) or obstacle (critters alone and campfires alone no longer count).
Failing screens are reworked by hand where it matters and by deterministic decoration passes (stepped/irregular walls,
pillars, ledges, alcoves) that keep every reachability and softlock check green. Before/after counts in the report.
Walls get depth (irregular stepped edges); biome sky/back-wall colors blend over distance (data), never a hard split.

## 4. Summit gate
The last climb is a checkpointed skill test in order: climb, glide, dash, slam, swim (goggles), gust (updraft), each with
a campfire after it; the summit is the reward. Footage bot plays it.

## 5. Quest log + inventory (pause > JOURNAL)
Tabs: QUESTS (active/done, who, where, map pin), GEAR, COLLECTIONS (vessels, cairns, lookouts, fossils, lenses,
lanterns, bees, caches), KEY ITEMS, JOURNAL (creatures seen/knocked out, fish caught). Data tables, keyboard + pad.
Structure studied from Hollow Knight/Silksong-style inventories (tabbed panes, a list on the left and a detail pane on
the right, counts as pips); no art copied.

## 6. Night with a reason
Campfire menu: REST UNTIL MORNING / REST UNTIL NIGHT / SAVE ONLY. Night-only: an NPC, critters (wisps), glowing
secrets (moonpetals), a night fish. Nothing required for progression is night-only (test).

## 7. Enemies and obstacles
Frogs get real behavior (turn at walls and drops, hop toward Moss in range, no corner bouncing; new generic
`HopperSense` pieces). New enemy kinds and obstacles as recipe data (see the marker table below), cozy (knockback, no
death spiral).

## 8. Fishing
Cast with aim and power, fish shadows in the water, bobber, bite, a short reel fight (tension meter, the fish pulls),
fish per region and time of day, fish journal, replayable. Fishing spots on the map ('g').

## 9. Houses
Village buildings in code: roof shapes, chimneys with smoke, windows (lit at night), porches, variety.

## Round 4 marker chars (new)
Enemies: 'd' DIVING SWIFT, 'q' PILL BUG (curls and rolls), 's' WALL SNAIL (crawls walls/ceilings), 't' CAVE BAT,
'J' JELLY (drifts in water), 'N' WISP (night only, harmless glow). Obstacles: 'I' ICICLE (falls, regrows),
'R' CRUMBLING LEDGE (one-way slab that crumbles, comes back), 'O' LOG ROLLER (logs roll down a slope),
'W' GUST VENT (sideways gust on a timer), 'P' PUFF MUSHROOM (bounce pad). Other: 'g' fishing spot, 'Z' moonpetal
(night only), 'M' night NPC, '$' shop counter (which shop by region), '%' shortcut gate, 'Y' summit gate checkpoint.
