# Reusable ECS migration

## Completed foundation

- Factions, target acquisition, chase, range-keeping, target orbiting, charging, entity following, and parent orbiting.
- Timed targeted fire, radial patterns, proximity detonation, projectile requests, area damage, line damage, telegraphed line hazards, death splitting, temporary ally protection, and boss phase/presentation metadata.
- UI screen/cursor/input-command primitives and shared earned-experience state. Vector Arena's front-end and level-up selection now consume those commands.
- Vector Arena now consumes the shared follow/orbit systems for Worm links and Brain decoys; its basic chasers, charger, and ranged attackers also consume shared AI/combat data.
- **Enemy AI fully extracted (2026-12-03).** `ArenaEnemySystem` is gone. Enemy roles are recipes in `VectorArena/Data/ArenaEnemyRecipes.cs` built from shared parts:
  `Navigation/` (`NavigationField` wall-aware routing, `NavigationAgentComponent`, `NavigationAssistComponent` for boss wall-sliding),
  `AI/` (`TargetMovementSystem` chase/keep-range+strafe/orbit, `MoveTargetOverrideComponent`, `LeapAttackComponent`),
  `Combat/` (`ProximityFuseComponent`, `TimedLineAttackComponent`), `Movement/AnchoredComponent`.
  Vector keeps only its gate (`ArenaEnemyAi.IsSuspended`), relay targeting, contact cooldown and colour tells.

- **Data-driven boss phase recipes (2026-12-03).** `Combat/Components/BossPatternComponents.cs` + `Combat/Systems/BossPatternSystem.cs`:
  a boss is a `BossPatternRecipe` = phases (`Loops`, optional `ExitBelowHealth`) of `BossPatternStep`s
  (`Hold`, `Windup`, `Hop`, `Dash`, `Reposition`, `Hover`; aim `Keep`/`Target`/`LaneAcross`; optional fire overlay; `ActionId`/`EndActionId`
  emitted as `BossActionRequestComponent` for the prototype to telegraph/spawn). `BossPatternRunnerComponent.RequestedPhase` lets a
  prototype force a phase change (e.g. "all creepers dead"). Also generic: `PeriodicBossActionComponent`, `ScaleWithHealthComponent`
  (collider shrinks with health), `Movement/ConfusionZoneComponent` + `MovementConfusionComponent` (reversed movement input).
  All five Vector bosses run on it (`VectorArena/Data/ArenaBossRecipes.cs`); their action IDs are handled in
  `VectorArena/Bosses/ArenaBossPatternActions.cs`.
- **Watcher / Divider / False Mind moved onto the boss format (2026-12-04).** `BossPhaseSequenceComponent`, `BossPhaseComponent`,
  `BossPhaseSequenceSystem`, `ArenaWormControllerComponent` and the per-boss state machines in `ArenaBossSystem`/`ArenaBrainSystem` are gone.
  Shared additions (all generic):
  - `BossStepKind.Coast`: the runner leaves velocity alone (an action handler launched the body, or a chase component drives it).
  - `BossPatternStep.DurationJitter`: random extra seconds each time a step starts.
  - `BossPatternRunnerComponent.InterruptStep` (+ `RequestedPhase`): switch phase on the next update instead of at the step boundary;
    the abandoned step's `EndActionId` is not emitted. `BossPatternRecipe.PhaseIndex(name)` finds a phase.
  - `Stats/HealthPoolComponent` + `HealthPoolMemberComponent(ownerId)` + `HealthPoolSystem`: the owner's health is the sum of its parts.
  Mapping:
  - Watcher = one phase of Coast steps `eye-tell .28 / eye-dash .42` x3 + `eye-recover 1.25` (`WatcherChain` also builds the Story
    variants). The eye-* handlers set the velocity once (nav-routed dash at 340, recover drift at 35) and it persists, bent along walls by
    `NavigationAssist`, exactly as before. Not `Windup`/`Dash` steps: Windup would drive the Hard shooter Watcher's own `AttackWindupComponent`,
    and Dash rewrites velocity every frame and stops at the bounds, which changes the wall-slide path. Hard: second Watcher = runner delay 2.3 s.
  - False Mind = phase SHIELDED (`mind-teleport-tell` .72 then `mind-teleport`, `mind-drift` 4.0 + 0.8 jitter, looping) and CLONES
    (chase 2.2 s, then forever: Hold .72 `mind-clone-tell` / `mind-clones`, chase 3.1 + .75). `ArenaBrainSystem` keeps the Vector-only bits:
    the creeper shield (damage immunity; all creepers dead => `RequestedPhase = CLONES` + `InterruptStep`, `ChaseTargetComponent(74)`),
    the 18 px/s position drift during the `mind-drift` step, and creeper/ghost movement.
  - Divider = controller with `HealthPoolComponent`; segments are pool members (Hard brood is not). Hard brood stays a `PeriodicBossActionComponent`.
  Known differences: timelines start one frame (16 ms) later because the runner sits earlier in the pipeline than the old clock (same spacing);
  the Watcher/False Mind clocks now pause behind the pause and level-up screens like every other enemy (the old clock kept running and
  could fire dashes/teleports behind the menu). Characterization tests: `ECS-Base.Tests/BossMigrationTests.cs`.

- **Persistent currency + equipped modifiers (2026-12-04).** New shared `Mechanics/Economy/`:
  `CurrencyWalletComponent` / `CurrencyWallet` (can-afford, earn, spend that fails safely, `TryBuyRank` for capped ranks),
  `ModifierSetComponent` / `ModifierFlags` (owned/equipped by catalog index; the int masks are only storage),
  `Data/StatModifier` + `ModifierDefinition` (Add/Multiply/Set on a named stat) and `ModifierApplier.Resolve` (base value + active entries -> value).
  Vector's meta modules are data: `VectorArena/Data/ArenaMetaModules.cs` (name, description, price, look, effect per module; stat ids in `ArenaMetaStats`).
  `ApplyToPlayer`, the pickup magnet and the score multiplier resolve stats through it; the shop/inventory/run reward use the wallet and flags.
  Story firmware (`TryBuyRank`) and printer unlocks (`ModifierFlags.TryPurchase`) use the same pieces. Save formats untouched
  (`ArenaMetaProgressionComponent` keeps its fields; `ToSaveJson`/`ParseSaveJson`/`RestoreSaved` are the format boundary, covered by `MetaEconomyTests`).
  Removed: the write-only `Progression.UnlockStateComponent` mirror.

## Next extraction slices

1. ~~Move Eye/Worm/Brain onto `BossPatternRecipe`~~ (done 2026-12-04, see above).
2. ~~Extract persistent-currency and equipped-modifier application systems.~~ Done (see above). Left: Story firmware *effects* (`ArenaStorySystem` player setup) and round upgrades (`ArenaShotUpgrades`) could also resolve through `ModifierApplier`.
3. ~~Remove superseded Arena-only components/systems~~ (done 2026-12-04: energy evolution, Story trench leftovers, unused helpers). Still wanted: an interactive (human) Vector regression pass; autoplay regression runs of every boss + settings were clean.

## Guardrails

- Shared mechanics must not draw Vector Arena visuals or refer to `ArenaEnemyRole`/`ArenaBossKind`.
- Prototype adapters may choose colors, glyphs, names, spawn recipes, and balance values.
- Add new reusable behavior as small components and systems before adding role checks to `ArenaSystems.cs`.
