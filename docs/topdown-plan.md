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
