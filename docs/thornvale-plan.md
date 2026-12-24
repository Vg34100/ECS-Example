# THORNVALE (config `topdown`): plan, round 1

Working title THORNVALE. An original top-down action adventure in the classic screen-by-screen genre
(indie references for structure only: Ocean's Heart, Minishoot, Death's Door, Anodyne). Programmer art only.

## Core loop
Explore an overworld shown one screen at a time (scrolling transitions) -> meet a locked path -> find the item that
opens it (in a dungeon, the shop or a secret) -> the item opens old paths and the next dungeon -> beat the boss,
gain a heart container and a wardstone -> bring both wardstones to the lake shrine (the ending).
Between beats: cut grass and beat enemies for glints (currency), buy gear, find heart pieces in secrets.

## Pillars (genre, from the references)
1. Items are keys: BLAST SEEDS (bomb cracked walls), DASH BOOTS (smash brittle rock, jump short pits),
   VINE HOOK (pull yourself to posts across water and pits, stun enemies). Each one opens paths seen earlier.
2. Dungeons built around their item: small keys, locked doors, a great key, shutter rooms, a switch puzzle, a boss,
   a heart container.
3. Readable 8-direction combat: sword arc, knockback, i-frames, hit stop, enemies that telegraph (red glow + pause).
4. Visible progress: hearts, heart pieces (4 = 1 heart), item slots, glints, dungeon keys, a map of visited screens.
5. A world with secrets and people: bombable walls, brittle rocks, hook islands, a shop, 4 NPCs with a reason to go.

## Scope this round
- Overworld 5x5 screens (20x10 tiles of 16 px each, camera at zoom 4, HUD band on top).
- 2 dungeons: ROOTCELLAR (BLAST SEEDS, boss BRAMBLE BEETLE), MIRE TEMPLE (VINE HOOK, boss MIRE MOTH), 9-11 rooms each.
- 8 enemy recipes (Mossling hopper, Beetle charger, Spitter, Shellback front-guard, Flitter orbiting flyer,
  Burrower, Wisp wall-bouncer, Guard lunger) + 2 bosses. Recipes are data (`Data/TdEnemyRecipes`) composed from
  shared AI/Combat components.
- Hearts (3 start), heart pieces (4 in the world), 2 containers; glints + village shop; 4 NPCs; secrets; ending.
- Shell: title (new game / continue / settings / quit), pause (resume, settings: volumes, controls list; quit to
  title), save on area change and at the shrine/statues via SafeSaveFile in %LOCALAPPDATA%\Thornvale, death screen,
  ending + credits card, procedural music + synth sfx (silent under autoplay/tests), first-minutes tutorial.
- Footage bot + scenario keys, trailer.

## Shared mechanics reused
Core (World, SystemManager, HitStop, WorldRandom), Stats (StatsComponent, StatsSystem.ApplyDamage,
InvulnerabilitySystem), Movement (Velocity/Position, KnockbackSystem, FacingComponent), AI (SeekTarget, Faction,
Chase / MaintainRange / Orbit through TargetMovementSystem, LeapAttackSystem for hops, charges and lunges),
Navigation (NavigationField built from the room's solid tiles), Combat (TimedTargetedFire + AttackWindup telegraphs ->
ProjectileSpawnRequest, ProjectileComponent owners, BombSystem/ExplosionSystem), Camera (CameraSystem view matrix,
CameraShake), Input (InputBindingMap, InputDevices, InputDeviceTracker), SaveLoad (SafeSaveFile, SaveLocation),
GameConfigs/IGameIdentity, Audio (procedural Music player + tracks as data, AudioOutput.Silent), Tutorial
(TutorialSequenceSystem), Dialogue (DialogueComponent paging data), Economy (CurrencyWallet), Rendering
(RenderResolution, WhitePixel), UI (UIFonts), Playtest (BotInput, IPlaytestable).

