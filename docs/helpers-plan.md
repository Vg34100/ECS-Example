# GARDEN CREW - plan (round 1)

Working title GARDEN CREW. CLI config stays `pikmin` (alias `garden`). A little-helpers game in 3D: genre only
(Pikmin / Tinykin / The Wild at Heart), all names, creatures, items and looks are our own. Programmer art only
(flat colored primitives, shadow blobs, fog, simple 2D HUD).

## Core loop
1. Each day (8 min) the keeper leaves CAMP with a squad, pulls up wild helpers, throws them at jobs and whistles them back.
2. Helpers carry loot along a route back to the NEST; crumbs hatch new helper cocoons, treasures and DIAL PIECES count toward the goal.
3. Jobs need the right helper type: carriers carry, rock golems break walls and weigh down plates, leaf fairies light dark ground.
4. At dusk everyone must be back at camp or following the keeper; helpers left in the field are lost. Day summary, save, next day.
5. Win: bring all 4 DIAL PIECES home and the sundial at camp works again (ending screen, days taken).

## Pillars (from the references, genre level)
- A leader who recruits, throws and recalls a swarm; helper types with distinct jobs, introduced one at a time.
- The route home is the puzzle: walls, gaps, plates, darkness stand between loot and the nest.
- Loot grows the squad; light pressure from the day timer and from creatures that eat helpers.
- Areas open as new helper types are found.

## Scope this round
- Camp (nest + sundial), 3 gardens: THE LAWN (carrier bugs, twig bridge), THE ROCKERY (rock golems, cracked walls,
  pressure plate gate), THE SHED (leaf fairies, dark ground and lanterns), each ends in a puzzle mixing the types found so far.
- 3 helper types as data recipes (HelperKinds), 5 creatures (mite, snap bulb, shell beetle, spit grub, gloom moth)
  + 1 big creature (IRONHORN) as recipes.
- 6 treasures + 4 dial pieces, day cycle with dusk loss, summary, win screen.
- HUD (squad by type: squad / field / nest, segmented sun clock, dial pieces, treasures), cursor + throw arc, whistle ring.
- Shell: title (new / continue / settings / quit), pause (resume / settings / quit to title), settings (music, sfx,
  controls with rebinding), SafeSaveFile in %LOCALAPPDATA%\GardenCrew via IGameIdentity, procedural music + sfx,
  first-day tutorial (shared Tutorial), keyboard+mouse and gamepad, prompts follow the last device.
- Footage bot + scenario keys, trailer.

## Shared mechanics reused
Core (World, HitStop, WorldRandom, GameplayPause), Input (InputBindings, InputDevices, InputDeviceTracker),
SaveLoad (SafeSaveFile, SaveLocation), IGameIdentity, Audio (Music player/patterns, AudioOutput.Silent, sfx synth),
Tutorial, Stats (StatsComponent), Navigation (NavigationField, through a new ground-plane adapter), Camera3D,
Movement3D, Rendering3D, Collision3D, UI (UIFonts), Rendering (RenderResolution, WhitePixel), Playtest (BotInput, IPlaytestable).

## New generic mechanics (no game references)
- `Squad/`: leader commands (throw, whistle, dismiss, swap type), followers in formation with ground navigation,
  thrown arcs, carrying (strength vs weight, speed by carriers), work sites (break / press / light / build),
  latching attacks with shake-off and re-attack.
- `Creatures3D/`: wander, chase prey, bite with wind-up (swallows small prey, hurts big prey), shake-off pulse,
  charge, keep range + spit, hidden-in-light rule.
- `DayCycle/`: day clock with phases and dusk warning.
- `Navigation/Data/GroundNavigation`: NavigationField on the XZ ground plane in meters (followers path round walls).
- `Rendering3D/PrimitiveBatch3D`: shared cube/sphere/cylinder drawing with fog, alpha and flash; CozyRenderSystem uses it.
- `Particles/Particle3D`: small 3D particle bursts.
- `GameShell/ShellMenu`: data-driven menu rows (button / slider / toggle) with keyboard+pad navigation (game draws it).
- Fixes: Camera3D / PlayerInput3D / CozyRender no longer reference the old prototype; `World.TryGetEntity` (id lookup).

