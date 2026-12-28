# ECS Base Findings

This is a short, practical record of recurring failures, their underlying cause, and the guardrail used to prevent regressions. Update it when a bug is confirmed—not for ordinary unfinished ideas.

## Vector Arena

### Controller aim must not fall back to mouse input

- **Symptom:** A controller player could not reliably direct bullets with the right stick.
- **Cause:** When the stick returned to neutral, mouse aim immediately became the active aim source, creating a hidden competing input device.
- **Fix:** A connected controller exclusively owns aim. The right stick updates aim when deflected using a stick-scale threshold (not the mouse's world-distance threshold) and otherwise preserves its last direction. Right trigger is primary fire; LB is dash (was A/X in an older version).
- **Guardrail:** Never merge a connected controller's aim with a live mouse fallback in the same frame.

### Dead enemies could still damage the player

- **Symptom:** The kill counter increased and an enemy appeared gone, but moving through its former position could still hurt the player.
- **Cause:** A projectile could set an enemy's `StatsComponent.IsDead` during `CombatSystem`; `ArenaCombatSystem` then ran before `ArenaDeathSystem` and still treated that dead entity's collider as a contact hazard for the remainder of the update.
- **Fix:** Run `ArenaDeathSystem` immediately after `CombatSystem`, before arena contact damage. `ArenaCombatSystem` also ignores enemies whose stats are dead. The death system then removes the entity and all of its components, including the collider, in that same update.
- **Guardrail:** Any system that applies collision/contact damage must ignore `IsDead` entities. Keep destruction before subsequent contact checks in system order.

### Player shots could stop on a dead enemy

- **Symptom:** A player projectile sometimes disappeared in open space near the location of a recently killed enemy.
- **Cause:** Shared `CombatSystem` still considered `EnemyComponent` targets with `StatsComponent.IsDead` during its projectile loop, even though arena cleanup would remove the entity later in that update.
- **Fix:** Shared projectile targeting skips `IsDead` enemies before testing bounds.
- **Guardrail:** Every targeting loop must reject resolved/dead targets before collision bounds are evaluated.

### Enemy deaths must use one owner

- **Symptom:** Enemies could visually persist, despawn at the wrong time, or score/loot behavior could disagree with deletion.
- **Cause:** Generic combat and arena-specific death handling both had partial responsibility for enemy cleanup.
- **Fix:** Generic `CombatSystem` applies projectile damage; `ArenaDeathSystem` alone resolves arena enemy death (pickup, kill increment, entity removal). Arena enemies carry `DeathDespawnComponent` so generic combat does not remove them first.
- **Guardrail:** Do not add another enemy-removal path without preserving this ownership split.

### Spawn requests must snapshot before creating entities

- **Symptom:** A pink enemy projectile request produced a long, harmful beam of hundreds of boxes instead of one shot.
- **Cause:** `World.Query` enumerates the live entity list. The projectile-request adapter spawned its projectile while iterating that list, interrupting the loop before the request was removed. The same request survived and spawned another projectile each update.
- **Fix:** Any system that creates entities while processing a query snapshots it with `.ToList()` first. This now covers targeted fire, radial patterns, projectile request consumption, boss action requests, and boss spawning.
- **Guardrail:** Never call `CreateEntity` or remove entities directly inside a live `World.Query` enumeration unless the query has first been materialized.
- **Follow-up (2026-12):** six more loops still violated this and threw every time they fired: `ArenaWeaponSystem` (every player shot, which also skipped the ability key's previous-input update), `ArenaEnemySystem` (Bomber blast, Rayer beam), `ArenaBrainSystem`, and the shared `ContactDamageSystem`, `ExplosionSystem`, `ReturnToOwnerSystem`. `SystemManager` swallowed the errors, so nothing visibly failed. Covered by `VectorCleanupRegressionTests`.

### Post-process shaders require the Windows MonoGame pipeline

- **Symptom:** A shader change could compile inconsistently in Linux or previously lead to a black game view.
- **Cause:** MonoGame effect compilation in this workspace depends on the Windows toolchain; a shader can also compile while using the wrong SpriteBatch effect contract.
- **Fix:** Presentation effects follow MonoGame's SpriteBatch template: `SpriteTexture`, a compatible sampler, `VertexShaderOutput`, and the `SpriteDrawing` technique. Validate with:

  `cmd.exe /d /c 'cd ECS-Base && dotnet build ECS-Base.csproj --no-restore --verbosity:minimal'`

- **Guardrail:** Do not introduce scanlines, animated background lines, or an unvalidated effect as a visual experiment. Build through Windows before reporting the effect as working.

### Arena presentation should remain calm and readable

- **Decision:** The arena background is a solid color. The current presentation pass is deliberately restrained: vignette and a sub-pixel chromatic fringe, with no pixelation, scanlines, or moving field lines.
- **Guardrail:** Treat visual effects as opt-in presentation polish; they must not obscure collision, aim, or enemy silhouettes.

### Player trail should be a directional exhaust, not tiles or a ribbon

- **Symptom:** A handful of square afterimages appeared during dash or every few frames while moving.
- **Cause:** The old effect spawned individual temporary square entities on a timer.
- **Fix:** `ArenaTrailSystem` records a short path of player positions. `ArenaVisualSystem` draws that path as a continuous tapered strip with restrained, time-based lateral flow. Dash increases the strip's lifetime, width, and turbulence.
- **Guardrail:** Do not substitute a static exhaust shape for a path-following motion trail. The trail must visibly bend with the player's route and evolve over time.

### Persistent meta saves must serialize component fields explicitly

- **Symptom:** Meta currency and purchases could appear to save but load as defaults after restart.
- **Cause:** `System.Text.Json` does not serialize public fields unless `IncludeFields` is enabled; ECS components intentionally use fields rather than properties.
- **Fix:** The Vector Arena profile uses `JsonSerializerOptions { IncludeFields = true }` for both writing and reading.
- **Guardrail:** Never serialize a field-based component with the default JSON options.

### Failing a story mission from inside a `ref` update was overwritten

- **Symptom:** Letting the Mission 05 meltdown timer run out could count as a win.
- **Cause:** `UpdateWatcherEvents` called `EndStoryAsFailed`, which writes the failure to the world copy of `ArenaStoryComponent`. The caller still held its older local `story` copy: `MissionComplete` also accepted the timeout, and the loop wrote the stale copy back over `Failed = true`.
- **Fix:** Mission updates that can fail return `false`; the loop calls `EndStoryAsFailed` and `continue`s (the pattern the relay already used). Timeout is no longer a completion condition.
- **Guardrail:** Never write component state from a helper while the caller holds a local copy it will `AddComponent` back. Return a result and let the owner of the copy decide.

### Settings that did nothing, and gameplay keys that could not be rebound

- **Symptom:** UI Scale, the CRT values and Music Volume changed nothing; Post Process OFF was forgotten on restart; the Unit Printer tab cycled every frame while Tab/E/Q was held.
- **Cause:** `UiScale` was saved but never read; `ApplySettings` hardcoded the filter numbers and only ran when a setting changed (not on load); there is no music; `ArenaMetaSystem._previousKeyboard` was never updated. Gameplay systems also OR-ed the "configurable" key with hardcoded WASD/Space/E/Q/Shift, so a rebind could never remove a key.
- **Fix:** `UIScaling` (HUD scales about its screen edge, menus shrink about the centre, pointer hit-tests go through `UIScaling.MenuPointer`); CRT sliders feed `PresentationFilterComponent`; settings apply on load; Music Volume removed from the menu (field kept). **2026-12-04:** procedural music exists now (`Mechanics/Audio/Music`, tracks in `VectorArena/Data/VectorMusicTracks.cs`) and the MUSIC VOLUME row is back, using the same field. Keyboard/mouse gameplay input reads `VectorControls.Map` (`Mechanics/Input/InputBindings.cs`) only.
- **Guardrail:** Any menu hit-test maps the mouse with `UIScaling.MenuPointer` first. Gameplay keys go through `VectorControls.Map`, never `Keys.X` literals. Every new setting must be applied on load, not only on change.

### Procedural music: seamless loops, one feeding thread

- **Decision (2026-12-04):** Music is synthesized at startup on worker threads into one-loop stem buffers and streamed through a single `DynamicSoundEffectInstance`.
- **Why:** Notes and delay tails that ring past the loop end are written circularly onto its start, so the loop is periodic by construction (no click at the seam; `MusicShowcase.SeamJump` measures it). The mixer only runs from `ProceduralMusicPlayer.Update` on the game thread (no `BufferNeeded` handler), with ~230 ms queued, so a slow frame doesn't starve it.
- **Guardrail:** Don't render music on the game thread, and don't add notes with random/unseeded noise (tests pin deterministic rendering). Music stays under the effects through `VectorAudioService.MusicBus`. Listen with `ECS-Base.exe vector --render-music <dir>` (writes WAVs, no window).

### A fresh checkout crashed at startup without Presentation.xnb

- **Symptom:** `ContentLoadException: Presentation.xnb` on launch in a new clone/worktree; old checkouts worked from a stale `bin/` file.
- **Cause:** `Presentation.fx` is commented out of `Content.mgcb` (it only compiles with the Windows toolchain, and Linux builds/tests build content), so nothing produces the `.xnb`.
- **Fix:** `Game1` runs without the CRT filter if the effect is missing. To get the filter, compile it on Windows: `dotnet mgcb /platform:DesktopGL /profile:Reach /outputDir:<tmp> /importer:EffectImporter /processor:EffectProcessor /build:Content\Presentation.fx` and copy the `.xnb` into `bin/Debug/net10.0/Content/`.
- **Fix (2026-12-04, proper):** the effect now lives in `Content/Shaders.mgcb`, referenced from the csproj only when `$(OS)` is `Windows_NT` (`EnableMGCBItems=false`, both .mgcb files listed explicitly). Every Windows build compiles `Presentation.xnb` from source; Linux/WSL builds and tests skip it.
- **Guardrail:** never put effects in `Content.mgcb` (Linux builds it). New shaders go in `Shaders.mgcb`. A new .mgcb file must be listed in the csproj (globbing is off).

### The game is a fixed 1280x720 frame

- **Decision:** `Game1` renders every prototype into a 1280x720 frame and, when the back buffer differs (resized window, borderless fullscreen), draws it letterboxed. `InputDevices.PointerTransform` maps real mouse pixels back into that frame; bot input is already in frame pixels. Configs must size cameras from `Game1.VirtualWidth/VirtualHeight`, not `PreferredBackBufferWidth` (which is the desktop size in fullscreen).

### Text and icons were blurry / pixelated in fullscreen

- **Symptom:** On a big screen, menu text was soft and icons (e.g. the Crossfire/Dash Shot plus) showed stair-stepped pixels.
- **Cause:** Everything was drawn into the 1280x720 frame and that image was stretched to the screen. On top of that, UI masks (64px) were point-sampled, and the font texture was DXT-compressed.
- **Fix:** `Rendering/RenderResolution` (Vector opts in): the scene target is the letterboxed output size and draw code scales its 1280x720 layout with `RenderResolution.Matrix`. `UIFonts` picks the closest of four sizes of the font (14/24/40/64pt) for how big text really is on screen; fonts are uncompressed and built from a bundled TTF (see below); icon masks are 256px, mipmapped and linearly sampled. The CRT fringe uses virtual pixels so it looks the same.
- **Guardrail:** every `SpriteBatch.Begin` in the draw path includes `RenderResolution.Matrix` (or goes through `CameraSystem.GetViewMatrix`), and draw code uses `RenderResolution.VirtualViewport`, not `Viewport.Width/Height`. A Begin without it draws a quarter-size image in the top-left corner at 1440p. Check with `tools\playtest.cmd x 30 default vector --size 2560x1440`.

### Letter spacing was wrong ("VE CTOR", "AR CADE", "CODE X")

- **Symptom:** Some letters touched and others had gaps, at every size.
- **Cause:** The spritefonts asked for the system font "Arial" with `Style` Bold. MonoGame's font processor produced bad per-glyph spacing that way. Turning `UseKerning` off was worse (spaces became zero width).
- **Fix:** The fonts are built from a bundled file, `Content/Fonts/LiberationSans-Bold.ttf` (same metrics as Arial, so layouts did not move), with `Style` Regular and kerning on.
- **Guardrail:** New spritefonts point `FontName` at a .ttf in `Content/Fonts/`, never a system name plus a synthetic style.

### Story hazard lasers never blinked and melted the player

- **Symptom:** Debris Run / Fork lasers were always on, hard to see, swung around oddly and took ~10 HP a second.
- **Cause:** `AddHazardLaser` passed `(start, end, cycleDuration, sweepSpeed, damage)` to a constructor declared `(start, end, damage, thickness, sweepSpeed, cycleDuration)`: damage 3.2, thickness 0, sweep speed 20, no cycle. The system also applied damage every frame (`damage * dt * 3`) and rebuilt the sweep angle from the already-swept end point.
- **Fix:** Named arguments; beams cycle OFF -> flickering WARNING (0.6 s) -> ON; a touch deals the beam's damage once (1 HP), grants 0.9 s i-frames and pushes the player out. `StoryStructureTests` pins the phases, the built arguments and the damage per on-window.
- **Guardrail:** Build components with several same-typed float parameters using named arguments.

### Story mission state must be data, and screen ids must be unique

- **Symptom:** Clicking STORY MODE could quit the game; the mission select ignored Enter.
- **Cause:** (1) The home menu used independent `if (confirm && MenuSelection == n)` checks: STORY moved the cursor to the resume mission, so a later check (EXIT = 4) fired in the same frame. (2) The new mission select reused front-end screen 17, which is the Controls screen (key capture ate Enter).
- **Fix:** `else if` chain on the home menu; Story screens are named constants (`ArenaStorySystem.MissionSelectScreen = 20`, `CardScreen = 21`).
- **Guardrail:** A confirm handler that changes `MenuSelection` must end the chain. Check `ArenaMetaSystem.Settings.cs` (6, 17), `ArenaStorySystem` (11, 13, 14, 20, 21) and `ArenaMetaSystem.Voltage.cs` (22, VOLTAGE tier list) before taking a screen number.

### ArenaMetaSystem launched missions inside a live query

- **Symptom:** `Error updating system ArenaMetaSystem: Collection was modified` the frame a Story mission launched (the rest of that frame's menu sync was skipped).
- **Cause:** `Update` iterated `world.Query<ArenaMetaProgressionComponent>()` live while `BeginCurrentMission` / `OpenStory` created entities.
- **Fix:** The loop snapshots the query (`.ToList()`).
- **Guardrail:** Same as "Spawn requests must snapshot before creating entities": menu handlers create entities too.

### Story tests raced on the static save store

- **Symptom:** Story tests (mission select, routes) failed at random once a second Story test class existed.
- **Cause:** `StoryProgress.Store` is static; xUnit runs test classes in parallel, so `StoryAct2Tests` swapped the store while `StoryStructureTests` was using it.
- **Fix:** Both classes are in `[Collection("StorySaveStore")]` (not run in parallel with each other).
- **Guardrail:** Any new test class that sets `StoryProgress.Store` or `StoryProgress.Campaign` joins that collection.

### The Divider's health pool shrinks as it loses segments

- **Note (2026-12-04):** `HealthPoolSystem` sums members still in the world, and `ArenaDeathSystem` removes dead segments, so the controller's `HealthPercentage` does not fall in step with damage. Story THE DIVIDER measures "half" against the health it had when it spawned. Any "boss at N%" rule for a pooled boss must do the same.

### Arcade bosses in Story sectors acted inside the 960x540 Arcade arena

- **Symptom:** (found while building Act III) a False Mind in a Story sector would telegraph and teleport into the top-left 960x540 of the map, Insect lane telegraphs were 960 px long whatever the sector, and boss minions were clamped to the Arcade arena.
- **Cause:** `ArenaBossPatternActions` clamped teleports, minion rings, edge summons and lane lengths to a hard-coded `Arena = (0, 0, 960, 540)`.
- **Fix:** Actions use the boss's `BossPatternRunnerComponent.Bounds` when set (`ArenaBossPatternActions.AreaOf`), else the Arcade arena. Story scripts spawn Arcade bosses with the sector area as bounds (`Act3Kit.SpawnBoss`); THE THRONE updates the King's bounds as the room closes.
- **Guardrail:** Boss actions never assume the Arcade arena: take the area from the runner. A Story boss built with `Rectangle.Empty` bounds (the Act I Watcher) must only use steps that do not aim or clamp (Coast).

### Story tests raced on the static save store

- **Symptom:** Story tests failed at random (a route read back as 0, a boss missing) when several Story test classes existed.
- **Cause:** `StoryProgress.Store` is static and each test class swaps it in its constructor; xUnit runs classes in parallel.
- **Guardrail:** Every test class that swaps `StoryProgress.Store` (or `StoryProgress.Campaign`) is in `[Collection("StoryProgress")]`.

### False Mind creepers drifted off their orbit after being shot

- **Symptom:** In the False Mind's first (shielded) wave, the 20 creepers moved unpredictably: once shot they slid off to one side of their ring, lunged sideways or overshot, and kept dragging off-centre for the rest of the fight; on top of that about ten of them lunged per second at random, homing, with no tell.
- **Cause:** Creepers carried a `VelocityComponent` but nothing ever reset it (their orbit wrote the position directly). Creepers are not `ArenaEnemyComponent`s, so `ArenaProjectileHitPolicy` fell back to the shared default knockback (140 px/s, decay 10) on every hit; `KnockbackSystem` adds the decaying knockback into velocity each frame, so one hit left a permanent ~400-840 px/s velocity that `CollisionSystem` integrated every frame while the orbit lerp pulled back (logged: `vel=(419, 8.7)` forever after one hit). Each further hit stacked more. Their lunges were per-creeper random timers that homed on the player.
- **Fix:** Creepers are kinematic: no `VelocityComponent` (and `ArenaBrainSystem` drops any `KnockbackComponent`). They hold evenly spaced slots on an ellipse turning at a constant rate, return to their slot at a capped 300 px/s (after a teleport or a lunge), are snapped onto their slot on the first frame, and freeze while the game is paused/suspended. Lunges are scheduled by the body: every .55 s the ready creeper nearest the player (within 300 px) winds up .4 s (`AttackWindupComponent` glow + lane telegraph, direction locked), then dashes straight. Covered by `FalseMindTests`.
- **Guardrail:** An entity whose system writes its position directly must not carry a `VelocityComponent` (or must zero it every frame): the shared knockback/integration path will otherwise move it. Minion attacks get a wind-up and a locked direction, never random timers that home.

### HUD and menu text: hierarchy, not separators; prompts from one helper (2026-12-04)

- **Symptom (playtest):** no ability recharge readout; the story radio box covered the loadout cards; every label was a run-on "A // B // C" line ("RT // PRIMARY", "OBJECTIVE // ESCORT THE COURIER // ROUTE 1% // ... // SHIPS: ^^^"); gamepad labels (RT/LT/RB) on keyboard; weapon enum names ("SpreadShot") on the loadout; mission title card icons over its text.
- **Fix:** cards are `UILoadoutDisplayComponent` with a keycap, a slot label, the name and a recharge readout (`UICooldownReadout`: veil + seconds + READY pulse, steady with Reduced Flashing; a compact DASH card). Story HUD pieces are shared components (`UIDialogueBoxComponent`, `UIObjectivePanelComponent`, `UITitleCardComponent`, `UIAlertTagComponent`) drawn by `UIOverlayPanelSystem`; mission scripts return a structured `MissionObjective` (title + up to three bars/counters/notes) instead of a string. Prompts go through `UIKeyHints` (menus: ENTER/ESC or A/B) and `VectorPrompts` (HUD: the bound key or the fixed pad button), switched by `InputDeviceTracker` (last device used).
- **Also fixed on the way:** arcade loadout meta cards were drawn 39 px left of their mouse hit-test (now both read `UIMenuGeometry.LoadoutMeta`); the TRANSMISSION LOST right button answered as the left one (overlapping hit-tests); a gamepad could not leave the arcade results to the main menu (B now does).
- **Guardrails:** no "//" in user-facing strings (`HudTests` scans `Mechanics/VectorArena` and `Mechanics/UI`; boss recipe names keep "NAME // PHASE" as data and the HUD splits it). Inline hints like "[ENTER / A] SELECT" are a `UIKeyHint[]` row, never text. HUD rectangles live in `VectorHudLayout`; UI scale grows each piece about its own screen edge/corner (third of the screen its centre is in), so keep pieces that must not touch in the same anchor band and separated at scale 1 (`HudTests` checks 0.8, 1.0, 1.3). Menu rectangles live in `UIMenuGeometry` and both the drawer and the hit-test (and the playtest bot) use them.

### The sandbox menu stayed on screen after leaving the sandbox; pause > MAIN MENU kept the run (2026-12-04)

- **Symptom:** The sandbox tools panel stayed drawn over the home screen after pause > MAIN MENU, over the pause box, and came back with the next run; LAUNCH after pause > MAIN MENU resumed the abandoned Arcade run (same score, damage and enemies; it could open straight onto GAME OVER).
- **Cause:** `ArenaDebugSandboxComponent.Active/MenuOpen` were only cleared by a full restart, and the menu's `Visible` was just `Active && MenuOpen`. The pause MAIN MENU action only set `HomeOpen = true`; nothing reset the run.
- **Fix:** The sandbox menu shows (and takes input) only over live sandbox play (`ArenaDebugSystem.IsSandboxMenuAllowed`: not home, paused, game over or level-up); opening the home screen for real ends the sandbox (`LeaveIfHome`; Settings from pause is a visit). Pause > MAIN MENU in Arcade calls `ArenaRestartSystem.RequestMainMenu()` (fresh world, like GAME OVER > MAIN MENU). `UiPassScreenTests` covers both.
- **Guardrail:** An overlay's `Visible` must depend on the state it overlays, not only on its own flag. "Back to menu" from a run must end the run.

### Text measured at one scale and drawn at another overflowed its box (2026-12-04)

- **Symptom:** Unit Printer descriptions ran past the inspector's right edge; small copy elsewhere wrapped too late.
- **Cause:** `DrawText` snaps scales to eighths (min .68), but wrapping/fitting measured with the raw scale (.82 measured, .875 drawn).
- **Fix:** `UIOverlayPanelSystem.TextScale` is applied by `WrapLines`, `DrawWrappedText(Left)` and `DrawFittedText` before measuring.
- **Guardrail:** Measure text for layout with `TextScale(scale)`; never with a scale `DrawText` will round.

### Menu geometry and hit-tests (2026-12-04 UI pass)

- Level-up cards (`UIMenuGeometry.LevelUpCard`), grids (`GridCard`, also the Codex and sandbox hit-tests), the sandbox panel (`SandboxPanel`, clear of the HUD) and the scrolling upgrade table (`UpgradeTable*`, the sandbox hit-test ignored the scroll) are shared by drawing and hit-testing. Hover selects only when the pointer moves on screens that open over gameplay or scroll (a resting cursor must not fight the keys). Level-up clicks go through `UIClickGate`: a held fire button released over a card never picks it.

### Boss timing tests failed now and then (2026-12-04)

- **Symptom:** `BossMigrationTests.StoryWatcher_KeepsItsOwnDashChain` and `HardWatchers_OneShootsOneRays_SecondChainOffset` (and once `HardDivider_BroodCadence_OutsideBossHealth`) failed about one full-suite run in four: one event 2-6 frames late, then the old spacing again (`event 4 (0:dash) at frame 166, expected 160 + 1`). `FalseMind_CreepersDead_SwitchesToClonePhase` failed about one run in ten even alone.
- **Cause:** (1) The pause flag was a static (`ArenaPauseSystem._isPaused`). `ArenaEnemyAi.IsSuspended` reads it, so when a UI/tutorial test paused *its* world, every boss test running in parallel lost a few frames of `BossPatternSystem` / `PeriodicBossActionSystem`. A late event with unchanged spacing is that signature, not jitter. (2) Boss rolls (step jitter, teleport spots, clone cell, minion rings) used `Random.Shared`; some rolls put the False Mind's clone markers closer than the test's range.
- **Fix:** Pause state is per world (`ArenaPauseSystem.SetPaused(world, bool)`). `Core/WorldRandom` gives each world its own random source; boss patterns/actions/factory, the Chorus, spawn spots and Story mission rolls use it, and `BossMigrationTests` seeds its worlds (`WorldRandom.Seed`). 15 full-suite runs in a row: only the 4 known failures.
- **Guardrail:** No mutable statics for gameplay state that a `World` method reads (tests run worlds in parallel; a restart makes a new world). Gameplay randomness goes through `WorldRandom.Get(world)`, never `Random.Shared`.

### Sandbox tools: state on the component, applied every frame (2026-12-04)

- **Note:** The sandbox toggles (INVINCIBLE, NO COOLDOWNS, FREEZE ENEMIES, HARD MODE, spawn options) live on `ArenaDebugSandboxComponent`; `ArenaSandboxTools.Apply` pushes them into the world every frame (player `StatsComponent.InvulnerableOverride`, `CooldownOverride`, parked enemy velocities) and undoes them when the sandbox is not active, so the menu rows, the HUD chips and the world cannot disagree, and leaving the sandbox (`LeaveIfHome` -> `ResetTools`) clears everything. Freezing goes through `ArenaEnemyAi.IsSuspended` (the gate every shared AI/attack system already takes; `TargetedAttackSystem` and `PatternAttackSystem` now take it too, so shooters also hold fire over the home screen and game over).
- **Guardrails:** A debug override never writes the flag its owner system manages (`IsInvulnerable` belongs to i-frames/shields; the sandbox uses `InvulnerableOverride`). Sandbox Hard Mode never writes the meta save (and since 2026-12-05 starts OFF, see the Hard Mode loop entry). Placing at the cursor stops on DEL / B, never Backspace (the dev build restarts the world on Backspace when no menu is open). The sandbox HUD chips stay left of the boss header and wrap (`UIStatusTagRowComponent.MaxWidth`, `SandboxTests.HudChips_WrapClearOfTheBossHeader`).

### The Codex showed everything and duplicated stats by hand (2026-12-04)

- **Symptom:** Three one-line pages (Enemies, Weapons, Abilities) listing every entry whether met or not, with hand-typed descriptions that could drift from the real numbers.
- **Fix:** Generic `Mechanics/Codex` (book, `CodexLog` with discovered/viewed ids and per-entry counters, `CodexCompletion`, versioned JSON with memory and `SafeSaveFile` stores, `CodexSubjectComponent` / `CodexObserverComponent` / `CodexTrackingSystem`). VECTOR content in `VectorArena/Codex` (seven pages; stats read from archetypes, enemy recipes spawned on a scratch world, boss recipes, loadout definitions and named tuning constants). Save: `vector_codex.json`, never `ArenaMetaProgressionComponent`. Screens 7 (hub) and 8 (page; 9/10 are legacy ids that still show a page) drawn from `UICodexViewComponent`, rectangles in `UICodexGeometry`.
- **Guardrails:** `VectorCodex.Store` is an in-memory store until `VectorArenaConfig.Initialize` calls `UseGameSave()`, so tests never write `vector_codex.json` (`CodexTests` checks it). Codex ids are save keys (`enemy.chaser`, `boss.false-mind`...): never rename one. New enemies/bosses/weapons/abilities/upgrades need no codex code beyond flavour text: entries come from the enums, and `CodexTests` fails if one has no entry. Show numbers by reading the constant the game uses; if a number is a literal in a system, name it first. `CodexTrackingSystem` must run after damage and before `ArenaDeathSystem` removes bodies.

### Hard Mode was a loadout switch instead of the second boss loop (2026-12-05)

- **Symptom:** Arcade Hard Mode was a "HARD MODE: ON/OFF" row on the loadout (bottom-right), saved in the meta save, which also made waves 1.5x and score x1.5. After the wave-25 Insect the rotation simply repeated the NORMAL bosses (Watcher again at 30). The intended design: Hard Mode starts by itself once the first pass of bosses is beaten, and the repeated bosses come back as their HARD MODE variants.
- **Cause:** The hard variants (`ArenaBossRecipes`, `ArenaBossSystem.SpawnWatchers/SpawnDivider/SpawnFalseMind`, King/Insect `hard` recipes) were wired to a toggle (`ArenaHardMode.IsActive` = meta.HardMode) rather than to the wave rotation.
- **Fix:** `ArenaBossSystem.LoopForWave(wave)` (0-based pass through the 5-boss rotation; wave 30 opens loop 1). `ArenaHardMode.BossesHardAtWave` = loop >= 1, or VOLTAGE 5 (HARD BOSSES: hard from the first loop), never in Story; in the sandbox its own HARD MODE BOSSES toggle decides (starts OFF). When the wave-25 boss is defeated, `ArenaRunComponent.HardLoopReached` is set and a title-card banner "HARD MODE / THE BOSSES RETURN" shows for 4.5 s (`ArenaHardLoopBannerComponent`, fed by `ArenaHudSystem`); the HUD tag and the game-over header say HARD MODE from then on (`ArenaHardMode.InHardLoop`). The loadout row, its confirm/navigation/hit-test code, `UIMenuGeometry.LoadoutToggle` and the wave/score multipliers are gone. The VOLTAGE selector became loadout entry 10 and moved to the centre, between the module row and BEGIN ENDLESS RUN. Codex hard kills: any HARD MODE boss killed outside Story (`ArenaHardMode.CreditsHardKills`). `hardboss-<kind>` warps to the boss's loop-2 wave. Scenario `bosshp:F` starts bosses at a share of their health (film the Insect dying: `wave:25/bosshp:0.03`). Tests: `HardLoopTests`.
- **Guardrails:** `ArenaMetaProgressionComponent.HardMode` stays in the save (format pinned by `MetaEconomyTests`), loaded and written unchanged, read by nothing. Never decide boss variants from a saved setting: ask `ArenaHardMode.BossesHardAtWave(world, wave)`.

### REWRITE allies were mobbed by every enemy in the arena (2026-12-06)

- **Symptom:** Rewritten Chasers/Sprayers died 2-4 s after the rewrite; three rewritten Sweeper pairs fenced off the arena.
- **Cause:** `TargetSelectionSystem` picks the closest target of the desired faction, and an ally is almost always closer to an enemy than the player, so every enemy turned on it. Ramming a Tank traded 1 for 2 every half second, and allies chased straight through enemy Sweeper lanes (more than half of their damage in footage). The cap counted conversion groups, so a Sweeper pair cost one slot.
- **Fix:** Generic `AI/SecondaryTargetComponent` (seekers only pick it when it hunts them or is within `NoticeRange`; fallback when nothing else is left), added to allies with `ArenaRewriteTuning.AllyNoticeRange` 90. `ConversionRoster.OverCap` counts units (a Sweeper pair takes 2 of 3 slots). Allies: health floor 9, body damage taken x0.5, enemy beam damage x0.3 (generic `Combat/BeamDamageTakenComponent`), hit i-frames 0.4 s. Footage: Sprayer 9.0 s, Shooter 9.2 s, Chaser 6.6 s, Tank 9-15 s (most replaced by the cap before dying). Tests `RewriteTests`.
- **Guardrail:** Anything summoned or converted onto the player's side should get a `SecondaryTargetComponent`, or every enemy will treat it as the player.

### ECHO's finishing channel locked onto its own Seekers (2026-12-12)

- **Symptom:** In M8, holding REWRITE next to the pinned ECHO channelled one of the Seekers it calls at 50% instead (found by `StoryAct2RewriteTests.Echo_IsPinnedAtZero_AndOnlyAFullChannelFreesIt`).
- **Cause:** `ChannelSystem` locks the nearest valid candidate, and the Seekers spawn in a ring round ECHO, often nearer to the player than ECHO's centre.
- **Fix:** `ArenaRewrite.Candidates` returns only pinned bosses (`RewriteFinish.CanFinish`) when one is within `ArenaRewriteTuning.Range`; the prompt follows the same list.
- **Guardrail:** Any objective channel target that sits among adds (the Chorus finish next) must take priority in the candidate list, not rely on distance.

### The Chorus finish could not be held: the ship was shoved out of channel range (2026-12-12)

- **Symptom:** In M15 the pinned Chorus core needs a 5 s REWRITE, but the channel kept cancelling (bot log: target 136-147 px away, break range 130). Leftover CHOIR ghost cores also hit the ship and looked like the core.
- **Cause:** The finish phase kept the CHOIR shockwave, whose ring knocks the ship back; CHOIR's shockwaves and ghost cores outlived the pin; flying straight into the big core also knocked the ship off on contact.
- **Fix:** The PINNED phase is slow aimed 3-shot fans only (no shockwave); on the pin, `ChorusMission` removes shockwave rings and shatters the ghost cores. The bot stands off big targets (radius + 40 px).
- **Guardrail:** Any long finishing channel: nothing in the finish phase may displace the player, and the pin must clear displacing leftovers from the previous phase.

### Throne guards could never be rewritten (2026-12-12)

- **Symptom:** In M14 holding REWRITE beside a guard always rewrote the shape it was guarding.
- **Cause:** Guards are Shielders (`EscortAllyComponent.GuardInFront`), so the guarded shape always sits nearer the ship, and `ChannelSystem` locks the nearest candidate.
- **Fix:** `ArenaRewrite.Candidates` puts throne guards in reach right after pinned bosses (the prompt follows).
- **Guardrail:** A rewrite objective that escorts or is escorted needs candidate priority, not distance.

### Dig: the grapple hung the player under the ceiling forever (2026-12-12)

- **Symptom:** Grappling straight up into a roof, the player stuck under it, rope attached, until they jumped (feel bot footage, beat 6). The old autoplay bot never jumps while attached.
- **Cause:** The old grapple pulled at a fixed speed and only let go within 2 px of the anchor, but the anchor is inside the roof and the hitbox stops 5+ px from it (half the body height), so it never got that close.
- **Fix:** The grapple is a rope (`DigPlayerMotion.StepRope`: gravity, swing, reel to `GrappleMinLength`); it lets go with a hop once reeled in and within `GrappleMinLength + 3` px, or when its anchor cell is dug away.
- **Guardrail:** Any "arrived" check toward a point inside terrain must allow for the body's half-size, never a fixed couple of pixels.

### Dig: one-frame jump taps became tiny hops (2026-12-12)

- **Symptom:** After the variable jump height, the autoplay bots barely left the ground.
- **Cause:** Bots tapped Space for one frame; releasing jump while rising now cuts the jump.
- **Fix:** Dig bots hold jump for 0.3 s (`DigPlaytestBot.Jump`, `DigFeelBot`).
- **Guardrail:** Bot input for a held action (jump, dig) must hold, not tap.

### Dig: the shift bot regressed to one-frame jump taps (2026-12-13)

- **Symptom:** The shift footage bot got stuck on lips in STONE CAVERNS.
- **Cause:** `DigPlaytestBot.Shift.cs` tapped Space again and returned before the main step's held-jump line ran.
- **Fix:** The shift step uses `Jump(time)` and holds Space itself while `_jumpHoldUntil` runs.
- **Guardrail:** Every bot step that returns early must apply the held-input timers it relies on.

### Dig: short drops on the shift route chipped the player to death (2026-12-13)

- **Symptom:** A default-bot shift died to "a long fall" in TOPSOIL level 1 within 9 s.
- **Cause:** Any drop of 41 px or more cost 1 HP, and the guaranteed route's straight drops are 90-214 px (median ~100), several per level.
- **Fix:** `DigRunRules.FallDamage`: free under 96 px (half a room), 1 HP up to 271 px, +1 HP per further 176 px (a room). `DigShiftTests` checks every estimated route drop costs at most 1 HP over 120 levels.
- **Guardrail:** Fall rules are judged against the measured route drops (`DigLevelSolver.EstimateRoute(...).LongestDrop`), not against a single jump.

### Dig ore pockets were recounted only once (never mined out)

- **Symptom:** A pocket's hint value never went down while mining, and a pocket never counted as mined out, so hints kept pointing at an emptied vein.
- **Cause:** `DigCritterSystem.StepPockets` counted `RecountTimer` down on a copy of the struct and `continue`d without writing it back, so the timer stayed above 0 forever after the first recount.
- **Fix (2026-12-13):** write the component back before `continue`; the recount also stores `ValueLeft` (live gold value, `DigBiomes.At` prices) and `ValueStart`. `DigClarityTests.PocketHint_*` checks the value drops and the hint moves on to the next pocket.
- **Guardrail:** Struct components: every early `continue` after a field change still needs `world.AddComponent(e, c)`.

### Rotated ship hulls warped when they squashed and stretched (2026-12-14)

- **Symptom:** The user found the movement squash/stretch "off" on the DAILY footage's ANCHOR (a hexagon): it looked sheared, while the same effect on VECTOR's rectangle looked right.
- **Cause:** `ArenaVisualSystem` stretched the player by scaling `DisplaySize` along the dominant screen axis. VECTOR's square is never rotated, so that is a clean rectangle stretch. The other ships are silhouettes rotated to the aim (`DrawShip`), and a sprite's scale is applied in its own frame before rotation: the screen-axis stretch landed on the ship's local axes, so a ship aiming diagonally stretched diagonally whatever way it moved, and unevenly across the hexagon.
- **Fix:** Generic `Rendering/SquashStretch` (rotate the motion axis onto X, scale (1+s, 1/(1+s)), rotate back: area kept). Ships other than VECTOR step `ArenaHullStretch` (axis follows the velocity as a line, spring 240/17 for a short springy settle, amount per hull `ArenaShipDefinition.StretchAmount`) and `DrawShip` reopens the batch for that one ship with the stretch about its centre on top of the view matrix. VECTOR keeps its original screen-axis stretch. `ShipStretchTests`.
- **Guardrail:** Never stretch a rotated sprite through its width/height to follow motion: a SpriteBatch scale is in the sprite's frame. Use a batch transform (`SquashStretch.TransformAbout`) or a mesh.

## Repository hygiene

- `Content/bin/DesktopGL/Content/Default.xnb` is generated output. Do not stage it with source changes.
- The Git repository is the nested `ECS-Base/` directory. Use its path explicitly for Git commands.

### Sandbox deaths paid CORE and set the best score

- **Symptom:** CORE piled up far past anything there was to buy (a real save had 2,288 CORE with every module owned); BEST could come from a sandbox session.
- **Cause:** `ArenaMetaSystem`'s game-over reward block only excluded Story. A sandbox death is an Arcade game over, so it paid `2 + wave + kills/8 + peak/10` (the sandbox WAVE tool goes to 99) and wrote BEST.
- **Fix (2026-12-04):** `ArenaVoltageRun.SettleRun` owns the run-end payout. A run is unranked while the sandbox is active, and `ArenaRunComponent.Unranked` keeps it unranked after the sandbox closes: no CORE, no BEST, no VOLTAGE unlock (`ArcadeEconomyTests`).
- **Guardrail:** Any new reward/record path goes through `SettleRun` / `ArenaVoltageRun.IsUnranked`, never straight to `meta.Currency`.

### Sandbox panel covered the HUD loadout cards at large UI scales

- **Symptom:** At UI scale 1.2-1.3 the sandbox menu's bottom edge sat over the HUD weapon/ability cards; the 13-card weapon and ability pages (3 columns) cut descriptions off mid-word.
- **Cause:** The HUD grows about the screen edge above scale 1 (cards' top reaches y 569 at 1.3) while menus never grow, and `UIMenuGeometry.SandboxPanel` ran to y 590. The loadout grids used 3 columns, so 13 cards made 84 px rows.
- **Fix (2026-12-13):** `SandboxPanel` height 500 (bottom 560), loadout pages use `UIMenuGeometry.SandboxLoadoutColumns` (5), grid card details are fitted to the lines that fit (`UIMenuGeometry.LinesThatFit`, ellipsis). `ChallengeTests.SandboxPanel_ClearsTheHud_AtEveryUiScale_AndItsGridsFit` checks every scale step.
- **Guardrail:** New panels over live play are checked against `UIScaling.HudRect` of the HUD cards at UIScaling.Min..Max, not only at scale 1.

### Arcade challenges never count in unranked runs

- **Rule (2026-12-13):** `ArenaChallengeSystem` only advances challenge counters while `ArenaVoltageRun.IsUnranked` is false (sandbox active or ever opened this run). Any new challenge counter goes through that system's `Observe`, never from sandbox tools.

### Arcade modes: one payout path, one mode per run (2026-12-13)

- **Rule:** ARCADE / DAILY / BOSS RUSH / BLITZ rules are a table (`Data/ArenaModes.cs`); the run's mode is an `ArenaModeRunComponent` on the run entity, set by `ArenaModeRun.Begin` (BEGIN) or `Ensure` (a restart straight into play, called from `ArenaVoltageRun.EnsureTier`). Story and the sandbox never get one and play ARCADE rules. CORE and records still go only through `ArenaVoltageRun.SettleRun` (the mode's `CoreScale`, DAILY practice and the sandbox pay nothing). Only ARCADE clears VOLTAGE tiers; challenges count only in modes with `CountsChallenges` (ARCADE, a ranked DAILY).
- **Guardrails:** a DAILY draws each kind of roll from its own seeded stream (`RunModes/Data/RunStreams`: "waves", "upgrades"), never from `WorldRandom` alone, or what the player does would shift what comes next. The day's ranked attempt is used (and saved) when the run starts, not when it ends, so quitting cannot buy a retry. A run ended by a mode rule (`ArenaModeRun.Finish`: TIME UP, BOSS RUSH CLEAR) is a game over without a death: results code must not assume a defeat record. BOSS RUSH banks its score in `ArenaModeSystem` after `ArenaRunSystem` has scored the frame, so it writes `run.Score` itself (the last boss ends the run that frame).

### Dig: the suit pips ran off the ID tag plate with a big HP pool (2026-12-14)
- **Symptom:** with `hp:40` (or any max past ~12) the HUD's SUIT pips overflowed the plate across the top of the screen.
- **Cause:** `DigHudRenderer.IdTag` clamped the pip width to at least 6 px and drew one pip per HP with no limit.
- **Fix:** `Ui/DigMeterLayout` + `DigUiPainter.Meter`: pips up to 12 while they stay >= 8 px, otherwise a segmented bar (a tick every 1/2/5/10... HP) with "hp/max" beside it. Used by all three HUD looks.
- **Guardrail:** `DigUiTests.SuitMeterStaysInsideItsSlotForAnyMaximum` checks every rectangle for max 1..999 in each HUD's meter slot. Any new count row goes through `Meter` or `FitScale`.

### NEEDLE and PRISM icons looked stretched on the ships screen

- **Symptom (2026-12-14):** On SHIPS (and the loadout's ship card) NEEDLE and PRISM looked pulled upward next to the other ships.
- **Cause:** Not a non-uniform scale: every outline draw already used one scale for both axes. The outlines themselves were slivers: NEEDLE 0.68 wide by 1.92 tall, PRISM 1.32 by 1.88, while VECTOR, ECHO, ANCHOR and TETHER fill their [-1, 1] box both ways, so the two read as stretched. PRISM was also off-centre (its bounds were not centred on 0).
- **Fix:** New NEEDLE (long nose, swept fins, split tail) and PRISM (point-up cut gem) outlines with natural proportions (also the in-game silhouettes, which use the same outline). Every outline icon is drawn through `UI/Systems/UIOutlineFit.Fit` (centred on its bounds, one scale, longer side = 2). `UiVariantTests.ShipOutlines_AreNotSlivers` keeps every ship's height/width within 0.75-1.6, `OutlineFit_KeepsTheAspectRatio_AndCentresTheShape` pins the fit.
- **Guardrail:** Draw outline icons with one scale for both axes (`UIOutlineFit`), never fitted to a rectangle per axis; check a new ship outline's aspect against the others.

### Dig: additive overlays multiply by alpha (ore glimmer looked like nothing)

- **Symptom (2026-12-14):** the new ore glimmer in `DigGlowRenderSystem` was invisible in footage although it drew.
- **Cause:** that batch uses `BlendState.Additive` (source factor = source alpha), so `color * 0.4f` scales RGB by 0.4 twice (0.16).
- **Fix:** keep alpha 255 and scale the RGB (`new Color(r*k, g*k, b*k, 255)`). Existing `Glow(..., color * a)` calls are tuned with the squared factor already; leave them.
- **Guardrail:** for additive pixel-art overlays pick the strength on the RGB, not the alpha.

### Dig: ore values and new ore cells go through the ore table

- **Rule (2026-12-14):** what a mined cell pays comes from `Data/DigOres.GoldValue/IronValue` (gold, iron, the biome signature ores COPPER/COBALT/EMBERITE, gem, crystal); never re-list `Gold/Gem/Crystal` checks by hand (digging, pocket value, critter pocket counts, bots). New ore = a row in `DigOres` + a `DigCellType` appended at the end (cell ids are the level format) + a 16x16 frame in `Content/Dig/Art/ores.aseprite`.
- **Art loading:** Dig's Aseprite PNGs are plain files next to the exe (`Content/Dig/Art/*.png`, csproj `None Update ... CopyToOutputDirectory`), loaded by `DigArtAssets.EnsureLoaded` from the styled renderer. Logic never reads them; without them (tests) styles fall back to the procedural look.

### Side prototypes threw "Collection was modified" every few frames (2026-12-14)

- **Symptom:** The first footage bots for `platform`/`topdown`/`pikmin`/`hike` logged `Error updating system ... Collection was modified` from SwordSystem, ProjectileSystem, DeathDespawnSystem, BombSystem, EnemyAISystem (top-down), SquadLeaderSystem and MinionCombatSystem (Pikmin), HikeParticleSystem and GroundPoundSystem (Hike). Because SystemManager swallows the exception, the rest of that system's frame was skipped (e.g. a ground pound that smashed a crate never cleared its slam state).
- **Cause:** Those loops created or removed entities (sword swings, arrows, bombs, enemy shots, despawns, plucked sprouts, souls, glide contrails, smashed crates) while enumerating a live `world.Query`/`GetEntities`.
- **Fix:** `.ToList()` on each of those loops; no behaviour change otherwise.
- **Guardrail:** Same rule as before: snapshot the query before spawning or removing inside it. Autoplay any prototype you touch and grep stdout for `Error updating system`.

### Dark flash: one black/dark frame on every game over, level-up and Story FAILED / debrief (2026-12-15)

- **Symptom:** The user saw "black and darkness spamming" now and then, once at an Arcade game over and once in a Story mission (while trying fullscreen). Autoplay at 1920x1080 caught it: the frame a screen opens shows only the near-opaque menu backdrop over the arena, no HUD and no menu (`media/before-gameover-2-dark-frame.png` in the vector-flicker worktree); the menu appears the next frame. It happened on every game over and every level-up, so several level-ups in a row read as flashing. Not fullscreen-specific.
- **Cause:** Update-order lag. `ArenaMetaSystem` (front end, results card) and `ArenaProgressionSystem` (level-up cards) sync their menu components early in the pipeline, but the screens are opened later in the same update: game over by `ArenaCombatSystem` / `ArenaModeRun`, level-up by XP pickups, Story FAILED / debrief by `ArenaStorySystem`. `ArenaMenuScreenSystem` (backdrop) and the HUD read the raw state (`IsGameOver`, `IsUpgradeOpen`, `HomeOpen`) in that frame's Draw, the menus only in the next.
- **Fix:** `ArenaViewSyncSystem` runs last in the Vector update and re-syncs both systems' menus when the screen state changed since their early pass (`SyncViewsIfChanged`; the Arcade run is settled first so the card never shows +0 CORE). Also: `Game1.Restart` no longer calls `Initialize()` / MonoGame's `base.Initialize()`, which re-applied the screen mode (SDL window size, position, fullscreen) on every world rebuild (NEW RUN, MAIN MENU); it now rebuilds the world and calls `LoadContent()` only.
- **Guardrail:** A system that opens a screen after the menu systems have run must not leave the backdrop and the menu a frame apart: keep `ArenaViewSyncSystem` the last update system (DarkFlashTests pins it). Check transitions with per-frame luma (`--fps 60`, ffmpeg `signalstats` YAVG): a one-frame dip at a screen change is this bug. Display trail for real-screen sightings: with DevMode on, `Rendering/DisplayDiagnostics` appends back buffer / scene target sizes, fullscreen and resize changes, focus, restarts and darkness on/off to `debug.txt` (`[display ...]` lines).
### A rewritten Charger turned green (2026-12-15)

- **Symptom:** In Arcade/BLITZ one REWRITE ally was green while every other ally had the dark ally core with a cyan outline.
- **Cause:** `ArenaEnemyTellSystem` repaints every `LeapAttackComponent` body each frame: wind-up pale, else Charger orange when the entity's `ArenaEnemyComponent.Role` is Charger, else the Divider worm's green. A rewrite removes `ArenaEnemyComponent` but keeps the lunge, so a rewritten Charger fell through to the worm green (and it runs after `ArenaRewriteSystem`, so it overwrote the ally flash too).
- **Fix:** The tell painter skips rewritten allies during the conversion flash and afterwards paints the ally core (a cyan glow while a lunge winds up); armed fuses on allies are left alone too.
- **Guardrail:** Presentation that keys colours on the enemy role must check `ArenaRewrittenComponent` first (the role component is gone on allies). `RewriteTests.RewrittenCharger_KeepsTheAllyLook_NotTheWormGreen`.

### The Story loadout showed Arcade gear the mission would not launch with (2026-12-15)

- **Symptom:** BURST SHOT equipped in Arcade showed on the Story loadout, but the mission started with two SINGLE SHOTs.
- **Cause:** Arcade and Story share `meta.PrimaryWeapon/SecondaryWeapon/Ability`. The Story loadout drew them raw; `ArenaStorySystem.ConfigureMissionLoadout` swapped anything not printed in Story (Arcade-only gear, or unprinted) for printer slot 0 in both weapon slots.
- **Fix:** One resolver, `ArenaMetaSystem.StoryEffectiveLoadout` (printed gear kept; primary falls back to SINGLE SHOT, secondary to the first printed weapon that is not the primary, ability to BOMB), used by both the Story loadout screen and the mission spawn. The slot's line says "<ARCADE PICK> isn't printed in Story: this flies instead." Arcade's own picks in the save are untouched. Ships already agreed (both read `ArenaShipProgress.Selected`).
- **Guardrail:** Anything the Story loadout shows must come from the same function the spawn uses. `StoryStructureTests.StoryLoadout_ShowsExactlyTheKitTheMissionLaunchesWith`.
### Dig: iron showed green in the HUD and vanished on DEEP rock (2026-12-15)
- **Symptom:** the HUD iron icon/number were green (an old UI colour) while iron ore is rust; rust iron nuggets melted into DEEP's red basalt.
- **Fix:** `DigUiPalette.Iron` = `DigOres.Iron.Light` (one source of truth). DEEP iron gets a dark outline in the host rock, steel-lifted nuggets (`CarvedDigArtStyle.Ore`) and a steel glimmer (`DigGlowRenderSystem.DrawOreGlimmer`).
- **Guardrail:** UI colours for an ore come from the ore table; when a biome's rock shares an ore's hue, fix the contrast in that biome's shading, not the ore's table colour.

### Fullscreen glitch: half the screen black along a diagonal, "fracturing" blocks (2026-12-15, open: our frames proven clean)
- **Symptom:** In borderless fullscreen only (2560x1440), now and then half of the picture goes black along a diagonal, with blocky "fracturing". Seen in VECTOR (once at an Arcade game over, once in a Story mission) and in DIG right after pressing F11. Not the one-frame menu backdrop of "Dark flash" above.
- **What is proven:** It is not in our draw path. The fullscreen-only difference in our code is the scene render target (windowed DIG and CRT-off VECTOR draw straight to the back buffer; fullscreen draws into a 2560x1440 target and blits it as ONE two-triangle quad, which is why a broken frame splits on the diagonal). Hidden autoplay recordings through that same target path (DIG `abandon` with restarts at 2560x1440 60 fps, VECTOR game over and the DARK SECTOR mission at 1920x1080) were scanned frame by frame (`A:\tmp\vector-wt\vector-glitch\scripts\framescan.py`: half-black diagonal or sudden-dip test): 0 bad frames out of 3301. The target is cleared after every SetRenderTarget, never recreated mid-frame, and MonoGame 3.8.1 DesktopGL defers GL deletes of finalized textures to Present (`_disposeNextFrame`), so the restart leaks cannot free a texture in use. Vsync is real vsync (`SynchronizeWithVerticalRetrace` -> PresentInterval.One -> swap interval 1, read from the IL), not adaptive.
- **Likely cause (not provable here):** presentation of a topmost SDL fullscreen-desktop OpenGL window on Windows (driver/DWM "independent flip" promotion and its transitions), which shows an incomplete or uninitialised buffer; the frame being presented is the two-triangle blit, hence the diagonal. Mode switches and hitches (F11, world restarts at game over / mission start) are when it shows.
- **Changes:** (1) fullscreen sizes the back buffer to the monitor the window is on (SDL display bounds, `Rendering/WindowDisplay`), not always the primary display, and re-syncs the back buffer to the window whenever they disagree while fullscreen (before, a fullscreen resize was ignored and a second monitor of another size got a mis-sized back buffer); (2) `--borderless-window` launch flag = `FullscreenStyle.BorderlessWindow` (a plain borderless window over the monitor, no SDL fullscreen flag, not topmost) to A/B the present path; (3) dev `[display]` trail now logs frame hitches over 100 ms with gen-2 GC count and whether a world restart caused it; (4) Presentation.fx no longer normalizes a zero vector (NaN at the centre pixel).
- **Guardrail / next step:** On the next sighting, read the `[display ...]` lines in debug.txt (hitch / restart / fullscreen lines just before it). If it keeps happening with the default style, try `ECS-Base.exe vector --borderless-window`; if that cures it, make it the default. Any new render target must be cleared right after SetRenderTarget and only resized between frames (Game1.EnsureSceneTarget). Tests `FullscreenDisplayTests`.

### Cursor confinement (2026-12-15)
- **Request:** the mouse should stay in the game window while playing (twin-stick aim flicks clicked the desktop / second monitor).
- **Implementation:** shared `Mechanics/Input/CursorConfinement` (rule + SDL2 `SDL_SetWindowGrab` backend on `Window.Handle`), driven by `Game1.UpdateCursorConfinement` every update. Confined only while the window is focused AND live play is running (`Game1.CursorGameplayActive`; Vector = no blocking UI and not paused, Dig = `DigFlowSystem.BlocksGameplay`) AND (fullscreen OR the windowed setting: Vector Settings > INPUT > CONFINE MOUSE, `VectorSettingsData.ConfineMouse`, default on; Dig always on). Released on Deactivated (alt-tab), menus/pause, restart until the config's gate says play again, and OnExiting. Never touches the real cursor under autoplay or when `InputDevices.Override` is set. Grab only limits movement: positions stay window pixels, so Letterbox/RenderResolution pointer mapping is unchanged.
- **Guardrail:** never confine without a release path; new full-screen menus must block gameplay (UIScreenComponent / UIModalStateComponent) or the prototype's gate, so the cursor is free there. Settings now has 15 rows (top 70, row 28). Tests `CursorConfinementTests`.
### Dig: the mouse wheel zoomed the title screen's map (2026-12-15)
- **Symptom:** on the title the live map behind the menu zoomed in and out with the wheel (the user found it odd).
- **Cause:** `DigCameraSystem` only disabled the wheel through `UIStateUtils.IsGameplayBlocked` (modal components); the title world has no modals, so the wheel stayed live on menus.
- **Fix:** the wheel is enabled only when `DigFlowSystem.BlocksGameplay` is false (no title/hub/summary/pause/perk pick); the title camera is a fixed-zoom cutaway (`DigCameraSystem.Cutaway`, whole-step zoom, slow scroll) that never reads the wheel.
- **Guardrail:** menu screens decide camera input through `DigFlowSystem.BlocksGameplay`, not the UI modal list. `DigFrontTests.TitleCamera_IsAFixedZoomCutaway_TheWheelNeverZoomsMenus`.

### Dig: the pilferer's path finding was broken (2026-12-15)
- **Symptom (user):** "the path finding logic of that gold stealer guy is kinda messed up": it paced at ledge edges, never came down to a miner one step below, and when fleeing ran into walls and dead ends (or straight back at you).
- **Cause:** it had no route at all. `DigEnemySystem.StepCrawler` (the old floor crawler) only walks sideways and turns round at any drop over 3 px or wall over 2 px; the chase picked a direction from `sign(dx)` and noticed you only within 30 px of its own height; flee was "opposite sign(dx)" with a 0.8 s turn lock, so a wall turned it back toward you for 0.8 s.
- **Fix:** generic `PixelTerrain/Data/PixelNavField` (BFS / shortest path on a body-sized 3 px lattice over any `IPixelSolidGrid`: walk, step, climb walls, drop, a short leap into a shaft that opens in a ceiling; flee picks the spot it reaches soonest compared with a threat field flooded with the miner's rules) + `PixelTerrain/Systems/PixelNavigation` (follow with pixel physics). The pilferer chases and flees on that route, rebuilt every 0.3 s (so dug tunnels count at once), routes round the miner, and digs out early when cornered (3.5 s). Wander still uses the old floor walk.
- **Guardrail:** leap edges cost more than one step, so the search must relax to shorter distances (a first-visit BFS made it climb down to re-leap, an up-down loop). Support reach must equal the lattice step (the lattice can sit up to step-1 px off a wall). Tests `PixelNavTests`, `DigThreatTests.Thief_*`.

### World restarts left the old systems' GPU objects to the finalizer (2026-12-15)
- **Symptom:** `Game1.Restart` (VECTOR main menu / game over, every Dig screen change) rebuilds every system; the brief suspected a leak of SpriteBatches and generated textures.
- **Measured (`--restart-every S` / `--gpu-census` playtest flags, `Rendering/GraphicsResourceCensus` reads MonoGame's resource list):** nothing was kept alive for good (live objects after a GC were flat: VECTOR 150, Dig 170), but every restart dropped the old world's GPU objects undisposed: VECTOR 46 per restart (6 SpriteBatches + effects, ~20 textures, a BasicEffect), Dig ~290 (8 SpriteBatches, ~255 textures: terrain chunks, sprite banks, pixel font, glow/halo). They were only freed when the GC ran their finalizers, so GPU memory and GL handles piled up between collections.
- **Fix:** `SystemManager.Clear` disposes every IDisposable system; draw systems that make GPU objects implement IDisposable (VECTOR presentation systems, DarknessOverlay, Dig render systems and their painters/banks/fonts, editor/side-prototype systems). 1x1 white textures come from `Rendering/WhitePixel.For(device)` (one per device); constant generated textures (heart pip, boss disc) from `Rendering/DeviceTextureCache`. After: VECTOR 133 live, Dig 150, and 0 left undisposed after each of 20 / 10 restarts.
- **Guardrail:** a class that creates a SpriteBatch/BasicEffect/RenderTarget2D must be IDisposable and dispose what it made, never borrowed objects (Game1's SpriteBatch, content, shared caches). Never `new Texture2D(device, 1, 1)`: use WhitePixel. `RestartLeakTests` (source guards + Clear behaviour).

### Health capsule (look A) had a faint grey disc behind it (2026-12-15)
- **Cause:** not a magnet-radius indicator (nothing draws the 44 px magnet). It was the capsule's own soft glow: a 3 px hexagon band at 20% mint, 4 px outside the outline. At play size with the CRT filter it blurred into a grey disc.
- **Fix:** look A (HexCell) draws no outer glow band; the outline, 12% fill and "+" core are unchanged. Looks B/C still have their glow rings (not the default).

### Top-down: your own bombs hurt you; bombs scanned every entity for the player (2026-12-21)
- **Symptom:** a bomb dropped by the player damaged the player; `BombSystem` walked every entity in the world each frame looking for one with input.
- **Cause:** `BombComponent` had no owner, and the input check was a full `GetEntities()` scan with `TryGetComponent` probes.
- **Fix:** `BombComponent.OwnerId` (blasts skip the owner and dead targets, damage measured to the target's collider center, snapshot before damaging), the input path queries `PlayerComponent + InputComponent` only, `BombSystem.Spawn(...)` for games that plant bombs themselves, a `CanDamage` filter, and a one-frame `BombBlastComponent { Fresh }` so games can react (THORNVALE opens cracked stone with it).
- **Guardrail:** `TopDownMechanicsTests.Bomb_*`.

### Top-down: arrows flew in the walk direction; one cooldown for every shooter (2026-12-21)
- **Cause:** `ProjectileSystem` aimed with `InputComponent.Movement` and kept `_shootTimer` on the system.
- **Fix:** per-shooter `ShooterStateComponent { Cooldown, Aim, AimLocked }`; aim = `FacingComponent`, locked while fire is held (strafe while shooting).
- **Guardrail:** `TopDownMechanicsTests.Projectiles_FlyWhereTheShooterFaces_WithTheirOwnCooldown`.

### Melee knockback pulled targets toward the attacker (2026-12-21)
- **Cause:** `MeleeCombatSystem` pushed along (target - hitbox center); a target behind the box center (close to the attacker) was pushed back into them. This was one of the 4 known failing tests (`MeleeCombatSystem_AppliesKnockback`).
- **Fix:** push along the swing's forward axis, bent up to 35% toward the side the target is on.

### Top-down: hard-coded keys in InputSystem (2026-12-21)
- **Fix:** `InputSystem` reads an `InputBindingMap` (`InputSystem.CreateDefaultMap()` = the old layout, so every config behaves the same); pass a map to rebind. THORNVALE has its own named actions (`TopDown/Data/TdControls`).

### THORNVALE: chests opened without the item pose (2026-12-21)
- **Cause:** `TdPlayerSystem` worked on a copy of `TdPlayerComponent` and wrote it back at the end of the frame, after `TdActions.Reward` had set the ItemGet pose on the stored component.
- **Fix:** `Interact` re-reads the component after rewards. Same struct rule as everywhere: anything that writes a component another caller holds a copy of must be re-read.
- **Guardrail:** `ThornvaleTests.Pipeline_ChestGivesTheItem_WithThePose`.

### THORNVALE: closing a dialogue with E opened it again; shutters trapped the hero in the doorway (2026-12-21)
- **Cause:** the E press that closed the last page was also read by `TdPlayerSystem` as a new Interact in the same frame. Edge shutters closed the moment the room spawned, while the hero still stood on the edge tile.
- **Fix:** `TdFlowSystem` clears `InteractPressed`/`SwordPressed` after turning a page. Shutters wait (`TdSession.ShuttersPending`) until the hero's box is a full tile inside the room.
- **Guardrail:** `ThornvaleTests.Pipeline_TalkingPagesThroughTheDialogue`, `Pipeline_EdgeShuttersWaitForTheHeroToStepIn_ThenClose`.

### PIP & MOTE hills reshuffled while scrolling (2026-12-22)

- **Symptom:** The user saw a "broken glitching background" in the first clips of the round-2 PIP & MOTE trailer (still there after round 2).
- **Cause:** `PipWorldRenderer.DrawBand` wrapped the scroll (`scroll % (2 * period)`) and gave each hill block the height of its index counted from the wrap point. When the scroll wrapped, every index shifted by two and the whole skyline jumped (every 550 px of camera for the near band, 1600 px for the far one). Blocks were also placed on fractional pixels.
- **Fix:** Generic `Rendering/ParallaxSkyline` (strip heights from the band position only, whole-pixel strips covering the view for any scroll); Pip uses it through `Presentation/PipBackdrop`. `ParallaxSkylineTests` walks the camera through every level.
- **Guardrail:** In a wrapped/tiled parallax layer, any per-tile variation must be keyed to the tile's layer index (`floor((x + scroll) / period)`), never to a loop counter after the wrap.

### Side-game display glitches: fracture (fullscreen) vs black frames (2026-12-24, round 4)
- Symptoms (keep apart): (a) criss-cross "fractured blocks" in fullscreen only (VECTOR, Dig, PIP); (b) whole black frames in GARDEN windowed and HIGHPINE windowed + fullscreen.
- Measured: no TDR/driver resets in 3 days of the Windows event log (only Auto HDR notices). Hidden back-buffer probes (`--probe-frames`, 60 s GARDEN + HIGHPINE windowed) found no black frames; the only luma dips were real fades/dim overlays. No draw errors or leaked render targets in any run. GARDEN's CPU color pass read the scene back every frame: avg ~7 ms, spikes to 80 ms.
- Changed: borderless window is the default fullscreen (1 px taller than the monitor so the driver can't promote it to exclusive flip); `--borderless-exact`, `--sdl-fullscreen`, `--exclusive-fullscreen` to compare. The color pass runs on the GPU (`Content/PostProcessColor.fx`; `--cpu-color` = old path). Game1 checks the render target after the draw systems and repairs a leak; scene/back-buffer targets keep their contents. DevMode `[display ...]` lines: 30 s frame summaries, draw errors, target leaks, device events, renderer; Ctrl+Alt+M writes a USER MARK; debug-previous.txt keeps the last session.
- Still theory: both symptoms look like presentation (driver/DWM/HDR/GL present method), not our draw. Guardrail: never read GPU data back per frame in the draw path; any new target switch mid-frame must use PreserveContents targets (see PixelUiLayer).

## Settings opened from pause dropped the run under the home screen (2026-12-27)
- Symptom: mid-run, PAUSE > SETTINGS, leaving Settings showed the HOME screen; the run was still alive underneath and a later press dropped back into it.
- Cause: the pause-return branch in `ArenaMetaSystem.Update` changed its local `meta` copy (pop screen, HomeOpen=false) and then hit `continue`, skipping the struct write-back at the end of the loop. Only the pause flag (separate state) stuck.
- Fix: write the component back before `continue`.
- Guardrail: any early `continue`/`return` inside a component edit loop must write the struct back first. Test `PauseSettingsReturnTests`.

### Bosses threw the ship across the arena, and out of Story maps (2026-12-28, vr3-bossfeel)
- **Symptom:** "the bosses are sending me flying wayyy too much ... in the level with the insect, it was actually able to send me out of the map" (Story HIVE).
- **Measured** (`BossKnockbackTests`, real pipeline, idle ship put against each boss): 700-980 px shoves at 1778 px/s peak for the Watcher, False Mind, King, Insect, Chorus, ECHO and Prism Queen. The table pushes are 180 px/s.
- **Cause, three parts:** (1) `KnockbackSystem` added the knockback velocity to the body's velocity every frame, also during a hit stop (deltaTime 0, no decay); the boss-contact hurt stop (0.09 s) froze ~6 frames, so 180 px/s became ~1100 px/s before time moved. (2) The ship's velocity carries between frames (`AccelerationMovementComponent`), so every per-frame add stacked instead of being replaced. (3) Story had no confinement at all outside THE THRONE (`ConfineToBoundsSystem` got null in Story since 2026-12-03, commit 62562af only covered Arcade): only the 24 px outer walls held the ship, and `CollisionSystem`'s minimum-penetration push puts a 28 px body that moves more than 26 px a frame (1560 px/s) on the FAR side of the wall.
- **What regressed:** nothing new; the 2026-12-03 fix ("big bodies can no longer push the player out of the arena") clamped Arcade only and never touched the push itself. Boss contact knockback (2026-12-02) + hurt hit stop (2026-12-03) have stacked since then.
- **Fix:** `KnockbackSystem` does nothing on a hit-stop frame. Generic `KnockbackProfileComponent` (receiver opt-in): `Impulse` = one velocity change, `MaxSpeed` cap (a dash keeps its own speed). VECTOR table `Data/ArenaPlayerKnockback.cs` (per-boss contact, Spikes, hazard laser, rejected REWRITE; cap 420 px/s, 48 px, 0.25 s). Every mode is confined through `ArenaWorld.ConfinementBounds`: closing arena, else Story's play area (generic `PlayAreaComponent`, recorded by `StoryKit.AddOuterWalls` as the inside of the walls), else the arena. Now 28-47 px, 0.17-0.22 s.
- **Guardrail:** any per-frame force system must skip deltaTime 0 (hit stop); bodies whose velocity persists take knockback as an impulse; every mode must give `ConfineToBoundsSystem` a rectangle. Tests `BossKnockbackTests`, `StoryConfinementTests`.

### THE CHORUS (and the Divider) gave no hit feedback (2026-12-28, vr3-bossfeel)
- **Symptom:** "i attack it and i feel no feedback to the player at all".
- **Cause:** enemy hit feedback is the white `DamageFlashOnHit` flash (plus a small size pop). The exposed Chorus core is white (246,244,255): a white flash on it changes nothing (the Architect's core is white too). While its fragments live, the core is invulnerable (`LinkedShieldSystem`): every shot vanished with no sign at all. CHOIR ghost cores ate shots silently too. Divider segments never had `DamageFlashOnHitComponent` (only its invisible controller did).
- **Fix:** `CombatSystem` marks hits that did no damage (`ProjectileHitEventComponent.Blocked`; its `ApplyDamage` returns the damage taken). VECTOR: `ArenaCritFeedbackSystem` turns blocked hits into a gray glance + dull tick (`ArenaImpactFeedback.Blocked`, `VectorAudioService.PlayBlocked`) and damaging hits on any boss part (`ArenaBossParts.IsBossPart`) into an impact mark + quiet grouped tick (`BossHit`, `PlayBossHit`); beams too (`ArenaRaySystem`), ghost cores glance. The flash color is contrast-checked when drawn (`ArenaHitFeedbackTuning.FlashFor`: near-white bodies flash pink). Divider segments flash.
- **Guardrail:** `BossFeedbackTests` shoots every hittable part of every boss (normal + HARD, Arcade and the Story-built bosses) and fails on "no feedback", a missing flash, or a flash that doesn't show on the body.

## Story mission end skipped the debrief in one frame (2026-12-28, vr3-flow)
- Symptom: "a weird frame flash when I finish a mission, it passes through all the screens instantly ... it basically NEVER shows me the level complete screen." Mission FAILED also went straight back to the route map.
- Cause: `UINavigationSystem` only rewrites the menu command of *visible* screens. The Enter / pad A that pressed LAUNCH hid the front end, so its `Confirm` stayed on the front-end entity for the whole mission. When `ArenaStorySystem` opened the debrief (HomeOpen again), `ArenaMetaSystem` read that stale Confirm on the next frame and pressed CONTINUE (one frame of debrief, then the next screen). FAILED got the same stale press; worse, `UISelectionCursorComponent.Index` still held the loadout's LAUNCH row (5), so the screen's selection fell back to it and the press meant LEAVE, not RETRY. Space is also FIRE, and a held mouse fire button's release counted as a click on the new screen.
- Fix: `UINavigationSystem` clears the command of hidden screens. Generic `UI/Systems/UIOpenInputGuard`: `ArenaMetaSystem` takes no input for 0.5 s after the front end opens by itself and 0.25 s after a Story flow screen (briefing, failed, debrief, cards, Story loadout) replaces another; a pointer press from before the guard never clicks; the cursor is re-seated on the screen's own row when the screen changes.
- Guardrail: a menu that can open without a press must ignore input that started before it opened. Tests `StoryFlowTests` (fire held + Enter launch through mission end, FAILED, Space taps); footage bot `storyflow`.

## Unit Printer tabs ignored the controller (2026-12-28, vr3-flow)
- Symptom: "unit printer tab button controls do not work to switch over to abilities tab".
- Cause: screen 16 read raw Q / E / Tab only while its prompt shows LB / RB on a pad. Keyboard and mouse tabs did work in a hidden run of the old build.
- Fix: the tabs use the menu command's page keys (`PagePrevious` / `PageNext`: Q / E, Tab, Page Up / Down, LB / RB).
- Guardrail: menu actions read `UISelectionCommandComponent`, never raw keys, so every prompt works on every device. Tests `StoryFlowTests.Printer_*`; footage bot `printertabs`.

## Story run log missed most missions (2026-12-28, vr3-flow)
- Symptom: ~5 Story missions played, 2 logged; Story run_end with score 0, kills 0, runClock 0.
- Cause: `ArenaTelemetrySystem` treated `ArenaStoryComponent.InRun` as "a run is live", but InRun is true from the moment Story opens (route map, briefing, loadout, debrief). The log began on the mission list (with the Arcade kit, before the mission's kit and hull applied), ended at the first clear, and never saw "not live" again until the player left Story, so every later mission in that session went unlogged. Retries flipped FAILED -> flying in one frame and were never logged either. Story score/kills/clock came from the Arcade run component. Health written directly by Story hazards (not through `StatsSystem`) was not a hit.
- Fix: a Story attempt is live while the mission flies (Active, Failed or post-mission radio); `ArenaStoryComponent.Attempt` counts launches so a retry starts a new log. Story run_end writes time vs par, Story score, kills, ships lost/left, rewrites, allies lost, medals earned / new, route opened, first clear, SP; events `ship_lost`, `objective`, `objective_done`, `secret`; health lost outside StatsSystem logs a `Hazard` hit. `tools/vector-runs.py` has a Story section.
- Guardrail: `StoryFlowTests.StoryLog_OneLogPerAttempt_WithKitHitsShipsAndResult`.
## RELAY SIEGE shooters jittered against the bunker walls (2026-12-28, vr3)
- Symptom: the user: shooters "don't seem smart enough to position themselves correctly, and get stuck on the wall" (RELAY SIEGE).
- Cause: keep-range movement (`TargetMovementSystem`, MaintainRange) only knew "close in when out of sight or too far, back off when too close, else strafe". Round the relay's bunker the band with sight of the relay is four narrow slices through the gaps: a shooter closed in through a gap, ended inside the band without sight, backed off, strafed out of the slice, and repeated. In a 24 s simulation of six recipe shooters: 70% of frames hugging a wall, 32 direction flips per second, sight of the relay 45% of the time.
- Fix: generic `AI/FiringPositionComponent` + `FiringPositionSystem` (before TargetMovementSystem): with walls in the navigation field, pick a spot near the preferred range that sees the target, is clear of walls (`NavigationField.ClearanceAt`) and of other shooters' spots, walk there round the walls, hold it and strafe only inside a leash while sight holds. Spots stay at 0.78x the keep range or farther, so Story shooters never stand on an objective (the relay drain radius is 110 px). Follow-up after the vr3 merge: the route to a spot could still cut through the bunker past the relay (a shooter passed 5 px from it); spot angles hash the global entity id, so the merge (one more entity per Story build) changed the spread and exposed it. Now walking shooters never go inside 0.72x the keep range (`FiringPositionSystem.KeepOut`: inward part removed, pushed out) and spots whose straight path crosses that circle cost extra; the test runs 6 id spreads. Shooter and Hunter recipes carry it; open arenas (no walls) behave exactly as before. Same simulation: 1.7% near a wall, 1.5 flips/s, 100% in sight.
- Guardrail: `MissionFixesTests.RelaySiegeShooters_TakeFiringSpots_InsteadOfGrindingTheBunker`. Also: a struct with an all-optional-parameter constructor is zeroed by plain `new T()`; give it an explicit parameterless constructor (`FiringPositionComponent()` did exactly this first time round).

## Secret-route lines were unclear or squeezed out of the objective panel (2026-12-28, vr3)
- Symptom: DARK SECTOR: "i cannot tell what the bonus objective wants from me".
- Cause: the hidden objective showed as "LOSE NONE 1 / 2" (a loss rule with a rewrite counter, no verb) and the panel kept only 3 lines: while charging a beacon with the scout note up, the secret line was dropped entirely. The scout note said "CAPTURED UNIT NEAR BEACON C" without saying to rewrite it.
- Fix: `StoryMissionScript.SecretLines` (plain words per mission: REWRITE TWO, LOSE NONE + ALLIES LOST in red, TAKE NO HITS, ALLIES ALIVE AT ONCE + WHILE THE INSECT IS OUT, CHARGE THE FAINT RING, BREAK THE DEBRIS CORES); secret lines go through `MissionObjective.AddSecret` (2 lines kept on top of the mission's 3; panel max 5) and draw in gold (`MissionObjective.Bonus`, `UIObjectiveItem.TintText`), a loss in red.
- Guardrail: `MissionFixesTests.EveryLabelledSecret_HasPlainPanelLines`, `HiddenObjectiveLines_AreNeverSqueezedOutOfAFullPanel`.
