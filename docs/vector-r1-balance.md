# VECTOR round 1: balance lab (vr1-balance)

Goal: measure before tuning. The user plays; the game writes a run log; tools turn the logs, the real data tables and
a fast headless simulator into numbers. Only clear problems get changed this round; anything that moves the overall
difficulty is proposed, not applied.

## What gets built
1. **Run log** (ships first). Generic `Mechanics/Telemetry` (JSON-lines writer `RunLog`, stores: file with date names and
   rotation to 200 runs, memory for tests). Generic hook `StatsSystem.Damaged` (every hit: target, damage, health left,
   source); `CombatSystem` now passes the projectile as the source. VECTOR glue `VectorArena/Telemetry`:
   `ArenaTelemetrySystem` watches run state each frame (cheap compares) and writes run start (mode, VOLTAGE, ship, kit,
   modules, settings), waves (time, kills by role and by weapon, hits), level-up offers/rerolls/picks with decision time,
   every hit taken (source role, damage, health left), heals, REWRITE start/done/cancel/reject, ally losses, boss start/
   phase/end, pauses and the end (death + killer, mission result, mode finish, abandoned). Shots, blasts and beams carry
   an `ArenaDamageTagComponent` naming the weapon/ability; enemy shots are named after the shooter. Files:
   `%LOCALAPPDATA%\VectorArena\runs\<date>-<n>.jsonl` (autoplay: its sandbox; tests: memory). No network.
   `tools/vector-runs.py <dir>` summarizes them.
2. **Math model.** `ECS-Base.exe vector --balance-export <file>` dumps the real tables (weapons, abilities, upgrade
   steps, enemies as spawned, bosses, VOLTAGE, ships, modes, evolutions, wave director) to JSON, so the model never drifts.
   `tools/vector-balance.py` computes DPS per weapon x upgrade stack, time-to-kill per enemy, wave threat vs player power,
   ability uptime, and flags outliers (> 1.5x or < 0.6x of the class median), dead cards and cliffs. HTML + PNG charts.
3. **Headless simulator.** `ECS-Base.exe vector --simulate ...` runs the real gameplay systems without graphics at full
   speed with a skill-model bot (aim error, reaction delay, dodge quality, REWRITE use, pick policy). Each simulated run
   writes the same run log, so the same tool reads player runs and bot runs. Many processes in parallel.
4. **Targets** `docs/vector-balance-targets.md` (PROPOSED).
5. **First tuning pass**: only dominated/useless options, extreme outliers, broken cliffs; before/after with evidence.
6. **Number checks**: input-to-action latency in frames, dash timings, a pin test for key balance numbers.

## Ownership
Numbers in balance tables, telemetry, simulator and tools only. Feel timings (hit-stop, shake), audio and Settings rows
belong to the other round-1 agents.
