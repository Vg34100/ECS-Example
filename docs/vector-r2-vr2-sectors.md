# VECTOR round 2: Arcade sectors, run events, elites, 7-boss rotation, unlock pacing, goals (vr2-sectors)

Approved plan: hub build-log entry "Plan: Star Fox-style routes, medals, Expert mode, Arcade sectors, unlock pacing".
User: "after wave 80, im not really sure what there is to do"; "something new every 10-15 minutes in the first hours";
enemy types join the rotation over the first runs ("i like the sound of that").

## What changes and why
1. SECTORS (`Data/ArenaSectors.cs`, `Systems/ArenaSectorSystem.cs`). Every 10 waves the arena changes. Sector 1 (waves
   1-10) is today's open arena, untouched. Sectors 2-6: PILLARS (6 pillars), LANES (two broken bars = 3 lanes, blinking
   lasers in the outer lanes), BLACKOUT (darkness, the ship carries the light, 4 cover blocks), BOMBARD (telegraphed
   strikes aimed near the ship), CROSSFIRE (center core with two sweeping blinking beams, corner blocks). After sector 6
   the list repeats as MK 2, MK 3... (walls mirrored on even cycles, hazards 15% faster per cycle, floor 60%).
   With the 40-wave loop (below) a loop sees 4 sectors; the sector index keeps counting across loops (wave 41 = BOMBARD).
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
4. BOSSES (`Data/ArenaBossRotation.cs`, `Bosses/ArenaArcadeEcho.cs`): all seven bosses on waves 5-35 of every loop:
   Watcher 5, Divider 10, False Mind 15, King 20, Insect 25, ECHO 30, THE CHORUS 35. Waves 5-25 are unchanged.
   ECHO in Arcade = Story's recipe without the REWRITE finish (damage beats it), 4 Seekers at half health; hard = two
   ECHOs at 65% health. THE CHORUS in Arcade already has no finish (killable). HARD MODE = loop 2 on (wave 41+); the
   banner fires when the last boss of loop 1 dies (wave 35 today, wave 40 once a final boss is registered).
   DAILY's shuffled order covers slots 0-4 (waves 5-25 of a loop); ECHO and THE CHORUS keep their slots.

## FINISH LINE hook (for vr2-finale)
Arcade runs get a finish line: a new Arcade final boss (built by vr2-finale, not here), then CASH OUT or LOOP.
- One data place: `ArenaBossRotation.FinalWave` (= 40; change to 50 there and everything follows: loop length, HARD
  MODE start, DAILY slots, loop banner, sector count per loop). `ArenaBossRotation.Rotation` = the 7 bosses (waves 5-35).
- The final wave is reserved: with nothing registered it is a plain wave (no boss). The finale calls
  `ArenaBossRotation.RegisterFinal(ArenaBossKind.X)` at startup (X appended to `ArenaBossKind`, spawned by a new case in
  `ArenaBossSystem.SpawnBoss`); then `HasBoss(40)` is true, `ForWave(40)` returns it, `LastBossWave(loop)` = 40 so the
  HARD MODE banner waits for it, `InRotation(X)` is true (boss warps go through wave 40).
- CASH OUT / LOOP belong to the finale: hook its screen where `ArenaBossSystem` sees the final boss die
  (`run.BossSpawnedWave == FinalWave` and no boss left). LOOP = carry on to wave 41 (loop 2, HARD MODE bosses).
- Sectors: 4 per loop (waves 1-10, 11-20, 21-30, 31-40). The final arena belongs to the finale: it can lower the
  sector walls itself (`ArenaSectorSystem` already lowers walls/hazards for any boss while it is up).
5. UNLOCK PACING (`Data/ArenaPacing.cs`, `Data/ArenaPacingSave.cs`, `Systems/ArenaWaveExtras.cs`): new saves start
   with 6 enemy types; 9 more join by runs played / best wave / bosses beaten, each with a NEW CONTACT card the first
   time it shows up. Old saves with Arcade progress keep the full pool (migration, once). One pacing table lists every
   step (contacts, weapons, abilities, ships, sectors, bosses) with a planned minute; tests keep the gap <= 15 min for
   the first 3 hours. Saved in `vector_pacing.json`.
6. GOALS (`Data/ArenaChallenges.Goals.cs`): ~3x the challenges (appended ids), across first runs, VOLTAGE bands,
   sectors, events, elites, bosses. Goals without a toy pay CORE (`core.N`), held in the challenge save until the next
   ranked game over. The unlock card stays top-center; an unlock toast goes ahead of goal toasts.

## Generic pieces (no VECTOR references)
- `RunEvents/Data/RunEventTable` (weighted occasional events, cooldown, no repeats, two draws per roll).
- `Elites/Data/EliteTable`, `Elites/Components/EliteTraitComponent`.
- `Stats/Components/HealthRegenComponent` + `Stats/Systems/HealthRegenSystem`.
- `Progression/Data/UnlockLadder` (pacing steps on named counters, planned minutes, largest gap).
- `Navigation/Data/LayoutConnectivity` (grid flood fill: no trapped pockets, spawn points reachable).

## Ownership notes
vr2-upgrades owns scaling and the endgame loop: sectors only change which arena / enemies / events a wave has.
OVERCHARGE doubles score, not XP, so it does not fight vr2-upgrades' level-up balance. vr2-finale owns the final boss,
the final arena and CASH OUT / LOOP (see the hook above).

## Footage keys
`sector:N` (start in sector N), `sectortour:S` (next sector every S s), `event:<id>`, `eventtour:S`, `elites:N`,
`pacing:fresh`, `contact:<Role>`; bots `boss-echo`, `boss-chorus` (via their waves).
