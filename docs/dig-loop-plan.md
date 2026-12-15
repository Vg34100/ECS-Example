# Dig: shift structure and progression plan (2026-12-12)

Supersedes the "Core Loop", "Run Structure" and "Deposit Rules" sections of `dig-design.md` (the premise, economy states, materials and enemies there still hold).
Status: **DECIDED** = the user chose it. **APPROVED** = proposed by Claude, approved by the user (2026-12-12). **PROPOSED** = waiting for the user's OK.

## Decided
- **Shape C:** a shift is a descent through short, dense levels. At every lift you choose: CLOCK OUT (bank everything, shift ends) or GO DEEPER (keep carrying, the next level pays more, death loses what you carry). No climbing back up.
- **Digging cost:** the pickaxe is always available and unlimited. Fast digging costs: the drill uses fuel, bombs are charges.
- **Level pressure:** cave-ins or gas, not chosen yet. Build both as switchable variants and compare.
- **Length:** a shift lasts 10-30 minutes. Progression should last 15+ hours, plus a reason to keep playing almost endlessly.
- **Progression:** real unlocks. Not everything is available on the first play, e.g. no drill at the start.

## Shift structure (APPROVED)
- **4 biomes x 3 levels = 12 levels** in a full shift: TOPSOIL, STONE CAVERNS, MAGMA DEEP, then THE OLD WORKS (abandoned prison machinery, unlocked later). A level takes about 1-2.5 minutes, so a full shift is about 15-30 minutes. Clocking out early makes shorter shifts.
- **Levels are built Spelunky-style:** a grid of rooms (about 4 wide x 3-4 tall, each room about one screen at 4x zoom), filled from hand-made room templates written as text data, with random chunks inside them. A guaranteed route runs from the entry at the top to the lift at the bottom, so bedrock never softlocks a player without bombs. Carved-pixel terrain stays (the CARVED look): templates describe rock, dirt, ore, bedrock, hazards and spawn points, not tiles.
- **The lift at the bottom of each level** opens a small panel showing carried gold, what's next, and CLOCK OUT / GO DEEPER. Carried gold banks at 100% at any lift. Going deeper pays through richer ore and a **depth bonus** when you finally clock out (e.g. +10% per level descended this shift; tune later).
- **The end of each biome (every 3rd lift) is a station:** a guaranteed shop, a fuel refill and a heal for gold. Later it gets a biome guardian event.
- **Level pressure** (two variants to compare, set by a dev switch):
  - **Cave-ins:** after about 90 s, tremors start, then loose rock rains from the ceiling and gets heavier. The camera shake and dust warn you first.
  - **Gas:** after about 90 s, gas seeps in from vents and spreads through open tunnels (cell-based, slow). Standing in it drains health. Digging can seal it off or open an escape.
- **Objectives become optional detours inside levels:** relic chambers, nests, rescues and black-box crates. They are side bets that pay out at clock-out, not the reason for the shift.
- **Death:** you lose carried gold, carried iron and anything picked up this shift. Banked gold, banked iron and unlocks are kept.
- **DIVE and CONTRACT** stay as side modes from the title screen for now. Later they may become special level types inside a shift.

## Tools and resources (APPROVED)
- **Pickaxe:** always, unlimited, slow. Its upgrades make it hit harder and faster.
- **Drill:** an unlock. It burns fuel; the tank refills at stations, and canisters can be found or bought. Fuel tank size is a workshop upgrade.
- **Bombs:** an unlock. Charges, found and bought.
- **Grapple:** an early unlock. Free to use.
- **Later unlocks:** ore scanner pulse (charges), rope anchors, heat suit (survive magma contact briefly), jetpack-lite (a short burst, fuel).

