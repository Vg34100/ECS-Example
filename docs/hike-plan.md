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
