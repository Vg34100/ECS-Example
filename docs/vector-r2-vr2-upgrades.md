# VECTOR round 2: vr2-upgrades (more upgrades, endless balance, bullet sounds, endgame)

Status: built (2026-12-27) on branch `vector/vr2-upgrades`. The endgame was decided by the user: the Arcade run gets
a finish line (vr2-finale builds the final boss, CASH OUT / LOOP and loop modifiers); this branch adds OVERCLOCK cards
and a loop-aware scaling API for it. A bullet performance pass was added on request.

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

- Health multipliers applied once when a hostile body appears (generic `Difficulty/Systems/SpawnScalingSystem` +
  `ScaledOnSpawnComponent` + `Difficulty/Data/EndlessCurve`; VECTOR picks the curve in `ArenaEndlessScaling.MultiplierFor`).
- Normal enemies: flat to wave 20, then x1.035 per wave, x1.15 per loop (cap x200).
  Bosses (every body and segment): flat to wave 20, then x1.07 per wave, x1.5 per loop (cap x2000).
- Waves 1-15 of loop 0 are exactly 1 (pinned by tests). Never in Story or with `--classic-balance` (sim only).
- Health capsules: the gap between random drops is the base 20 s x (1 + 0.5 x loop).
- Why the hard Eye shows 294 HP: the hard WATCHER is two bodies, each 0.7 x 420 = 294, so the pair has 588 (the run log
  only reported one body). With the new table the wave-55 pair has 588 x 1.07^35 x 1.5 = about 9,400.

### Loop API (for vr2-finale)

- `ArenaEndlessScaling.For(int wave, int loop)` returns a `Step` (EnemyHealth, BossHealth, HealthDropGap). Pure, no world.
- `ArenaRunLoops.LoopFor(World world, int wave)` is the ONE place that says which loop a run is on. Today: the boss
  rotation (`ArenaBossSystem.LoopForWave`, a new loop every 25 waves). When the finish line exists, add an
  `ArenaRunLoopComponent { Loop }` to any entity and raise it on LOOP: it then wins everywhere (spawn scaling, health
  drop gap). If waves restart at 1 after a LOOP, scaling still grows through the loop term (x1.15 enemies, x1.5 bosses
  per loop); if waves keep counting, both terms apply.

### Measurements (simulator, expert bot, greedy picks, BURST SHOT / RAY GUN / DRONE)

God-mode boss fights (median seconds, 4 runs, level estimated for the wave):

| Wave | 25 | 30 | 50 | 55 | 75 | 80 |
|---|---|---|---|---|---|---|
| Before | 8.4 | 4.7 | 2.0 | 2.1 | 1.0 | 1.4 |
| After | 20.5 | 8.9 | 23.2 | 48.6 | 109 | 106 |
| Real run (before) | 7.6 | 3.5 | | 0.6 | 0.33 | |

The bot is about as fast as the user at wave 25 and 2-3x slower late, so a strong player should see roughly 10-25 s
boss fights around wave 50 and 30-50 s in loop 3. Survival from a mid-run start (6 runs each, boss curve x1.06): before,
the bot survived to the 30-wave cap from every start; after, death waves median 40 (start 31), 64 (start 41), 65 (start
56), 80 (start 66): the bot dies in loop 2-3 (the BRAIN boss kills it most often).

## 2. XP curve (`Data/ArenaXpCurve.cs`)

- `Required(level) = 6 + 3 x level` up to level 15 (unchanged early game), then `+ 0.5 x (level - 15)^2` on top.
- Estimate from wave XP: level 31 at wave 40 (was 37), 47 at wave 80 (was 75; the real run had 76).

## 3. Upgrade exhaustion

- Offers never contain a capped card (the old padding with REINFORCED HULL is gone).
- REINFORCED HULL: +1 max hull, filled, 4 ranks (the brief said +2; +1 keeps 4 ranks from doubling a 6-8 hull).
- Repeatable cards (`ArenaRoundUpgrades.Flags`, data flag `Repeatable`): REPAIR (heal 1, only offered when hurt, weight
  0.3), BOUNTY (+4% score per pick), DIVIDEND (+3% CORE per pick, ranked runs only). BOUNTY and DIVIDEND only fill the
  offer when fewer than 3 capped cards are left.

## 4. New round upgrades (append-only enum)