## Known bugs from the old playground
The old Pikmin playground (Mechanics/Pikmin3D) is replaced: it was built on Nintendo names and items. Its bugs
are designed out in the new code: bridge = a Build work site that completes from delivered planks; creatures take
damage from latched helpers anywhere on their body and shaken-off helpers re-attack; HUD is laid out panels;
camera further back; shared 3D systems generic; keys through InputBindings; WorldRandom; no lists in components;
id lookups through World.TryGetEntity.

# Round 2 (2026-12-22): open world, real terrain, camera, models, polish

## User notes (round 1 trailer)
"i thought we had like some preliminary 3d models that looked like the n64 before no? why are we not using those?"
"if possible i want to consider an open world, not a level/map based system ... it looks like there is no elevation
at all, its just a flat map ... i need it to be a real 'map', a real 'terrain' something that could exist for real".
Picked: polish. Later: "garden crew yes atleast just use the models and textures that are already present".

## What changes and why
1. **One open backyard.** The lawn, rockery and shed become regions of one bigger connected garden (about 150 x 150 m)
   with linking places between them: the knoll the camp sits on, THE HILL (a big grassy hill with a dial piece on top),
   THE DITCH (a sunken stream across the lawn, crossed by the twig bridge), THE POND (sunken, real water level),
   THE ROCKERY as terraces (cliffs between them, ramps up), THE SHED on a raised concrete base with a ramp to its door,
   all inside a wooden garden fence with trees beyond. No level select, no loading: one world, one day at a time.
2. **Real terrain.** A height grid authored from data (hills, basins, terraces, ditches, ramps, raised bases, worn paths
   painted as surfaces). Everything stands on it: keeper, helpers, creatures, loot, particles, throws (arcs land where
   they meet the ground). Ground too steep or under water blocks walking; ramps connect levels; routes go round cliffs.
3. **Third-person camera.** Follows behind/above the keeper, turnable (Q/E, LB/RB), 3 zoom levels (Z / RT), recenter
   behind the keeper (C / right-stick click), lock-on framing of a creature when fighting (T / LT, auto for the boss),
   eased yaw/zoom, never dips into the hills (terrain clearance along the view line).
4. **The existing N64-style models.** Keeper, carrier bug, rock golem, leaf fairy from the Blockbench export
   (OBJ + MTL + 512 px atlas) in `Content/GardenCrew/`, loaded at runtime (no mgcb), animated per part (legs, arms,
   wings, bob, squash). Terrain and props are textured from the same atlas (grass, dirt path, rock, planks, pot, bark,
   mushroom...), N64 tile-per-quad look. Missing files fall back to the old primitives (tests need no GPU).
5. **Polish.** Map screen (M / Back: top-down map of the garden with regions, camp, nest, found/missing pieces, the
   keeper), feel (hit stop on creature kills and wall breaks, dust on landings, more sounds), balance read-through,
   first-day tutorial covers the camera.

## Shared pieces reused
Squad, Creatures3D, DayCycle, GroundNavigation, Camera3D, Rendering3D (PrimitiveBatch3D), Particles (Particle3D),
GameShell (ShellMenu), Tutorial, InputBindings, SafeSaveFile, HitStop, WorldRandom, Playtest.

## New generic mechanics (no game references)
- `Terrain3D/`: `TerrainHeightField` (height grid, bilinear height, normal, slope, water level, walkability, decks =
  walkable overlays like a bridge), `TerrainBuilder` (data features: hill, basin, plateau/terrace, ramp, channel,
  noise, flatten), `TerrainGround` (per-world lookup, 0 when a world has no terrain), `TerrainMeshBuilder` (mesh with
  normals, one atlas tile per quad chosen by the game).
