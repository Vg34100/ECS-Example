# Reusable ECS migration

## Completed foundation

- Factions, target acquisition, chase, range-keeping, target orbiting, charging, entity following, and parent orbiting.
- Timed targeted fire, projectile requests, area damage, line damage, death splitting, and boss phase/presentation metadata.
- UI screen/cursor/input-command primitives and shared earned-experience state.
- Vector Arena now consumes the shared follow/orbit systems for Worm links and Brain decoys; its basic chasers, charger, and ranged attackers also consume shared AI/combat data.

## Next extraction slices

1. Replace remaining Vector Arena special-role branches (bomber, spikes, shielder, sweeper) with generic action/effect components and thin visual adapters.
2. Turn Eye/Worm/Brain phase switches into content definitions plus generic phase transitions, child spawn requests, and boss encounter state.
3. Migrate Vector Arena's front-end/loadout and level-up menus onto the shared UI navigation commands; keep Arena-specific layout and labels as content.
4. Extract loadout slot, unlock, equipped-modifier, and persistent-currency components/systems. Keep save-file format and prices prototype-owned.
5. Remove superseded Arena-only components/systems, add focused system tests, then run an interactive Vector Arena regression pass.

## Guardrails

- Shared mechanics must not draw Vector Arena visuals or refer to `ArenaEnemyRole`/`ArenaBossKind`.
- Prototype adapters may choose colors, glyphs, names, spawn recipes, and balance values.
- Add new reusable behavior as small components and systems before adding role checks to `ArenaSystems.cs`.
