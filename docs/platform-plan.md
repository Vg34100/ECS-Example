# PIP & MOTE (config `platform`) - plan, round 1

Working title **PIP & MOTE**. A 2D side-scrolling platformer in the niche of fan platformers like SMATRS, Grapple Dog and
Kaze: tight run-and-jump, a world map of short themed levels, one gimmick per level, a partner you throw to open secrets,
three hidden sunstones per level, a badge shop, a chapter boss. Original cast, programmer art only (flat shapes, one palette).

- **Pip**: a small round field mouse (the player). **Mote**: a glowing seed sprite that follows Pip and can be thrown.
- Enemies: Beetle (walker), Spikeshell (spiked snail, flip it with Mote first), Hopper (frog), Flitter (bat), Spitter
  (seed-spitting plant), Roller (pillbug that charges). Boss: Thornback (a giant armored beetle).
- Currency: seeds. Big collectibles: 3 sunstones per level. Power-up: thorn coat (absorbs one hit). HP 3 hearts.

## Core loop
World map -> pick a level -> run, jump, stomp, throw Mote, find the 3 sunstones and the checkpoint flags -> reach the goal
gate -> results (time, seeds, sunstones) -> seeds buy badges in Burr's shop on the map -> next level unlocks -> boss ->
chapter end. Death restarts at the last flag (no lives, no game over). Replaying a level to find missed sunstones is the
100% loop.

## Pillars (from the references)
1. Feel first: acceleration, coyote time, jump buffer, variable jump height, apex hang, wall slide/jump, corner correction.
2. One idea per level, introduced safely, then combined.
3. The partner is a tool: aim-and-throw Mote hits switches, breaks cracked blocks (secrets), lights lanterns, flips
   enemies, grabs far seeds.
4. Collect-a-thon light: 3 sunstones per level, some behind Mote-only cracked blocks.
5. Readable and fair: telegraphs before attacks, checkpoints, no game over.

## Scope this round (chapter 1, "Mossy Vale")
| # | Level | Gimmick |
|---|---|---|
| 1 | Meadow Path | basics + tutorial, a few moving platforms |
| 2 | Cloud Steps | one-way clouds, moving clouds |
| 3 | Gusty Ridge | wind gusts (on/off cycle, push sideways and up) |
| 4 | Switch Grove | red/blue switch blocks (head-bump or throw Mote at the switch) |
| 5 | Hollow Climb | vertical climb, wall slide + wall jump |
| 6 | Lantern Cave | darkness; Mote glows, throw Mote into lanterns to light them |
| 7 | Thornback's Den | boss: 3 phases (charge, leap + shockwaves, spit seeds) |

Plus: world map with paths and an unlock rule per node, Burr's badge shop (5 badges: Spring Step, Swift Feet, Feather
Fall, Thick Hide, Double Hop; 3 badge points), 6 enemy recipes, checkpoint flags, prize blocks, light story with three
characters (Elder Wren, Burr, Thornback) through short dialogue boxes.

Real-game shell: title (new game / continue / settings / quit), world map, pause (resume, restart, settings, quit to map,
quit to title), settings (music / sound volume, fullscreen, controls with rebinding), save/load via SafeSaveFile in
`%LOCALAPPDATA%\PipAndMote` (IGameIdentity; tests use an in-memory store), procedural music + synth sound effects (silent
under autoplay and tests), HUD, first-level tutorial (shared Tutorial mechanic), results screen, chapter end + credits.

## Levels as data: compact text rooms (not LDtk)
Each level is a block of text (1 char = one 16 px tile) plus a short list of extras (moving platforms, wind zones, signs).
Reasons: an agent cannot use the LDtk editor; text is diffable and reviewable in one screen; a unit test can parse every
level and check the rules (one start, one goal, 3 sunstones, enemies on ground). The LDtk loader stays for the showcase.

