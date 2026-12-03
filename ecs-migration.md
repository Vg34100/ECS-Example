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

## Next extraction slices

1. Keep reducing Eye/Worm/Brain phase recipes into data; their clocks and emitted spawn/telegraph actions now use generic phase/action components.
2. Extract persistent-currency and equipped-modifier application systems. Keep save-file format and prices prototype-owned.
3. Remove superseded Arena-only components/systems, add focused system tests, then run an interactive Vector Arena regression pass.

## Guardrails

- Shared mechanics must not draw Vector Arena visuals or refer to `ArenaEnemyRole`/`ArenaBossKind`.
- Prototype adapters may choose colors, glyphs, names, spawn recipes, and balance values.
- Add new reusable behavior as small components and systems before adding role checks to `ArenaSystems.cs`.