## Progression for 15+ hours (APPROVED)
1. **The debt is the campaign spine.** Paying the debt past milestones (e.g. every 10%) triggers a prison event: a warden message, a new license, a new biome opening, a hub change. The hub visibly changes as you rise (cell, then work crew, then trustee).
2. **Licenses (tool unlocks)** are granted at debt milestones: grapple first (after the first shift), then bombs, then drill, then scanner, and so on. A new player starts with the pickaxe only.
3. **Workshop upgrades** are bought with iron (ranks, as now), extended with fuel tank, satchel and lamp. Iron is banked at lifts like gold.
4. **Blueprints** are found in relic chambers. Each adds a new item to the shop pool, so later shifts offer more choices (Spelunky 2-style growing item pool).
5. **Biome gates across shifts:** MAGMA DEEP needs the heat suit license; THE OLD WORKS needs a keycard found in MAGMA DEEP (metroidvania gating across runs).
6. **Inmates:** fellow prisoners trapped in levels. Rescue one and get them to a lift to unlock them as playable, each with a different starting kit or perk (Spelunky's rescues and coffins).
7. **Shortcuts:** pay the tunneller (gold + iron, over several shifts) to start at biome 2, 3 or 4.
8. **Codex:** ores, enemies, hazards and inmates, reusing the generic `Mechanics/Codex`.

Rough pacing target: debt paid and THE OLD WORKS reached in about 10-12 hours; every license, inmate and blueprint in about 15-20 hours.

## After the debt: almost endless (APPROVED)
- **The twist ending** when the debt is paid: the debt was fraudulent. Unlock THE CORE, a final descent below THE OLD WORKS, and an escape run.
- **New sentences (NG+, exists):** a bigger debt, and you **pick sentence modifiers** (harder enemies, less fuel, faster pressure...) for a bigger payout multiplier, like Hades' Heat.
- **Endless deep:** past the last biome, levels loop through the biomes with stacking modifiers. Records track the deepest level reached (like Spelunky 2's Cosmic Ocean).
- **Daily shift:** one fixed seed per day with a local best.

## Build order (after the feel and look branches merge)
1. Room-template level generator + lift choice panel + level flow (shift = list of levels) + fuel/charges. **DONE 2026-12-13 (branch vector/dig-shift):** 34 text room templates + 12 chunks, 4x3 grid per level, 3 biomes x 3 levels, station every 3rd lift, pickaxe route tested over 200 seeds per biome; level pressure left as the `IDigLevelPressure` hook.
1b. **"Reasons to dig" pass (DONE 2026-12-13; APPROVED 2026-12-13, user: the footage showed walking to a lift, not why you'd mine or fight).** Ore worth a detour (visible rich veins / gem pockets off the route, behind hard rock, under thin load-bearing ceilings or guarded; glint in the lamp; satchel value on the wrist); about 3 new enemies per biome with jobs (ore guard, ore mimic, ranged spitter, fire bat, noise-hunting worm; nests spawn until destroyed); per-level tremors (~90 s, then rubble from the ceiling, using the falling bodies); heavy pockets (hook 3) behind a switch; a bot that takes detours, mines, fights and spends so footage shows a full level.
2. Pressure: cave-ins chosen via hook 1 (load-bearing, done 2026-12-13); timed tremors are part of 1b. Gas stays parked.
3. Licenses, debt milestones and starting with the pickaxe only; stations; shortcuts. **DONE 2026-12-15 (branch vector/dig-licenses):** a new inmate starts with the pickaxe only. Milestone table `Data/DigMilestones` (first shift: GRAPPLE; 10% BOMBS; 20% WORK CREW + tunneller route to STONE CAVERNS; 30% DRILL; 40% SCANNER (stub license, no tool yet); 50% route to MAGMA DEEP + 50 iron; 60% TRUSTEE; 70/80/90% iron / relic / message), checked at clock-out and at every shift's end; cards queue on the hub (`DigMetaState.PendingCards`), fire once per save (NG+ keeps everything). Licenses `Data/DigLicenses` (Q/E skips locked tools, locked belt slots, wares / hub upgrades / pickups / station fuel gated; DIVE and CONTRACT keep the full kit). Hub standing CELL BLOCK D / WORK CREW BARRACKS / TRUSTEE QUARTERS (placeholder plates; art wanted). Stations: shop + heal always, fuel refill only with the drill license. Tunneller `Data/DigShortcuts` (gold + iron over several shifts; iron paid in the hub, gold by a DIVERT share of clock-out banking; START AT picks the biome). Old saves (version 1) get the licenses their debt earned, silently. Tests `DigLicenseTests`. PROPOSALS awaiting the user: the DIVERT mechanism, milestone rewards past 50%, shortcut prices (300g+60 iron, 600g+120 iron), depth bonus still counts levels deep (a shortcut start pays more at its first lift), MAGMA DEEP gating left to step 4.
4. Blueprints and item pool, inmates, biome gates, codex.
5. Ending, sentence modifiers, endless deep, daily shift.

## Novel hooks (2026-12-12: user approved 1-3; 4-6 parked)
Plain Spelunky-plus-digging is not new on its own. Candidates for what makes Dig its own thing:
1. **Load-bearing mine:** every hole changes what holds the rock up. Stress shows as cracks that spread; ceilings sag, then fall. You place props (supports) as a resource, collapse the ceiling on enemies, and drop rock to open routes. The danger is what you dug. This also settles the pressure question in favour of cave-ins. Overlaps: Mr. Driller (falling blocks), Teardown (structural destruction), Dwarf Fortress cave-ins.
2. **Two ways out:** work the mine for the Warden to pay the debt (legal), or secretly dig an escape tunnel that persists across shifts. Time spent on it is time not spent on the quota; smuggle tools and supports past lift scans; guards inspect tunnels. Both paths reach an ending. Overlap: The Escapists (prison escape, digging), but not as a dig-action roguelite.
3. **Heavy pockets:** carried ore has weight, so you jump lower and move slower as you get richer. Push-your-luck you can feel; it pairs with lifts. Overlap: Lethal Company (carry weight).
4. **Noise:** digging is loud (drill loudest, pickaxe quieter), and creatures in the dark hunt by sound. Mining becomes stealth.
5. **Persistent corpse satchel:** dying leaves your satchel where you fell; recover it next shift if the level still exists. Overlap: Hollow Knight, Dark Souls.
6. **Asteroid levels:** radial gravity toward each asteroid's core; dig through to the far side. Biggest tech change.
Approved: 1 as the moment-to-moment hook, 2 as the campaign spine, 3 as a smaller rule. Prototype 1 and 3 as switchable variants after the feel rework; 2 needs the shift structure first.
