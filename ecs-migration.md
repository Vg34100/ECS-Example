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
  Vector's King and Insect are pure recipes (`VectorArena/Data/ArenaBossRecipes.cs`); their action IDs are handled in
  `VectorArena/Bosses/ArenaBossPatternActions.cs`.
  How the older bosses map onto it (not migrated yet):
  Watcher = one phase of `Windup(Target, "eye-tell") → Dash(Keep, 340, "eye-dash")` x3 then `Hold 1.25`;
  False Mind = phase "SHIELDED" (Hold + teleport actions) left via `RequestedPhase` when creepers die, then phase "CLONES";
  Divider = controller with `PeriodicBossActionComponent`s (its body is segments, so it needs no runner).

## Next extraction slices

1. Move Eye/Worm/Brain onto `BossPatternRecipe` (see mapping above) and delete `BossPhaseSequenceComponent`/`ArenaBrainSystem` state machines.
2. Extract persistent-currency and equipped-modifier application systems. Keep save-file format and prices prototype-owned.
3. Remove superseded Arena-only components/systems, add focused system tests, then run an interactive Vector Arena regression pass.

## Guardrails

- Shared mechanics must not draw Vector Arena visuals or refer to `ArenaEnemyRole`/`ArenaBossKind`.
- Prototype adapters may choose colors, glyphs, names, spawn recipes, and balance values.
- Add new reusable behavior as small components and systems before adding role checks to `ArenaSystems.cs`.
