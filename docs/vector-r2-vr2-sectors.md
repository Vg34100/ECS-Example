# VECTOR round 2: Arcade sectors, run events, elites, 7-boss rotation, unlock pacing, goals (vr2-sectors)

Approved plan: hub build-log entry "Plan: Star Fox-style routes, medals, Expert mode, Arcade sectors, unlock pacing".
User: "after wave 80, im not really sure what there is to do"; "something new every 10-15 minutes in the first hours";
enemy types join the rotation over the first runs ("i like the sound of that").

## What changes and why
1. SECTORS (`Data/ArenaSectors.cs`, `Systems/ArenaSectorSystem.cs`). Every 10 waves the arena changes. Sector 1 (waves
   1-10) is today's open arena, untouched. Sectors 2-6: PILLARS (6 pillars), LANES (two broken bars = 3 lanes, blinking
   lasers in the outer lanes), BLACKOUT (darkness, the ship carries the light, 4 cover blocks), BOMBARD (telegraphed
   strikes aimed near the ship), CROSSFIRE (centre core with two sweeping blinking beams, corner blocks). After sector 6
   the list repeats as MK 2, MK 3... (walls mirrored on even cycles, hazards 15% faster per cycle, floor 60%).
   Transition: the new walls show as outlines for 1.8 s with a banner (SECTOR 3 / LANES / one line), waves wait, then
   the walls turn solid; anything inside is pushed out. Walls and hazards lower for every boss fight and return after it
   (bosses were built for the open arena). Waves spawn outside walls. Navigation rebuilds by itself (static colliders).
   Music: sector 1 keeps GRID RUN / NEON DRIVE, PILLARS plays OVERCLOCK, LANES REDLINE, and three new tracks (LOW LIGHT,
   FALLOUT, PRESSURE) play in BLACKOUT, BOMBARD, CROSSFIRE (data, lazy render like round 1). Not in BOSS RUSH, Story or
   the sandbox.
2. RUN EVENTS (`Data/ArenaRunEvents.cs`, `Systems/ArenaRunEventSystem.cs`): SWARM, BLACKOUT, OVERCHARGE (double score),
   ELITE HUNT, BOUNTY. 18% of non-boss waves from wave 6, never two waves in a row, never the same twice in a row.
   Announced with a banner, result line when the wave ends. DAILY rolls them from its own seeded "events" stream (same
   events for everyone). Not in BOSS RUSH, Story or the sandbox.
3. ELITES (`Data/ArenaElites.cs`): Arcade elites outside VOLTAGE too (from wave 12, 3% rising to 12%), each with one
   trait (SWIFT, ARMORED, REGEN, GIANT). Reward: +300 score, 3 XP shards, the existing elite health-drop chance.
   VOLTAGE 6 elites get a trait too.
4. BOSSES (`Data/ArenaBossRotation.cs`, `Bosses/ArenaArcadeEcho.cs`): the first pass (waves 5-25) is unchanged; from
   wave 30 each pass is all seven: Watcher, Divider, False Mind, King, Insect, ECHO, THE CHORUS (HARD MODE as before).
   ECHO in Arcade = Story's recipe without the REWRITE finish (damage beats it), Seekers at half health; hard = two
   ECHOs. THE CHORUS in Arcade already has no finish (killable).
5. UNLOCK PACING (`Data/ArenaPacing.cs`, `Data/ArenaPacingSave.cs`, `Systems/ArenaPacingSystem.cs`): new saves start
   with 6 enemy types; 9 more join by runs played / best wave / bosses beaten, each with a NEW CONTACT card the first
   time it shows up. Old saves with Arcade progress keep the full pool (migration, once). One pacing table lists every
   step (contacts, weapons, abilities, ships, sectors, bosses) with a planned minute; tests keep the gap <= 15 min for
   the first 3 hours. Saved in `vector_pacing.json`.
6. GOALS (`Data/ArenaChallenges.Goals.cs`): ~3x the challenges (appended ids), across first runs, VOLTAGE bands,
   sectors, events, elites, bosses. Goals without a toy pay CORE (`core.N`), held in the challenge save until the next
   ranked game over. The unlock card stays top-centre.

## Generic pieces (no VECTOR references)
- `RunEvents/Data/RunEventTable` (weighted occasional events, cooldown, no repeats, two draws per roll).
- `Elites/Data/EliteTable`, `Elites/Components/EliteTraitComponent`.
- `Stats/Components/HealthRegenComponent` + `Stats/Systems/HealthRegenSystem`.
- `Progression/Data/UnlockLadder` (pacing steps on named counters, planned minutes, largest gap).
- `Navigation/Data/LayoutConnectivity` (grid flood fill: no trapped pockets, spawn points reachable).

## Ownership notes
vr2-upgrades owns scaling and the endgame loop: sectors only change which arena / enemies / events a wave has.
