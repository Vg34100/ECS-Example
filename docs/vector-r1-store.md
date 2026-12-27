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
   1280x800 / 1280x720 / 2560x1440 writes a report per screen. Rule: a capital letter must be at least 9 output pixels
   tall at 1280x800 (Valve's Deck guidance, read as cap height). A controller-only tour bot (virtual pad) walks every
   menu and back. Layout fixes go in menus/HUD (Settings rows are vr1-juice's).
4. **itch release build**: `tools/release-itch.ps1` builds Release (DevMode off), copies the output, adds README.txt
   (controls, saves, bug reports), zips, then smoke-tests the unzipped copy with hidden autoplay.
5. **Demo scope switch** (off by default): generic `Release/Data/DemoMode` (`--demo` or `demo.txt` beside the exe).
   VECTOR `Data/VectorDemo`: Arcade up to VOLTAGE 3, Story Act I, then a plain END OF THE DEMO card.
6. Tests for all of it (`StoreReadinessTests`).

## Not touched
Balance numbers, audio (the unlock sound is a hook: `ArenaAchievementSystem.UnlockSound`, upgrade chime until
vr1-audio's jingle exists), hit feel, Settings rows. Meta save format unchanged.
