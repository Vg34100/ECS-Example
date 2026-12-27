# VECTOR balance targets (PROPOSED, 2026-12-27)

Status: **proposal for the user to accept or change.** Nothing here is enforced yet except where a test is named.
The overall difficulty the user likes today is the baseline: these targets describe it and guard it, they do not move it.

How to check them:
- Real play: run log in `%LOCALAPPDATA%\VectorArena\runs\` -> `python3 tools/vector-runs.py <that folder>`.
- Model: `ECS-Base.exe --balance-export balance.json` -> `python3 tools/vector-balance.py balance.json --sim <sim dir>`.
- Simulator: `python3 tools/vector-sim.py run --exe <ECS-Base.exe> --out <dir>` then `report <dir>`.
  The bots are a rough skill model, not people: use them for relative changes (before/after), never as the truth about
  how hard the game is. Real run logs win over the simulator every time.

## 1. Run length and death waves (Arcade, VOLTAGE 0)

| Who | Target median death wave | Target median run | Today (simulator, 2026-12-27) |
|---|---|---|---|
| First runs (real players, runs 1-5) | wave 6-10 (past the first boss half the time) | 2-4 min | not measured yet: needs run logs |
| Settled player (runs 20+) | wave 12-20 | 4-8 min | not measured yet |
| Strong player | wave 25+ (second loop) | 10+ min | not measured yet |

Proposed guards:
- No single wave should take more than 25% of all deaths across a player's runs (a spike). Boss waves may take up to 35%.
- The wave-5 WATCHER should be won by a settled player at least 80% of the time.
- Death waves should spread out: the 10th-90th percentile range should cover at least 6 waves.

## 2. Fairness: what kills the player

- No single enemy role should land more than 25% of last hits over 20+ runs (bosses excepted on their wave).
- "Unknown"/"Hazard" last hits should stay under 10% (if higher, the player cannot tell what killed them).
- Hits taken per cleared normal wave: median under 1.0 before wave 10.

## 3. Weapons (model: `vector-balance.py`, DPS as primary)

- Every weapon's single-target DPS **or** crowd DPS within 0.6x-1.5x of the median (`[outlier-*]` flags).
  Today: none flagged on both measures. BURST SHOT and SINGLE SHOT sit at 1.68x on single target (fine: no crowd hits).
- Every upgrade rank worth at least 5% DPS on every weapon it is offered for (`[weak-rank]` flags).
  Today: RAPID FIRE fixed by the 2026-12-27 pass (test `RapidFire_EveryWeaponGetsAtLeastFivePercentPerRank`);
  POWER SHOT still under 5% on PIERCER (3.7%) and BOOMERANG (4.5%): see proposal P1.
- No card offered that changes nothing for the loadout (test `Offers_NoProjectileCardsWithoutAProjectileWeapon`).

## 4. Level-ups

- Pick rate of any card between 15% and 70% over 50+ real offers (outside = too weak / too strong or confusing).
- Median think time per level-up under 6 s (longer = the cards are hard to read).
- Pick lift (simulator, random picks): no card above +3 waves median lift at a fixed skill (a must-pick) and none below -2.

## 5. Bosses

| Boss | Target median fight (settled player) | Proposed hard cap |
|---|---|---|
| WATCHER (wave 5) | 20-35 s | 60 s |
| DIVIDER / FALSE MIND (10, 15) | 20-40 s | 75 s |
| KING / INSECT (20, 25) | 25-45 s | 90 s |

## 6. REWRITE

- Settled players should finish 2+ REWRITEs per Arcade run on average (it is the core verb).
- Cancel rate under 50% of starts (higher = channel too long or too fragile).

## 7. Feel numbers (pinned by tests, change on purpose only)

- Fire, dash and movement act on the frame the input goes down (0 frames of added latency; `Latency_FireDashAndMoveActOnTheFramePressed`).
- Dash: 0.65 s cooldown, 12 steps of dash at 500 px/s, 0.24 s i-frames. Move speed 155, ~6 frames to 90% speed.
- Player 10 HP, 0.65 s hit i-frames. Enemy and boss health, weapon damage/cooldown and wave pacing: `BalanceTests.Pins_*`.

## Proposals not applied (bigger curve changes, the user decides)

- **P1 POWER SHOT is weak everywhere** (+3.7% to +12% DPS per rank; RAPID FIRE on SINGLE SHOT is +14% to +33%).
  It adds +1 to the shared damage stat, of which only 20% (shots) / 45% (rays) / 35% (blasts) reaches a round.
  Option: +8% of the weapon's own damage per rank as a separate multiplier (Story firmware unchanged).
- **P2 Late waves are a straight line**: spawn count 4 + 2 x wave and enemy health that never scales means the threat
  curve flattens in mean health after wave ~10 while builds keep growing (threat/power falls from ~0.75 to ~0.5 by wave 15
  in the model). If the user wants late runs tighter, scale health by loop instead of adding bodies.
- **P3 Level-up offers use an unseeded shared random** outside DAILY: a seeded per-world stream (like DAILY's) would make
  runs reproducible for bug reports and the simulator.
