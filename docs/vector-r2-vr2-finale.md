# VECTOR round 2: Arcade finish line, final bosses, CASH OUT / LOOP (vr2-finale)

Status: built (2026-12-27) on branch `vector/vr2-finale`.

## User decisions this builds on

- After a run to wave 80: "after wave 80, im not really sure what there is to do". Approved a Hades / Gungeon / Risk of
  Rain style finish: a FINAL FIGHT, RUN COMPLETE, then CASH OUT or LOOP. Looping is the endless part (no separate mode).
- Three ORIGINAL final bosses in the spirit of the Terraria-style roster (Eye, Worm, Brain, King, Insect): THE ARCHITECT
  (Moon Lord spirit), THE FIREWALL (Wall of Flesh spirit), THE PRISM QUEEN (Empress of Light spirit). Two are the random
  final fight, the third is a secret harder fight. Which one is secret is pending: one data flag, default PRISM QUEEN.

## The run, start to finish (ARCADE)

1. Waves 1-39 as today (boss every 5th wave). The final wave is ONE number: `ArenaFinaleRules.FinalWave` (40), read
   through `ArenaFinaleHooks.FinalWave(world)` so vr2-sectors' `ArenaBossRotation.FinalWave` can replace it at merge.
2. Wave 40 has no regular enemies: FINAL WAVE banner, then the final boss (random from the pool, or the secret one).
3. Final boss down: slow motion, the arena clears, then RUN COMPLETE (victory panel: boss, wave, time, score, CORE
   banked, loop, VOLTAGE tier completed).
4. CASH OUT or LOOP (two big cards).
   - CASH OUT: the run ends (results say RUN COMPLETE), pays CORE with the completion bonus, records the loops.
   - LOOP: pick 1 of 3 LOOP MODIFIERS (data table), the run continues at wave 41 (loop 2) with every boss in HARD MODE,
     and the final boss returns on wave 80 with a twist. Modifiers stack across loops and raise the score and CORE
     multipliers. Looping repeats forever.
5. Dying at any point is a normal game over; completed loops still count (CORE bonus is banked per final boss).

Wave numbers keep counting (41, 42...), so best wave, achievements, the HARD MODE rule and vr2-upgrades' scaling keep
working; the boss rotation inside a loop uses the loop-local wave (`ArenaFinaleHooks.RotationWave`). The HUD shows a LOOP
tag.

Modes: ARCADE = all of the above (secret available). DAILY = finale and loops too (final boss picked from the day's
seeded stream), no secret (DAILY has no repair capsules). BOSS RUSH and BLITZ: unchanged (BOSS RUSH already ends on its
own rule, BLITZ on the clock). Story and the sandbox: never.

## Final bosses (recipes in the existing BossPattern format, actions `finale.*`)

- THE ARCHITECT: a giant wireframe figure rises out of the grid behind the arena, bigger than the screen. Two hands, an
  eye and a core, each its own target (one health bar over all parts). HANDS: slams with a marked landing spot and a
  short shockwave, sweeping beams in a staggered band. EYE (hands gone): the eye opens: gapped rings, aimed fans, a
  spiral. CORE (eye gone): core exposed, the arena walls fold in (shared ShrinkingBounds), spirals and a beam cross. A
  destroyed hand drops a SEVERED HAND for a few seconds: REWRITE it and it fights for you. Twists: loop 2 a third hand,
  loop 3 the eye adds a spiral, then more arms.
- THE FIREWALL: a wall of vector code advances across the arena and pushes you toward the far edge. Two eyes fire
  telegraphed beams, the mouth spits enemies, turrets open on the wall and fire aimed shots. From 60% faster with fresh
  turrets; from 30% a second wall comes from the other side and the arena wraps top to bottom. Twists: faster wall and
  more spit, then the second wall from 60%.
- THE PRISM QUEEN: fast and graceful, a pure skill check: rainbow spirals, rings of sword lances closing on you, dashes
  across the screen, prism bursts and lance grids; the last phase counter-rotates two spirals. Twists: more spiral arms,
  more lances, longer dash chains.
- Secret condition (default): reach the final wave without collecting a repair capsule in that loop (having played the
  loop, not warped). Hint: a radio line at wave 30 while the condition holds, and the Codex entry (hidden until found).

## Loop modifiers (data: `Data/ArenaLoopModifiers.cs`)

SWARM (more enemies), HARDENED (enemy health), OVERCLOCK (enemy speed), NO REPAIRS (no capsules; not offered in DAILY),
ELITE SURGE (more elites), BOSS FURY (boss health), GLASS HULL (max hull -2, never below 3). Each adds to the score and
CORE multipliers; they stack.

## Generic pieces (no VECTOR references)

- `Mechanics/BossParts`: parts attached to an owner at an offset (held / free), removed with the owner.
- `Mechanics/BulletPatterns`: spiral emitters (arms, turn rate, interval) and ring/fan direction helpers; the game
  supplies the spawn delegate (VECTOR tints the shots).
- `Mechanics/Hazards` advancing wall (moves to a limit, pushes marked bodies to the open side, contact damage with a
  cooldown) and `Mechanics/Movement` wrap-around area (marked bodies leaving one edge come in on the other).
- `Stats/HealthPool`: optional fixed maximum (the bar of a multi-part boss never refills when a part is destroyed).

## Saves

New file `vector_finale.json` (SafeSaveFile, in-memory store in tests): runs completed, tiers completed, best loop per
mode, final bosses beaten, secret found. Leaderboard entries get a `Loops` field (old files load with 0).

## Hooks into other branches (one place each, wired at merge)

See "Merge notes" below.

## Merge notes

- **vr2-sectors**: when `ArenaBossRotation.FinalWave` exists, make `ArenaFinaleHooks.FinalWave(world)` return it (one
  line in `Systems/ArenaFinale.cs`). `ArenaBossSystem` asks `ArenaFinale.TrySpawnFinal` first and passes
  `ArenaFinaleHooks.RotationWave(world, wave)` to `BossForWave`; keep both calls if sectors rewrites that block.
  `ArenaBossKind` here appends Architect, Firewall, PrismQueen after Chorus; if sectors also appends (Echo), keep both
  and order them by merge order (the codex and saves store names, not numbers, so any append order works).
  `ArenaChallengeSystem` credits `BossForWave(BossSpawnedWave)`: on a final wave or a looped wave that names the wrong
  boss (sectors owns that code; suggest crediting the `ArenaBossComponent.Kind` that died).
- **vr2-upgrades**: the loop count for endless scaling is `ArenaFinaleHooks.LoopsCompleted(world)`.
- **vr2-ui**: `ArenaMetaSystem.Records.cs` gets one line (`entry.Loops = ...`) and a LOOPS detail; `LeaderboardEntry`
  gets `Loops` after `Wave` (vr2-ui adds `Parts` after `Order`: both are plain new properties, take both).
- Music: the final-fight track lives in its own lazy list `VectorMusicTracks.Finale` (the pinned `All` and the
  `Everything` count stay as they were).
- Simulator: every new gameplay system is in `ArenaSimPipeline`; the simulated world carries
  `ArenaFinaleAutoCashOutComponent`, so a bot that wins cashes out.