## New generic mechanics (no game references)
- `Camera/RoomCamera*`: flick-screen camera locked to a room, timed scroll to the next room.
- `PixelTerrain/Systems/PixelSlideMover`: top-down pixel mover over IPixelSolidGrid with corner sliding on all sides.
- `AI/FrontGuard*`: hits from the front arc are blocked (shield enemies).
- `AI/SurfaceCycle*`: hide / surface near the target / exposed / hide (burrowers), invulnerable while hidden.
- `AI/Wander*`: random walk while not engaged.
- `Inventory/Data/KeyRing`: small keys and great keys per dungeon.
- `Progression/Data/PieceCollection`: N pieces make a container.
- `SaveLoad/Data/FlagSet`: named world flags (chests opened, walls blown, doors unlocked).
- `Audio/SynthSfxBank`: named synthesized sound effects, built lazily, silent under AudioOutput.Silent.

## Known bugs fixed first
Own bombs hurt the thrower (BombComponent owner), bombs searched every entity for the player, arrows fired in the
walk direction instead of facing, shot cooldown on the system instead of per shooter, melee knockback pushed targets
toward the attacker (the failing Melee knockback test). The old top-down shooter config moves to the Archive tier
(`legacy-topdown-shooter`); `topdown` starts THORNVALE.

## Not this round
Hand-made art, a third dungeon, push blocks / torches / fire, swimming, a real room editor for the text maps.

# Round 2 (2026-12-22)

## The user's notes
"Not Zelda 1 style: somewhat of an open world, more like the Link's Awakening remake / Echoes of Wisdom, still a top-down
pixel-art 2D adventure. Eventually a *main gimmick* (like Echoes of Wisdom's summon-everything): prototype 3 different
possibilities and I see what I like." Picked: deepen (no third dungeon).

## What changes and why
1. **Open overworld.** The 5x5 flip-screen vale becomes one continuous 120x70-tile map (camera follows with a dead zone,
   eases, and clamps to named regions; crossing into a region slides the clamp over, like the remake). Same content
   (village, shop, both dungeon gates, lake shrine, cliff/hermit/ruins caves, glade islet), re-laid out with landmarks,
   side paths, secrets in the map's shape, and shortcuts that open later (a brittle-rock cut, a cracked cliff stair, a
   hook crossing over the river, one-way ledges). Enemies spawn per spawn point as they come near the view and are
   removed when far away; the shared NavigationField follows a window around the hero. The map is written by a
   generator (`tools/thornvale-overworld.py` -> `Data/TdWorld.OverworldMap.cs`, edit the generator), sliced into
   20x10 chunks so saves, flags and the visit map keep working. Dungeons keep the room camera (reads well indoors).
2. **Three main-gimmick prototypes** (one central verb each, none wired into progression; dev key F5 cycles them,
   scenario key `gimmick:<name>` opens its test area):
   - SWAP: throw a swap seed; you trade places with what it hits (totems, enemies).
   - HEFT: toggle between FEATHER (quick, carried by wind) and STONE (slow, walks the riverbed, presses heavy plates,
     no knockback, breaks guards).
   - BIND: tie a vine between two things; the lighter one is pulled to the heavier (two posts = a bridge, two enemies =
     a slam).
   Each has a 4-room test area (traversal, puzzle, combat, a mix), a clip, a pitch and a pro/con line.
3. **Deepen**: more heart pieces and secrets in the overworld, two more puzzle rooms per dungeon that combine items,
   boss second phases (beetle: double charges + falling rubble; moth: telegraphed dives + spore rings).
4. **Round-1 rough spots**: boss bar moved into the HUD band (it covered the bottom door), ending stats (the footage
   scenario started from an empty save; `time:` key + the real path is tested), footage bot stalls (path cache over the
   whole area, stuck recovery, step timeouts logged).

## Shared pieces reused
RoomCamera (dungeons), PixelSlideMover, NavigationField, AI recipes, Combat, Stats, Input, SaveLoad, Tutorial, Music.

## New generic mechanics (no game references)
- `Camera/FollowCamera*`: follow camera with a dead zone, smoothing, region clamps and blended region changes.
- `Exploration/ProximitySpawner`: spawn points that spawn when they come within a margin of the view, and re-arm
  once they leave a wider margin (hysteresis), with per-point "defeated" memory until re-armed.
