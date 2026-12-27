# VECTOR round 2: vr2-upgrades (more upgrades, endless balance, bullet sounds, endgame)

Status: plan (2026-12-27). Parts 1-5 and 7 are built on branch `vector/vr2-upgrades`; part 6 (endgame) is a design
waiting for the user's answer.

## What the user said (after a real run, 2026-12-27)

- "i think i became way too op"
- Upgrades ran out by wave 80, only REINFORCED HULL was offered and it no longer seemed to heal.
- Every boss died in about one shot; difficulty did not ramp as fast as the build.
- After wave 80 there was nothing left to do: "should we consider a repeatable end game?"
- The wall-bounce sound is far too loud and stacks with many bullets.

## What the run log shows (`runs/2026-12-27-1.jsonl`)

Arcade VOLTAGE 0, BURST SHOT / RAY GUN / DRONE, died on wave 80 after 27.8 min, level 76, 9080 kills, 39 hits, 36 heals.

| Wave | Boss | Fight | Boss HP |
|---|---|---|---|
| 5 | WATCHER | 27.8 s | 420 |
| 25 | INSECT | 7.6 s | 460 |
| 30 | WATCHER x2 (hard) | 3.5 s | 2 x 294 (the log only shows one body; the pair has 588) |
| 55 | WATCHER x2 | 0.6 s | 2 x 294 |
| 75 | INSECT | 0.33 s | 460 |

- One level per wave all run (`Required = 6 + 3 x level`, a wave of `4 + 2 x wave` enemies drops about that much XP).
- Enemy and boss health never grow; only the number of enemies does. Late waves are spawn-limited (~30 s at wave 80
  because spawns come every 0.18 s), not kill-limited.
- REINFORCED HULL was offered 26 times. Cause: when fewer than 3 upgrades are left, `AvailableUpgrades` padded the
  offer with REINFORCED HULL even past its cap of 4, and `ApplyUpgrade` returns early at the cap, so the card did
  nothing at all (no heal). It also never raised max hull: it was a plain "repair 2".

## 1. Endless scaling (data: `Data/ArenaEndlessScaling.cs`)

- Enemy and boss health multipliers by wave and boss loop, applied once when an enemy appears (generic
  `Difficulty/Systems/SpawnScalingSystem` + `ScaledOnSpawnComponent`; the VECTOR side picks the multiplier).
- Waves 1-15 are untouched (multiplier exactly 1; pinned by tests). Normal enemies start growing after wave 20, bosses
  after wave 25 (the end of the first loop), both compound per wave, plus a step per boss loop.
- Never in Story. BOSS RUSH and DAILY use the same table (they reach the same waves).
- Health drops: the gap between random capsules grows per loop (heals nearly cancelled all damage late).
- Wave composition (which enemies, how many) stays with vr2-sectors.

## 2. XP curve (`Data/ArenaXpCurve.cs`)

- `Required(level) = 6 + 3 x level` up to level 15 (unchanged early game), then `+ 0.5 x (level - 15)^2` on top.
- Real-run estimate: level 76 at wave 80 becomes about 47; maxing the (larger) pool never happens in a normal run.

## 3. Upgrade exhaustion

- Offers never contain a capped card (padding removed). REINFORCED HULL: +1 max hull and repair 2 per rank (4 ranks).
- When fewer than 3 real cards remain, the rest of the offer is a repeatable FIELD REPAIR card (repair 2 hull, +score)
  until part 6 replaces it with the endgame cards.

## 4. New round upgrades (append-only enum)

| Upgrade | Ranks | What | Why |
|---|---|---|---|
| DEFLECTOR | 3 | A shield blocks one hit, recharges in 20/15/11 s | defensive choice, not DPS |
| REFLECT DASH | rare | Dashing turns enemy shots you pass through back on enemies | dash |
| UPLINK | 3 | REWRITE channel 20% faster per rank | REWRITE |
| LOYALTY | 3 | Allies last 30% longer and deal 25% more damage per rank | allies |
| SIDEARM | 3 | Secondary weapon recharge -12% per rank | secondaries |
| SURGE | rare | Using your ability gives 4 s of 50% faster fire | abilities |
| GLASS CANNON | rare | x1.4 damage, max hull -3 (never below 3) | trade-off |
| HEAVY ROUNDS | 3 | +25% damage, 8% slower fire per rank | trade-off |
| REDLINE | rare | Up to +60% damage as hull runs low | risk |
| SALVAGE | 3 | XP and repair capsules are pulled from farther away | utility |

New evolutions (catalysts always include an upgrade-only option): AEGIS (DEFLECTOR), HIVEMIND (UPLINK), RAILGUN
(HEAVY ROUNDS).

## 5. Bullet sounds

- Wall bounces get their own soft tick (was the enemy hit sound at 0.75 volume, one per bounce).
- Generic `Audio/SoundThrottle`: one voice per 45 ms window per sound, a cap on overlapping voices, and a duck when many
  play close together. Used for shots (same rule as before), bounces, enemy hits, crits and explosions.
- Before/after audio rendered offline from recorded sound requests of a dense BOUNCING build.

## 6. Endgame (DESIGN, waiting for the user's answer)

Proposal (coordinator default): OVERCLOCK.

- When every upgrade the loadout can use is maxed, level-ups offer OVERCLOCK cards: small stacking bonuses with no cap
  (+4% damage, +3% fire rate, +5% shot speed, +1 max hull every 3 picks, +6% pickup range...). Three per level-up,
  REROLL and BANISH still work.
- LOOP CHOICE: at the end of each boss loop (after the loop's last boss), a 1-of-3 card screen of LOOP MODIFIERS that
  make the next loop harder for more score and CORE, e.g. FAST SPAWNS (x1.25 spawn rate, +20% score), ARMORED (+30%
  enemy health, +20%), VOLATILE (enemies leave a small blast on death, +25%), NO REPAIRS (no capsules, +30%),
  ELITE SURGE (more elites, +25%). Modifiers stack across loops.
- Bosses mutate per loop: loop 2 = today's HARD MODE, loop 3+ adds one mutation per loop from a table (faster tells
  stay readable: more projectiles, a second phase action, an escort pair).
- The run summary and the leaderboards record the loop reached.
- Saves: loop reached per tier in `vector_arcade.json` through a versioned field (owned by this branch for this one
  field), leaderboard entry gets a `loop` column (vr2-ui owns the screen).

## Generic pieces added

- `Mechanics/Difficulty`: `ScaledOnSpawnComponent`, `SpawnScalingSystem` (scales health of new hostile bodies once).
- `Mechanics/Audio/SoundThrottle` (grouping window, voice cap, density duck) and `SoundEventRecorder`/`SfxSceneRenderer`
  (record sound requests, mix them offline to a WAV).
- `Mechanics/Stats`: `StatsComponent.HitShields` (a hit consumed by a shield deals nothing) + `ShieldRechargeComponent`.
