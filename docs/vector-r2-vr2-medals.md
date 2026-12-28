# VECTOR round 2: medals, medal rewards, Expert mode (vr2-medals)

Approved by the user (hub, 2026-12-27): three medals per Story mission, SCORE (beat the par score), CLEAN (at most
1 hit), KEEP (lose no ally); medals add up across the campaign and pay out ship colors, one new ship, EXPERT MODE and
the true-ending route.

## Read API for other branches
- `StoryMedals.For(missionId)` -> `StoryMedalInfo` (row, best medals normal / Expert, best scores). vr2-routes' route
  map reads it for node tooltips.
- `StoryMedals.Total`, `StoryMedals.TotalForAct(act)`, `StoryMedalRewards.IsEarned(id)`, `StoryExpert.IsUnlocked`,
  `StoryExpert.Selected` / `StoryExpert.Toggle()` (the route map can show the toggle the same way mission select does).
- True-ending route: `StoryMedalRewards.RouteUnlocker` (an `IStoryRouteUnlocker`). Until vr2-routes' `StoryRoutes` is
  merged it is a `PendingRouteUnlocker` that remembers the id; after the merge one line wires it to
  `StoryRoutes.Unlock(id)`. The id is `StoryMedalRewards.TrueEndingRoute` = `"the-key"` (= `StoryRoutes.TrueEndingId`).
- The six route missions from docs/vector-r2-vr2-routes.md already have rows (par 0 = worked out from the mission's own
  par time when it is registered).

## Medal rules (data: `Data/StoryMedals.cs`, one row per mission id)
- SCORE: the mission's Story score >= its par score. Story score (new, shown on the debrief):
  `1000 clear + 25 per kill + 50 per REWRITE + time bonus + 300 per ship left`, time bonus = `1500 x (2 - time / par time)`
  clamped to 0..3000 (1500 at par time, 3000 at an instant clear, 0 at twice the par time).
  Par score = the score of a clear at 75% of the par time with all ships, the row's expected kills and rewrites,
  rounded to 50. Expected kills come from the mission scripts' spawn timers and caps (no Story simulator exists);
  the user's real clears (M1 28.7 s, M2 51.1 s) beat those pars comfortably, so a good first clear gets SCORE about
  half the time and mastery needs a fast, clean, full-kill run.
- CLEAN: at most 1 hit taken (every health drop counts; a ship lost counts as its hit).
- KEEP: rule per row. `NoAllyLost`: at least one REWRITE and no rewritten ally destroyed or taken back (wearing out,
  being replaced at the cap and the mission ending do not count). `NoShipLost` is the substitute where allies are not a
  real option (boss duels whose only rewritable targets are objects or the boss itself).
- Missing row (a mission added later): a default row from the mission's own par time, so the game never breaks; a test
  makes sure every registered mission has a real row.

## EXPERT MODE (after the ending)
- Unlocked by the medal track (needs the campaign complete too). Toggled on mission select (Q / LB) and kept in
  vector_medals.json; the mission title card and the objective panel say EXPERT.
- Remix layer, applied by one hook line in `ArenaStorySystem.BeginCurrentMission` (`StoryExpert.OnMissionBegin`) and a
  system that watches spawns (`Systems/StoryExpertSystem`): every Nth plain hostile becomes an ELITE (x2 health,
  bigger, gold rim), every Mth brings a REINFORCEMENT of a harder role from the act's table, bosses spawned through
  `ArenaBossSystem.SpawnBoss` use their HARD MODE version (one hook line), and the custom Story bosses (THE WATCHER,
  ECHO) run a remixed recipe (generic `Combat/Data/BossPatternRemix`: faster steps, denser volleys, one extra phase
  where the recipe allows it). Numbers in `Data/StoryExpertTuning.cs`.
- Its own medal set (same rules, tighter pars: par time x0.8 and par score x1.2), saved separately.

## Rewards (`Data/StoryMedalRewards.cs`, total = Story medals + Expert medals)
| Medals | Reward |
|---|---|
| 3 | SIGNAL colors (each ship in its own accent) |
| 9 | DAWN colors |
| 16 | HALO, the new ship |
| 24 | EXPERT MODE (and the campaign finished) |
| 32 | MINT colors |
| 40 | TRUE ENDING route |
| 50 | ROSE colors |
| 70 | CHROME colors |
| 90 | GOLD colors (all 45 + 45 medals of the 15 main missions; the route missions add more) |

## New ship: HALO (`ArenaShip.Halo`, appended)
COVER: a hit on HALO breaks its oldest REWRITE ally instead (the ally shatters, HALO takes nothing and gets a short
blink of invulnerability). Cost: REWRITE channels take 25% longer. With no allies a hit lands as normal. REWRITE as a
shield is new: TETHER is about more allies, PRISM shoots through them, ECHO spends a slot. Unlock: the medal track
only (no challenge). Numbers in `ArenaShipTuning.Halo*`. Generic piece: `StatsSystem.Intercept`
(a damage interceptor hook that may cancel or reduce a hit before it lands).

## Ship colors
Palettes in `Data/ArenaShipColors.cs` (CLASSIC white is the default for every ship). On the SHIPS screen Q / E
(LB / RB) cycles the selected ship's unlocked colors; the choice per ship is saved in vector_medals.json and applied to
the hull at launch (`ArenaShips.Apply`).

## Screens
- Debrief (14): Story score, the three medals with a reveal (new ones pop in turn, `JingleKind.Unlock` once), best
  medals for the mission. Generic results-layout fields (`ResultMedal*` on `UISelectionMenuComponent`).
- MEDALS (screen 28): pages STORY / EXPERT / REWARDS (Q / E or left / right): per-act totals, per-mission rows with the
  three medals, best score and par, and the reward track with the next reward. Opened from mission select (E / RB).

## Save
`vector_medals.json` (SafeSaveFile via `FileTextSaveStore`, in-memory in tests): version 1, per mission best medal
masks and scores (normal and Expert), Expert toggle, hull color per ship, rewards already announced.

## Generic pieces added
- `Stats/Systems/StatsSystem.Intercept` (pre-damage hook).
- `Combat/Data/BossPatternRemix` (scale/densify a boss recipe, optional extra phase).
- `UI` results layout: optional medal strip and score line.

## Edits outside my files (kept to one line each)
- `ArenaStorySystem.BeginCurrentMission`: `StoryExpert.OnMissionBegin(...)`.
- `ArenaBossSystem.SpawnBoss`: `hard |= StoryExpert.BossesHard(world)`.
- `ArenaRewrite.Release` / `ArenaRewriteCasters` take back: note an ally lost.
- `ArenaShips.Apply`: hull color. `VectorArenaConfig` / `ArenaSimPipeline`: new systems + the interceptor.

## Footage keys
Scenario keys (sandboxed saves only): `medals:N` (seed N Story medals in mission order, those missions marked played),
`expert:on` (campaign finished + EXPERT MODE on, achievements caught up silently), `color:<id>` or
`color:Vector@mint+Needle@dawn`. Screen keys `medals`, `medals-expert`, `medals-rewards`; `debrief` shows a sample
medal strip. Stdout lines `[medals] ...`, `[expert] ...`, `[halo] ...` (DevMode).
