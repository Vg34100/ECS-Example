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