- `Navigation/GroundNavigation`: optional walkability grid (terrain + boxes): grid line of sight, cached flow fields
  toward goals, push-out from blocked cells. Without a grid it routes exactly as before.
- `Camera3D/ThirdPersonCamera*`: rig component (zoom levels, eased yaw, recenter, lock-on, ground clearance) + system.
- `Rendering3D/ObjModel*`: OBJ + MTL loader split by group/object into parts (bounds per part for pivots),
  per-device cache, IDisposable; `MeshBatch3D` (textured, lit, fogged, tint/flash/alpha); `LowPolyBuilder`
  (ellipsoid, prism, leaf, box, quad into one static vertex list with atlas UVs) for props.

# Round 3 (2026-12-22): retro look, follow camera, every creature and loot modeled

## User notes (round 2 trailer)
"can you find me a few reference examples of what other 'retro looking style 3d games' look like? i like it a bit
better, but something still feels a bit off, maybe its missing some post processing?"
Picks: CAMERA = slowly swing behind you while you walk; MODELS = IRONHORN, the creatures and the loot in the same
low-poly style; MAP = show everything faded (kept as it is).
References seen: Corn Kidz 64, Toree 3D, Pseudoregalia, Super Kiwi 64 (its mushroom garden is the closest scene), Lunistice.

## What was off (our frame vs the references)
Ours: full resolution, one flat bright green everywhere, no fog to speak of, no shading variation (every terrain quad
one color, props lit the same top to bottom), sharp. Theirs: a low-resolution frame scaled up with hard pixels, soft
(bilinear) textures inside it, deep shading baked into the geometry (dark crevices, dark bases, light tops), darker and
warmer greens with big color patches, distance fog in the sky color, sometimes a reduced palette with dithering.

## What changes and why
1. **Retro render.** The 3D scene is drawn into a low-resolution target (about 240 lines, whole-pixel scale) and scaled up
   with nearest filtering; the HUD stays sharp at full resolution. Textures keep N64-style bilinear filtering (soft
   texels inside hard frame pixels): the atlas was painted for that look and the closest references (Super Kiwi 64,
   Corn Kidz 64) are N64 homages; PS1 point sampling would fight the painted gradients. Optional ordered dither and
   color-depth reduction, contrast and saturation run as a CPU pass on the small frame (no shader, works everywhere).
   Distance fog in the sky color. Three strengths (LIGHT / MEDIUM / HEAVY) + OFF as data; scenario key `look:`, and a
   RETRO LOOK row in Settings.
2. **Baked shading.** Terrain vertex colors get ambient occlusion from the height field (horizon + cavity: dark at slope
   bottoms, ditch and pond banks, under terraces), slow color patches and a tint per region (warmer rockery, cooler
   pond banks, dusty shed yard). Props get a dark-to-light gradient from their base up plus the terrain occlusion where
   they stand. The atlas is graded per look (muted, warmer). Sun stronger, ambient darker.
3. **Follow camera.** The third-person rig slowly swings behind the keeper while walking (after a short delay, never
   while turning by hand, locked on or standing still, never when walking toward the camera). Q/E and C still work.
4. **Models.** IRONHORN, the five creatures, carcasses, cocoons, food (seed, berry, acorn, twig) and the six
   treasures incl. dial pieces as low-poly models built with LowPolyBuilder from the same atlas (new tiles appended by
   `tools/garden-atlas-tiles.py`), animated per part in code like the four characters. No atlas = primitives.
5. **Rough spot: shadows clipping on slopes.** Blob shadows become terrain-hugging decals (a small disc mesh that
   follows the ground) instead of flat discs that sink into slopes.