## Shared mechanics reused
Input (InputBindingMap, InputDevices, InputDeviceTracker), PixelTerrain (PixelMover: sub-pixel mover, step-up, snap-down,
corner correction), SaveLoad (SafeSaveFile, ITextSaveStore, SaveLocation), IGameIdentity, Audio (procedural Music player,
synth sounds, AudioOutput.Silent), Camera (CameraSystem view matrix, CameraShake), Core/HitStop, Checkpoints, Tutorial,
Lighting (DarknessComponent, LightSourceComponent, DarknessOverlaySystem), Economy (CurrencyWallet, ModifierFlags,
ModifierApplier for badges), Stats (StatsComponent), Playtest (BotInput, IPlaytestable), Rendering (RenderResolution,
WhitePixel), UI (UIFonts, UIKeyHints).

## New generic mechanics
- `Mechanics/SideScroller/` - the reusable side-view controller (no game references): tuning struct (all numbers),
  body + intent components, a tile collision map with one-way tiles and moving solids, the motion step (accel/decel,
  coyote, buffer, variable jump, apex hang, wall slide/jump, air jumps, drop-through, external forces), moving solids that
  carry riders, force zones (wind), small enemy behaviours (patrol walker with ledge turn, hopper, sine flyer, charger),
  stomp rule. Built on PixelTerrain. Dig keeps its own movement (it may adopt this later; Hike too).
- `Mechanics/Companion/` - a follower that can be aimed and thrown, flies out to a range, returns (boomerang partner).
- `Mechanics/WorldMap/` - node graph with paths, unlock rules and a cursor that walks the paths.

## Game folder
`Mechanics/PipMote/` - data (levels, enemy recipes, badges, tuning), the level builder, game systems (player, combat,
pickups, gimmicks, boss, flow), presentation (renderer, HUD, menus), save, audio, playtest bot.

## Known bugs fixed first
- Air jumps never decremented (`PlatformerPhysicsSystem.PerformJump`).
- The old prototype's enemy had patrol range 0; old prototype replaced by the new game.
- Coin/star/enemy spawners inside the shared `LevelEntitySystem` move to `Platformer/Data/PlatformerPrefabs`; the enemy is
  renamed Walker.

## Status after round 1 (2026-12-21)
- Chapter 1 playable start to end: title, world map (home, 7 levels, badge shop), 6 gimmick levels + Thornback, ending.
- Footage bot `Mechanics/PipMote/Playtest/PipPlaytestBot.cs` clears 1-1..1-6 and the boss (with `god`) using hint
  characters in the level text; scenario keys `level:<id>`, `flag:N`, `open`, `seeds:N`, `badges:<mask>`, `god`,
  `screen:map|ending`, `shop`.
- Not done yet: tuning pass on real hands, second power-up, more enemy variety per level, sunstone placement review,
  music mix check (only verified silent under autoplay).

## Round 2 (2026-12-22): world 1 made really good
User notes: make world 1 really good first (no second world), boss in its own arena; study how Super Mario Bros.
Wonder and Super Mario and the Rainbow Stars build levels (more open, several ways to finish), add more movement,
"I want an air dive for example". Study and rules: `docs/pip-level-design.md`.

What changes and why:
- **Moves** (generic, `Mechanics/SideScroller`, new files only): AIR DIVE (forward lunge out of a jump, once per air
  time) that lands into a BELLY SLIDE; SLIDE HOP out of the slide keeps the speed; the dive button on the ground starts a
  slide; GROUND POUND (down in the air) and POUND JUMP (jump right after a pound lands, ~5.5 tiles). PIP & MOTE adds
  DIVE CATCH: a diving Pip that reaches a thrown Mote catches it, gets the dive back and pops up (one catch per air time: about 22 tiles).
  Pound breaks soft soil, flips switches and pays out prize blocks below, dazes nearby enemies; dive and slide knock
  plain enemies away. Reason: the study (movement as the exploration key, optional routes gated by moves).
- **World 1 rebuilt**: taller, more open levels with high and low routes, one teach -> develop -> twist gimmick each,
  three sunstones placed by the "plain sight / interaction / route or move" rule, three secret exits (1-2, 1-4, 1-6) that
  open three secret levels on the map (S-1 and S-2 are also shortcuts). 1-7 becomes a real level; THORNBACK moves to his own
  arena node 1-B after it.
- **Reachability solver** (`PipLevelSolver`, game folder, runs the real motion code): checks every sunstone, goal and
  secret exit is reachable and reports which ones need the new moves (tests enforce it).
