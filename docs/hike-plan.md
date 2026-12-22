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