## Shared pieces reused
PostProcessStack/Profile (HIGHPINE's), MeshBatch3D, LowPolyBuilder, ModelCache3D, Terrain3D, ThirdPersonRig, Playtest.

## New generic pieces (no game references)
- `Rendering/PostProcess`: `SceneLines` (fixed line count, whole-pixel scale), depth buffer option for 3D scenes,
  `PostProcessColor` (CPU pass: contrast, saturation, ordered 4x4 dither, color levels). HIGHPINE's profiles are unchanged.
- `Terrain3D/Presentation/TerrainShading` (per-sample occlusion from a height field) and `TerrainDecal` (ground-hugging
  disc mesh); `TerrainMeshBuilder` takes an optional per-corner color.
- `Rendering3D/LowPolyBuilder`: vertex shading pass; `PartModel3D` (named parts with pivots built from LowPolyBuilder).
- `Camera3D/ThirdPersonRig`: auto-follow (delay, rate, min speed, manual-turn hold, off while locked).

# Round 4 (2026-12-24): aiming, the nest, fairies that multiply, three new helpers, a bigger garden

## User notes (first hand play)
"nice i like it" / "i want more interesting more design" / "a solid single tech demo, but i can complete it in 2 days" /
lock-on "only seems to lock in the camera ... it doesnt actually lock the cursor so the helpers will land correctly, also has
to work with collectables too ... hard to attack something real close to me" / "can the light fairies not pick up things?
then how are you supposed to get more light fairies?" / "how are you supposed to interact with the nest? i saw ... 14
beetles in the nest but i had zero clue how to interact with it". Concept sheet: docs/references/garden-crew/helper-lineup-concept.webp
(Rock Helper, Red Helper, Beetle Carrier, Cotton Helper, Leaf Scout, Leaf Lantern).

## What changes and why
1. **Aiming.** Why close throws failed: the mouse cursor is the ground point under the pointer, and a creature standing
   in front of the keeper hides that point, so the ground hit lands BEHIND it. Now the pointer ray is tested against the
   bodies of targets first (creatures, loot, treasures, walls, plates, lanterns), then the nearest target within an assist
   radius (data) of the ground point. The landing marker snaps to the chosen target and helpers thrown at it take that
   exact job when they land (even a short 1 m lob). Lock-on (T / LT) now locks the THROW TARGET as well as the camera,
   works on creatures and on loot/obstacles, and cycles: nearest, next, ..., off.
2. **The nest.** Walking up to it shows a prompt in the world, and the counts per type float over the nest. The nest
   panel calls helpers out by type (1 per press, 10 on confirm), sends them back in, or sends the whole squad in. A
   first-time line explains it the first day the nest holds helpers.
3. **Leaf fairies multiply.** Fairies carry POLLEN and GLOW SPORES: light loot only fliers can lift. Fairy-carried loot
   hatches fairies at the nest (the nest already hatches the type that carried it). Spores sit right by the wild fairy
   buds in the shed and the unlock banner says it.
4. **Three new helpers, built but not placed.** RED HELPER (ranger: thrown far, strikes from range, hits fliers),
   COTTON HELPER (floats: crosses ditches and water, soaks up puddles), LEAF SCOUT (fast, digs up buried things, marks
   what it passes on the map). Low-poly models in the sheet's style, animated, recipes in GardenKinds with
   `InGarden = false`, jobs working in `--scenario lab:helpers` (all six stand in a row and act).
5. **A bigger, more designed garden (4-6 days).** New landmarks: the FLOWER BED (stem maze, pollen), UNDER THE DECK
   (dark, lattice walls, dial piece VI), the COMPOST HEAP (steaming soil, grubs, a treasure on top), the SPRINKLER on a
   timer (helpers in the spray are knocked away; golems are too heavy; a valve plate turns it off), the GARDEN HOSE
   (carry the nozzle to its hook and the hose becomes a bridge to the pond island, dial piece V), the OLD TREE with roots
   over the ditch (a root knot golems break opens a second crossing) and a root hollow, the FENCE-TOP PATH from the top
   rockery terrace along the fence and down beside the shed (a cracked board opens the shortcut back). Win = 6 dial
   pieces. Optional: more treasures, TODAY goals on the HUD (a small cocoon reward each), a creature book on the map.
6. **Rough spots.** The shed was a flat navy rectangle: the dark is now see-through enough to read the planks, lit pools
   are warm, and the keeper carries a faint glow (looks only). The rockery bot froze when the follow camera swung under
   held keys: the bot now steers in world space through the rig's target yaw and the stuck timer re-routes.

## Shared pieces reused
Squad (throw, carry, work sites: Break sites with new abilities for soak/dig), Terrain3D decks (hose, roots), Creatures3D,
DayCycle, ThirdPersonRig lock-on, LowPolyBuilder/PartModel, Tutorial, ShellInputReader, Playtest.

## New generic pieces (no game references)
- `Squad/Data/ThrowAim`: pick a throw target from a pointer ray (body spheres first) or an assist radius round the cursor;
  lock-on cycle order.
- `SquadLeaderComponent.ThrowTargetId` + `SquadMemberComponent.IntendedTargetId`: a throw aimed at a target lands on it
  and takes that job (falls back to the normal nearby job search).
- `CarryableComponent.Requires` + `SquadAbilitiesComponent.CarryOnlyMatching`: loot only some members can lift.
- `SquadAbility.Reach / Soak / Dig` flags and `Squad/Components/SquadRangedComponent` + `Squad/Systems/SquadRangedSystem`:
  attackers that stop at range and hit on an interval (they can hit airborne targets).
- `Hazard3D/` timed hazard cycle (off / warning / on) component + system; the game decides what the hazard does.
- `ThirdPersonRigComponent.LockYawMinDistance`: a locked target closer than this doesn't swing the camera round.
- `GardenMapExport` uses the shared `MapExport` (CpuImage/PngWriter) + `TerrainMapImage`: `garden --export-map <dir>`.

## As built (end of round 4)
Built as planned, with these differences:
- Dial pieces V and VI swapped places: V is UNDER THE DECK (heavy, 12), VI is on the POND ISLAND behind the hose.
- The OLD TREE's roots are a second crossing over the ditch (root knot = Break site, opens the `roots` deck); no root hollow.
- The SPRINKLER valve stands inside the spray, so only golems (Heavy, not knocked) can reach and hold it; while 6 weight
  sits on it the cycle is held off. The hose hook is a Build site that needs the NOZZLE (weight 4) carried to it.
- TODAY goals: an ordered list of 16 story goals + 2 daily ones; the first 3 open goals show top-left; all 3 done = 4
  carrier cocoons at the nest.
- NOT built: the FENCE-TOP PATH, the creature book, putting RED/COTTON/SCOUT in the garden (puddles and buried spots
  exist only in `lab:helpers`).
- Aiming: the ray picks the body it passes closest to the middle of (relative to size), so a seed beyond a plate wins;
  press plates are low, small targets.

## Day-by-day route (estimate from the layout and the bots, not a full human playthrough)
1. Lawn, seeds to the nest, twig bridge, the HILL and DIAL PIECE I.
2. ROCKERY: wake the golems, plates and walls, DIAL PIECE II; FLOWER BED fallen stem (golems), pollen.
3. THE SHED: wild fairy buds, glow spores multiply fairies, lanterns, its treasures.
4. IRONHORN (DIAL PIECE IV) and DIAL PIECE III in the shed; root knot opens the OLD TREE crossing (blue bead).
5. UNDER THE DECK: break the lattice, fairies light lanterns 5-7, DIAL PIECE V home; COMPOST (bottle cap).
6. SPRINKLER: golems hold the valve, carriers take the nozzle to the hook, the hose bridges to the island, DIAL PIECE VI.
Optional: the 4 non-dial treasures, TODAY goals, a bigger crew before the IRONHORN.
