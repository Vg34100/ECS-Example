# VECTOR round 1: store readiness (vr1-store)

Goal: get VECTOR ready for a free itch.io demo (Steam later, no SDK yet, no network features).

## Plan
1. **Achievements** (44). Generic `Mechanics/Achievements` (definitions with platform-safe ids, record + counters,
   tracker, `IAchievementBackend` hook for Steamworks later; no VECTOR refs). VECTOR table `Data/ArenaAchievements.cs`:
   each row measures progress from saves that already exist (Story, Arcade/VOLTAGE, challenge counters, ships, Codex),
   plus a few counters only the achievement save keeps (BOSS RUSH clear, BLITZ wave, ranked DAILY runs, boss beaten on
   1 health). So an old save earns what it already proves, silently, on first load (dated 0, no toast spam).
   Saved in `vector_achievements.json` (SafeSaveFile; in-memory in tests). Never counts or unlocks in the sandbox; DAILY
   counts (challenge counters count in ranked ARCADE and DAILY). Toast over live play (Arcade and Story).
   Screen 25 ACHIEVEMENTS, reached from the home screen's new RECORDS corner button (bottom left).
   Ids map 1:1 to Steamworks API names: `docs/steam-mapping.md`.
2. **Local leaderboards**: generic `Mechanics/Leaderboards` (top-N boards). VECTOR: top 10 per board (ARCADE per VOLTAGE
   tier, DAILY, BOSS RUSH, BLITZ) with date, ship, wave, time, score in its own file `vector_leaderboards.json`
   (vector_arcade.json untouched; old bests copied in once, score only). Screen 26 LEADERBOARDS (Q/E or LB/RB from
   ACHIEVEMENTS, left/right pages boards). Results show "#3 ON THE ... BOARD".
   **DAILY result card** on the results screen: date, seed, ship, score, wave and a share code
   (generic `RunModes/Data/RunShareCode`: `261227-48210-W14-NDL-7K3Q`, 4-char check catches typos).
3. **Steam Deck / controller readiness**: generic `UI/Systems/UITextAudit` (records every string drawn through UIFonts:
   rect, cap height in output pixels; finds text off-frame, overlapping text and text under the size rule). Screen tour at
   1280x800 / 1280x720 / 2560x1440 writes a report per screen. Rule: Valve's Deck guidance, font size at least 9 px at
   1280x800, checked as a capital letter at least 6.5 output px tall (9 x 0.72); a 9 px capital is reported as a comfort
   target, not a failure. A controller-only tour bot (virtual pad) walks every
   menu and back. Layout fixes go in menus/HUD (Settings rows are vr1-juice's).
4. **itch release build**: `tools/release-itch.ps1` builds Release (DevMode off), copies the output, adds README.txt
   (controls, saves, bug reports), zips, then smoke-tests the unzipped copy with hidden autoplay.
5. **Demo scope switch** (off by default): generic `Release/Data/DemoMode` (`--demo` or `demo.txt` beside the exe).
   VECTOR `Data/VectorDemo`: Arcade up to VOLTAGE 3, Story Act I, then a plain END OF THE DEMO card.
6. Tests for all of it (`StoreReadinessTests`).

## Not touched
Balance numbers, audio (the unlock sound is a hook: `ArenaAchievementSystem.UnlockSound`, upgrade chime until
vr1-audio's jingle exists), hit feel, Settings rows. Meta save format unchanged.

## Results (2026-12-27)
- Text audit (bot `screens-audit`, 28 front-end screens + in-run tour): 1280x800 and 1280x720: 0 strings under the
  rule, 0 off-frame; smallest capital 8.8 px (the .62-scale kickers/hints), so many strings sit just under the 9 px
  comfort target. 2560x1440: smallest 17.7 px, nothing flagged. Overlaps flagged only where text is hidden under a
  modal panel (RUN SETUP over the loadout, results over the dimmed loadout): the audit cannot see occlusion.
  No layout fix was needed for the rule.
- Controller-only tour (bot `pad-tour`): 39/39 steps, every menu and back with the D-pad/A/B/LB/RB/START; prompts show
  pad glyphs on every screen visited.
- itch zip: self-contained win-x64, 37.3 MB zipped (88.9 MB, 205 files); hidden smoke run from the unzipped copy clean.
