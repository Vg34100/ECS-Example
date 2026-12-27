# VECTOR round 1: juice, rumble, accessibility (vr1-juice)

Goal: hits and kills feel heavier and the screen fuller in big fights, without hiding bullets, enemies, the ship or the aim.
Everything new respects three new or reworked settings, and every new effect can be switched back to the old look for
footage (`juice:classic`), so each change can be judged on its own.

## What changes and why

1. **Controller rumble.** Generic `Mechanics/Input/Rumble`: requests (low/high motor strength, duration, priority, optional
   key for continuous effects) are mixed once per frame (the strongest request, plus a little of the rest, capped at 1;
   higher priorities duck lower ones) and sent with `GamePad.SetVibration` only when the value changes. Never under
   autoplay (`InputDevices.Override`), tests (`RumbleOutput.Blocked`), or while the window is unfocused; motors are zeroed
   on blur, pause-free restarts and disposal. VECTOR events: hit taken, dash, ability, big kills, boss phase, boss death,
   REWRITE channel (gentle pulse) and success (thump), player death; primary shots only for slow weapons. Setting
   RUMBLE OFF / LOW / HIGH.
2. **Kill bursts sized to the enemy.** `ArenaJuiceTuning.BurstScale(size, maxHealth)`: a Chaser pops small, a Tank or
   Splitter goes off big. New spark particles (thin lines with drag, Geometry Wars style) are drawn on the floor layer,
   under shots and ships, so they can never cover a bullet or a hull. Old shards/rings/fragments scale too.
3. **Slow motion** (shared `HitStop.SlowMotion`): on the final boss kill, on the last enemy of an Arcade wave (rate
   limited) and on the player's death (the game over card waits ~1 s of real time while the ship breaks apart).
4. **Impact frames.** 2-3 rendered frames of a localized high-contrast disc with the target's silhouette and streaks
   (boss phase break, big kill, REWRITE success, boss death, player death). Never full screen; FLASHES REDUCED turns them
   into a thin ring.
5. **Boss death sequence.** The boss's outline stays as a wreck for ~1.5 s of real time: it flickers, pops flashes along
   the outline and sheds pieces, then a final burst. Slow motion and rumble ride along; the player never loses control.
6. **Spawn warnings.** The old marker grew from a dot and faded out, so it was faintest when the enemy arrived. The new
   one converges: a ring in the enemy's color shrinks onto the spawn point, sized to the enemy, with corner brackets and a
   center pip, brightest at the moment of arrival. Lead time 0.62 s -> 0.8 s (VOLTAGE SHORT FUSE still scales it).
7. **Screen fullness vs clutter.** A clutter meter (`Mechanics/Rendering/Data/CoverageGrid` + VECTOR
   `ArenaClutterMeter`) measures the share of the area within 90 px of the ship covered by effects. Sparks near the ship
   are thinned and faded by a governor so the limit holds; tests pin it. Autoplay logs `[juice]` lines (effect counts,
   whole-screen and near-ship coverage) to compare big fights before and after.
8. **No low-health heartbeat.** Nothing looping was added.
9. **Settings (ACCESSIBILITY section):** FLASHES NORMAL/REDUCED (the old REDUCED FLASHING row, same saved field),
   SCREEN SHAKE OFF/LOW/NORMAL (new, `vector_settings.json` `ScreenShake`; older files that had Reduced Flashing on start
   at LOW, which is what they had: Reduced Flashing used to cut shake to 35%), RUMBLE OFF/LOW/HIGH (`Rumble`, missing =
   HIGH). The Settings panel goes compact (row 26 px, section 18 px) when it has more than 15 rows so it still fits.
   Shake goes through a generic world scale (`CameraShakeScaleComponent`), so every shake source obeys it.
10. **Colorblind check.** A test simulates protanopia, deuteranopia and tritanopia (Machado 2009, full severity) on the
    enemy, projectile, pickup and ally colors and reports pairs that collapse; stills of a fight through each
    simulation are in the media.

## Generic pieces added
- `Mechanics/Input/Rumble/` (`RumbleRequest`, `RumbleMixer`, `RumbleComponent`, `RumbleSystem`, `RumbleOutput`).
- `Mechanics/Camera/Components/CameraShakeScaleComponent` (read by `CameraShakeSystem.TriggerShake`).
- `Mechanics/Rendering/Data/CoverageGrid` (rasterized coverage of segments/rings/discs inside a circle).

## VECTOR pieces
- `VectorArena/Data/ArenaJuiceTuning.cs` (all numbers), `VectorArena/Data/ArenaFeelSettings.cs` (settings rules).
- `VectorArena/Systems/ArenaJuice*.cs` (events, real-time ticking, boss wreck, death beat, observer for dash/ability/
  phase/rewrite), `ArenaClutterMeter`, `ArenaRumbleEvents`.
- `VectorArena/Presentation/Systems/ArenaJuicePresentationSystem.cs` (floor layer: sparks + spawn warnings; overlay:
  wreck, impact frames, footage rumble meter).

## Footage keys
`juice:classic` (old effects), `rumblemeter` (on-screen rumble meter, footage only), `flashes:reduced`,
`shake:off|low|normal`, `clutterlog` (log `[juice]` coverage lines every second).
