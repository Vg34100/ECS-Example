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