- `PositionSwap/`: swap rule (both bodies trade places if each fits the other's spot), swap projectile data.
- `BodyWeight/`: two-state weight (light/heavy) profile: speed, knockback, wind and plate rules; wind zones.
- `Binding/`: vine links between bodies with mass classes; pull resolution (lighter to heavier, equal meet halfway,
  two anchors = a taut bridge), bridge walkability test.

## Round 2 status (2026-12-22)
- Done: open overworld (11 regions, map fog saved, ledges, river hook shortcut, region-blended ground), follow camera,
  proximity spawns, save v2 migration; boss bar in the HUD band; ending time tested on the real path.
- Gimmick labs (`gimmick:swap|heft|bind`, dev F5 cycles, GIMMICK = I / F / pad LB). Code: generic
  `PositionSwap/`, `BodyWeight/` (light/heavy + `AirCurrentComponent`), `Binding/`; THORNVALE glue in
  `TopDown/Gimmicks/` (props written into the grid with an underlay, plates `_` / heavy plates `Y` and gates `I`,
  crumbling floor `&`, vine bridges `+`, totem `t`, crate `q`, boulder `Q`). Labs in `Data/TdWorld.Gimmicks.cs`
  (`Prototype = true`: never saved, never linked).
  - SWAP. Pro: one button, instantly readable, strong in combat (enemies end up dazed with their back to you).
    Con: thin on its own; it needs many swappable things placed in each room.
  - HEFT. Pro: changes how every room is read (water, wind, plates, guards) with no aiming. Con: toggling is a state
    to remember, not an action; less expressive in fights.
  - BIND. Pro: most systemic (any two things: bridges, pulls, slams, fills); the closest to a "make your own
    solution" verb. Con: two throws per use, aiming both ends is fiddly at this camera size.
- Dungeons: ROOTCELLAR 12 rooms (FUSE GALLERY: blasts flip switches; ROOT CACHE: heart piece), MIRE TEMPLE 11
  (ISLAND CACHE: hook + seeds heart piece; MIRROR POOL: hook switch over water). Phase 2 at half health for both
  bosses (beetle: 3 charges + telegraphed rubble; moth: marked dive + spore ring + grounded window).
- Footage keys added: `tile:X@Y`, `time:N`, `gimmick:`, `bosshp:N`, `reveal[:N]`; bot verbs `to@X@Y[@timeout]`,
  `gim`, `hold@DIR@s[@X@Y]`, `zap@s`.
- Not done: wiring a gimmick into progression (waiting for the pick), a third dungeon (not this round), real art.

# Round 3 (2026-12-22)

## The user's notes
"I don't see any of these being a main gimmick; it feels like how in Ocarina of Time you get a new equipment item that is
essential for the dungeon." Picks: GIMMICK = a mix (all three become items), GET IT = found in a dungeon, CAMERA = keep
the follow camera clamped to regions. Still wanted: a real *main gimmick* at the scale of Echoes of Wisdom's echoes or a
light/dark world. Reference images in /mnt/a/tmp/refs (look, don't copy).

## 1. SWAP / HEFT / BIND become dungeon items (the item plan)
One TOOL slot on the HUD (TOOL = I / F / pad LB, the old GIMMICK button) uses the equipped tool; NEXT TOOL (O / pad LT)
cycles the tools you own. Tools are saved (`TdSave.Tools`, `TdSave.EquippedTool`; new fields, old saves load with none).

| Item | Dungeon | Sits beside | Found | Overworld spots it opens |
|---|---|---|---|---|
| **HEFT CHARM** (FEATHER / STONE) | **THE MILLRACE**, new dungeon 3 (built this round) | DASH BOOTS (both are "how you move"; stone can't dash) | mid-dungeon, after the first locked door | SUNKEN CHEST at the bottom of the lake (heart piece), HEAVY GATE in the fields (push the boulder onto the heavy plate: heart piece), UPDRAFT over the cliff gap (feather: glints) |
| **BIND VINE** (tie two things) | MIRE TEMPLE, replacing the VINE HOOK later (BIND does all the hook does: tie a post, throw past it, you are pulled) | BLAST SEEDS | where the hook is now (VINE SHRINE) | the FALLEN BRIDGE to the lake shrine becomes a two-post vine bridge; river posts; crates into the glade sinkholes |
| **SWAP STAFF** (trade places) | a future dungeon 4 (a ruin of statues and totems) | THORN/VINE HOOK (both cross gaps; swap needs something on the far side) | mid-dungeon | totem relays over the high-cliff chasm and the shore rocks; enemies swapped onto plates |

Why HEFT first: it needs no aiming (bot- and pad-friendly), it reads every room differently (water, wind, plates,
guards), and it gives a clean boss idea. The MILLRACE is the third wardstone: the shrine now wants three.

### THE MILLRACE (dungeon 3, entrance: the mill island in the river, reached with the hook)
Entry -> clear the GRAIN STORE (small key) -> locked door -> CHARM ROOM (HEFT CHARM, a pressure-plate exit you can only
hold in STONE) -> after the charm: RIVERBED HALL (walk the channel bottom in STONE), BOULDER ROOM (push the boulder onto the
heavy plate: small key), UPDRAFT (FEATHER rides the wind over the wheel pit: GREAT KEY), CRUMBLE GALLERY (stone breaks the
shield guards; cracked floor holds only feather) -> boss GRINDBACK.
**GRINDBACK** (boss): a millstone beetle. Its charges rebound off walls without stunning it; it only flips when it rams the
hero standing in STONE (held ground). In FEATHER a ram throws you far. Phase 2 (half health): gusts sweep the room
(FEATHER is blown toward the pits, STONE holds), and it charges twice.

## 2. Three world-scale main-gimmick prototypes (labs only, POWER = G / C / pad RT, F6 cycles in DevMode)
Each is one central change to how every screen reads, not one more tool. Each has a 2x2 lab (`--scenario
gimmick:<name>`, never saved): three rooms for the power and a fourth that combines it with a dungeon item.
- **TWO VALES**: at rift stones you flip the whole map between the WAKING vale and the WITHERED vale. Rivers run dry,
  dead trees stand where paths were, enemy sets change. Combo room: HEFT (stone walks the flooded channel in one vale,
  feather rides the updraft over the dry pit in the other).
- **SHRINK**: at burrows you shrink. Small, you fit through root cracks, tall grass becomes a maze, and enemies don't see
  you. Grow back wherever there is room. Combo room: BLAST SEEDS (carry a seed through a crack to a cracked wall).
- **IMPRINT**: touch a creature with POWER to copy its trait, then use it on the world: HOP (from a mossling: hop over
  gaps), SPARK (from a wisp: light braziers, which open shutters), SHELL (from a shellback: a moment of armor that bashes
  what you walk into). One trait at a time. Combo room: HEFT (a feather hop goes far, a stone hop lands hard on a heavy
  plate).
Not in progression until the user picks.

## 3. Rough spots
- Boss rubble shadows drew above the hero (drawn in the overlay pass): ground tells now draw under bodies, only the
  falling rock draws on top.
- The BIND bot tied an enemy to the hero: a miss with a light first end (an enemy) now drops the vine instead of tying
  the hero; only a post or heavy prop pulls the hero.

## Shared pieces reused
FollowCamera/RoomCamera, PixelSlideMover, BodyWeight (HEFT), Binding, PositionSwap, AI recipes (FrontGuard, LeapAttack),
Stats/Invulnerability, Navigation, InputBindingMap, SafeSaveFile.

## New generic mechanics (no game references)
- `WorldPhase/`: `PhaseLayers<T>` (two values per cell, flip returns the changed cells), `PhaseFlipRules` (refuse a flip
  that would put a body inside something solid).
- `BodyScale/`: `BodyScaleComponent` (normal / small), `ScaleRules` (resize a box keeping its feet, find room to grow).
- `Imprint/`: `ImprintSourceComponent`, `ImprintCarrierComponent`, `ImprintRules` (take from the nearest source in
  reach, one trait at a time, optional limited uses).

## Round 3 status (2026-12-22)
- Built: HEFT CHARM end to end (THE MILLRACE: charm mid-dungeon in the CHARM ROOM, then wading, the boulder and heavy
  plate, the wind pit, boss GRINDBACK flipped by standing STONE when it rams; phase 2 adds gusts that blow a FEATHER
  hero into the pits). Overworld: SUNKEN CHEST, HEAVY GATE nook, cliff UPDRAFT. Three wardstones now end the game.
  SWAP STAFF and BIND VINE are real tools in code (save, equip, NEXT TOOL) but have no dungeon yet; their labs stay.
- Built: the three power labs. Changes from the plan above: IMPRINT reach is 34 px (a "touch" at 28 px could not catch
  a bouncing wisp); beaten creatures also leave their trait behind for 6 s; the TWO VALES combo room's wind blows west
  (toward the chest); the IMPRINT combo's stone hop stuns creatures around where it lands (no heavy plate). SHRINK's combo sends the seed through the crack by planting it inside the root chamber.
- Not built: dungeon 4 (SWAP STAFF), BIND VINE in the MIRE TEMPLE, any power in the real vale.

# Round 4 (2026-12-24): direction pitches

## The user's notes (hand play)
"Kinda short, dungeons are over too quickly, not enough juice, world is probably too small still ... I got to the 'end' in
24 minutes. There wasn't even an end boss fight." "Really lacking any story, or side quests, or character, the dialogue boxes
don't have flair." "It's the most generic so far ... I might need more random/creative rounds of this one." On the pitches:
LAMPLIGHTER = the safety, FLOODGATES = no, CHANGELING and WALKING TOWN = "I want to see what that looks like first".

## What changes and why
This round is about direction, not more of the same. The existing progression stays as it is. Three pitches become playable
or visible, each separate from the main game (prototype areas, never saved), reached by `--scenario pitch:<name>` or the
PITCHES row on the title screen (DevMode only):
1. **THE LAST LAMPLIGHTER** (the safety): a 15-25 minute slice. One faded region (the Hush: desaturated ground, fog where paths
   were, erased words and names), its village with 3-4 named people, a side quest that returns a memory object, a small
   lamp-house dungeon, a three-phase boss (the region's Hush guardian), and relighting the village lamp, which restores the
   region in a wave that spreads out from the lamp.
2. **CHANGELING** ("see it first"): three hero designs for a non-human changeling (code-built, idle + walk, personality) on a
   lineup screen, plus a 3-5 minute vignette: a village that fears you, two creature shapes (HOP, SPARK, built on the IMPRINT
   prototype) to solve one problem, a side-quest hook.
3. **THE WALKING TOWN** ("see it first"): a scene showing the beast (houses, stalls, lanterns and ropes on its back) crossing
   the vale with the camera pulling out to show scale, and a short vignette: walk the town on its back while it moves, it stops
   at a new region, you climb down to scout and find the obstacle it can't pass.
4. `docs/thornvale-pitches.md`: one page per pitch (story spine, world-scale mechanic, regions, dungeons, side quests, final
   boss, reuse, length) and what the 24-minute game lacks next to a 6-10 hour adventure.
5. Dialogue with flair for every THORNVALE conversation (main game too): portrait with expressions, name plate, typewriter with
   skip, per-speaker voice blips, text effects (shake, wave, colored words, erased words).

## Shared pieces reused
WorldPhase `PhaseLayers` (faded vs restored tiles), IMPRINT (changeling shapes), the room/follow cameras, PixelSlideMover,
combat/Stats/Invulnerability, the enemy recipes, SynthSfxBank (voice blips), UIFonts / RenderResolution.

## New generic mechanics (no game references)
- `Dialogue/Data/RichText`: inline markup ({shake}, {wave}, {c:name}, {erase}, {p}) parsed into glyphs with effects.
- `Dialogue/Data/Typewriter`: reveal by characters per second, punctuation pauses, skip, blip cadence.
- `Dialogue/Data/RichTextLayout`: word wrap of glyphs with any measure function (testable without a GPU).
- `WorldPhase/Data/PhaseWave`: how far a restore wave has reached a cell (origin, speed, soft edge).

## Round 4 status (2026-12-24)
Done: all five items. LAMPLIGHTER plays start to finish (the bot runs it in about 4.5 minutes of game time: lantern,
ribbon side quest, lamp house, THE HUSH WARDEN, relight, music box). CHANGELING lineup + HOLLIN vignette and WALKING TOWN
scene + vignette run with their bots. Code: `Mechanics/TopDown/Pitches/` (rules, text, warden, picker),
`Data/TdWorld.Pitches.cs` (maps), `Presentation/TdWorldRenderSystem.Pitches.cs`, `Presentation/TdPitchScreenRenderSystem.cs`.
Tests `ThornvalePitchTests`. Open: which direction the user picks; the pitch maps are hand-written (no generator yet).