| Upgrade | Ranks | What |
|---|---|---|
| DEFLECTOR | 3 | A shield blocks one hit, recharges in 20/15/11 s |
| REFLECT DASH | rare | Enemy shots you dash through fly back at enemies |
| UPLINK | 3 | REWRITE channel 20% faster per rank |
| LOYALTY | 3 | Allies last 30% longer and are 25% tougher per rank |
| SIDEARM | 3 | Secondary weapon recharge -12% per rank |
| SURGE | rare | Using your ability gives 4 s of 50% faster fire |
| GLASS CANNON | rare | x1.4 damage, max hull -3 (never below 3) |
| HEAVY ROUNDS | 3 | +25% damage, 8% slower fire per rank |
| REDLINE | rare | Up to +60% damage as hull runs low |
| SALVAGE | 3 | XP and repair capsules are pulled from 60 px farther per rank |

New evolutions (each has an upgrade-only catalyst): AEGIS (DEFLECTOR + REINFORCED HULL 2 / REFLECT DASH / SHIELD:
2 shields, a block throws 10 bolts), HIVEMIND (UPLINK + LOYALTY 1 / ABILITY CAPACITOR 2: +1 ally slot), RAILGUN
(HEAVY ROUNDS + PIERCING ROUNDS 2 / PIERCER: +3 pierce, shots 30% faster). Icons via `ArenaUpgradeIcons`, Codex text
in `VectorCodexContent`, sandbox and Codex list the enum automatically, relevance rules in `ArenaUpgradeRelevance`.

## 5. Bullet sounds

- Wall bounces play a soft 30 ms tick (`GenerateBounceTickPcm`) at 0.14 instead of the hit chirp at 0.75.
- Generic `Audio/SoundThrottle` (grouping window, voice cap, density duck); VECTOR rules in `Audio/VectorSfxRules`:
  bounce 45 ms / 3 voices, explosion 30 ms / 4, crit 50 ms / 2, beam enemy hit 40 ms / 3 at 0.35, shots unchanged
  (45 ms). The player-hurt sound is never limited.
- Offline before/after: `--record-sfx` (playtest flag or simulator option) writes the sound requests;
  `ECS-Base.exe --render-sfx-scene <events.txt> <dir>` writes before.wav / after.wav. In the recorded BOUNCING scene the
  mean level dropped from -13.4 dB to -30.1 dB.

## 6. Endgame (decided: finish line by vr2-finale)

- This branch: OVERCLOCK cards (flag `Overclock`): once every capped card the loadout can use is maxed, level-ups offer
  OVERCLOCK DAMAGE (+3%), OVERCLOCK CYCLE (2.5% faster recharge, floor 50%), OVERCLOCK THRUST (+15 shot speed),
  OVERCLOCK PLATING (+1 max hull, up to 4), plus REPAIR / BOUNTY / DIVIDEND. Loop-aware scaling API above.
- vr2-finale: final boss, RUN COMPLETE with CASH OUT / LOOP, loop modifiers, boss twists.

## 7. Performance (bullet-heavy builds)

- `CombatSystem`: enemies are gathered once per frame into `Collision/Data/SpatialGrid`; each player shot tests only the
  enemies near it, in the same order the old full scan used (identical results). The per-hit console line is gone.
- `HomingSystem`: targets gathered once per frame. `ArenaCombatSystem`: removal set instead of list scans, False Mind
  ghosts gathered once. `ArenaPickupSystem`: meta save looked up once per frame instead of once per pickup.
- Projectile budget: `ProjectileSplitSystem.Budget` (VECTOR 240 live player projectiles): past it, split children merge
  (fewer shards, same total damage, same fan width).
- Measured (Release simulator, maxed BURST SHOT + split / cluster / hailstorm / bounce / pierce / homing, wave 30):
  top-15 systems 10.2-12.3 ms per frame before, 1.8-5.0 after; CombatSystem 3.1 -> 0.12, HomingSystem 2.4 -> under 0.09.
- Dev tool: `Core/FrameProfiler` + playtest flag `--perf` ([perf] lines with per-system ms, p95 and worst frame).

## Generic pieces added

- `Mechanics/Difficulty`: `ScaledOnSpawnComponent`, `SpawnScalingSystem` (scales health of new hostile bodies once).
- `Mechanics/Audio/SoundThrottle` (grouping window, voice cap, density duck) and `SoundEventRecorder`/`SfxSceneRenderer`
  (record sound requests, mix them offline to a WAV; VECTOR scene in `VectorSfxScene`).
- `Mechanics/Stats`: `StatsComponent.HitShields` (a hit consumed by a shield deals nothing) + `HitShieldRechargeComponent`
  / `HitShieldSystem`.
- `Mechanics/Collision/Data/SpatialGrid`, `Mechanics/Core/FrameProfiler`, `ProjectileSplitSystem.Budget`.