- **Boss**: phases use Mote and the new moves (pound deals double damage, dodge quake ridges with dive / pound jump,
  pound the floor to drop ceiling stones on him in phase 3); numbers in a tuning table.
- Feel for real hands: buffered slide hop and pound jump, coyote kept, clearer telegraphs.

Shared pieces reused: SideScroller motion (moves wrap it), Companion, WorldMap (requirement keys resolved by the game:
`id*` secret exit, `a|b` either), Checkpoints, Economy badges, SafeSaveFile save (v2 migration moves the old boss record).
New generic: `SideScrollerMoveTuning`, `SideScrollerMovesComponent`, `SideScrollerMoves` + `SideScrollerMovesMotionSystem`.

### Round 2 status (2026-12-22)
- Done: moves (dive, belly slide, slide hop, ground pound, pound jump, dive catch); world 1 rebuilt in the generator
  (1-1..1-7, secret levels S-1..S-3, three secret exits); THORNBACK's arena 1-B (8 health, 3 phases, ceiling stones);
  save v2 migration; branching map with hidden secret paths; level solver tests (every sunstone, goal and secret exit
  reachable; every main level needs a new move somewhere; sky routes need the catch).
- Footage bot: replays the solver's moves in the game (`PipRouteDriver`), so every level is also smoke-tested in the
  real game. Scenario keys `exit:secret`, `stones:off|N`.
- Rough spots fixed: a Mote throw at cracked rock could miss depending on distance (`PipMoves.HitTile`); letting go of
  the aim and the throw button on the same frame threw forward (Companion keeps the last aim); boss attacks all have a
  tell of 0.6 s or more and every daze is long enough to run 6 tiles and stomp (test).


## Round 3 (2026-12-22): the background glitch, one move framework

User notes: "you still didnt fix what looks like broken glitching background in the first clips of round 2". Picks:
one dive catch per jump (kept), secret exits hidden until found (kept), unify Pip's and HIGHPINE's moves.

1. **Background glitch.** Cause (found in `PipWorldRenderer.DrawBand`): each hill block's height was picked by its index
   counted from the wrap point (`scroll % (2 * period)`), not by its position in the band. Every time the scroll wrapped,
   the indices shifted by two and the whole skyline jumped: every 550 px of camera travel for the near band, every
   1600 px for the far one, so in the first seconds of every clip (Pip runs right from the start) the hills visibly
   reshuffled. Also the blocks sat on fractional pixels. Fix: generic `Rendering/ParallaxSkyline` (pure: strips anchored
   to the band, height from the band position only, whole pixels, coverage for any scroll), Pip's numbers in
   `PipPresentation/PipBackdrop` (rolling hills in 4 px strips, finer sky gradient). `ParallaxSkylineTests`: coverage,
   continuity and no cliffs at camera positions all through every level, plus a test that the round-2 band fails the
   same check.
2. **One move framework.** HIGHPINE's model wins (one component per move, owning the component = owning the move, one
   `SideMoveStateComponent`, `SideMovesSystem`). Pip's moves become add-ons of it: AIR DIVE = `SideDashComponent` with
   `Shape = Lunge` (HIGHPINE's gust dash is `Shape = Burst`); GROUND POUND + POUND JUMP = `SideSlamComponent` with
   `Recover` / `JumpWindow` / `JumpSpeed` / `Acceleration` (HIGHPINE's slam leaves them 0); BELLY SLIDE + SLIDE HOP =
   new `SideSlideComponent`. Dive refresh = `SideDash.Refresh`. Deleted: `SideScrollerMovesComponent`,
   `SideScrollerMoveTuning(+Component)`, `SideScrollerMoves`, `SideScrollerMovesMotionSystem`. Feel parity:
   `MoveFeelParityTests` replays 8 scripted inputs per game and compares the whole frame-by-frame path with the paths
   recorded before the merge (16/16 identical). HIGHPINE code is untouched (its components keep their defaults).
3. **Rough spots.** The footage bot now jumps on enemies it meets on its route (`PipRouteDriver` stomp hunt). Trailer
   captions go in a bar under the picture, never over the HUD.
