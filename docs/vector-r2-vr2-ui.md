# VECTOR round 2: vr2-ui (Settings + Records screens)

User verdicts (hub, 2026-12-27):
- Settings: "Settings screen looks too cramped. maybe make it look nicer". SCREEN SHAKE and RUMBLE marked "needs work".
- Leaderboards: "ui/ux could probably use some work to look cooler."

## Plan

### 1. Settings (screen 6): categories instead of one long list
- Left column of categories: DISPLAY (display mode, UI scale, CRT filter rows), AUDIO, CONTROLS (confine mouse,
  controls, replay tutorial), ACCESSIBILITY (flashes, screen shake, rumble). Right: only the rows of the open category,
  46 px tall with room between them (17 rows used to be squeezed into 26 px each). A sub-heading inside a category
  where the old sections split it (CRT FILTER inside DISPLAY).
- Description panel under the rows for the focused row: its name, a plain description, an optional note (POST PROCESS
  is off, no gamepad connected), and a live preview box for SCREEN SHAKE (a ship glyph that shakes at the chosen
  strength for a moment after a change) and RUMBLE (a pad glyph with segmented buzz ticks; the real pad also pulses, as
  before).
- Value widgets: 10-segment sliders with the value beside them, two-segment OFF / ON pills (click a half), choice rows
  with arrow buttons and one pip per option under the value (SCREEN SHAKE OFF / LOW / NORMAL shows where you are),
  links with an arrow.
- Input: Up / Down walk every row (the category follows, wraps at the end, so a plain d-pad reaches everything);
  LB / RB (Q / E, Tab, Page keys) jump a category; Left / Right adjust; Confirm cycles or opens; mouse: click a
  category, hover a row (on pointer move only, so a resting cursor no longer fights the keys), click slider segments,
  arrows or a pill half. Prompts follow the last device.
- Unchanged: every saved setting, field and default, row ids (Set* constants), pause > SETTINGS > back to the run,
  CONTROLS screen 17.
- Shared: the old one-list settings layout stays for the sandbox and the mission select (they use it today). The new
  look turns on when the menu has categories.

### 2. Records: Leaderboards (screen 26) and Achievements (screen 25)
- Shared RECORDS header on both: title, ACHIEVEMENTS / LEADERBOARDS tabs with their Q / E (LB / RB) keys, clickable.
- Leaderboards: mode tabs ARCADE / DAILY / BOSS RUSH / BLITZ in each mode's color, a VOLTAGE tier strip under ARCADE;
  left / right still pages every board in the old order. Top 3 on a podium (1st in the middle, taller, gold), places
  4-10 in a list. The latest run is highlighted (LATEST tag, accent edge). A run details panel for the focused row:
  ship outline and name, the loadout (primary, secondary, ability icons with names), wave, time, date, gap to the board
  best, and NEW BEST +N when the latest run beat the old best. A short entry animation (podium rises, rows slide in,
  staggered, about 0.4 s; fade only with FLASHES = REDUCED). No grids, no scanlines.
- Run loadout: new optional `Parts` list on the generic `LeaderboardEntry` (strings the game owns; VECTOR stores the
  weapon and ability ids). Old files load as before (no parts: the panel shows dashes).
- Achievements: same header, a left column with one segmented bar per group (STORY, ARCADE, MODES...) and the total,
  the focused achievement's group lit; the list on the right with the same row look as before (icon, group, title, text,
  EARNED / LOCKED, pips), scrolling.

### 3. Generic pieces (Mechanics/UI, no VECTOR references)
- `UISelectionMenuComponent`: settings categories (`SettingCategories`, `SettingCategoryOf`), choice pips
  (`SettingChoiceCounts`, `SettingChoiceIndices`), row previews (`SettingPreviews`, `SettingPreviewStrengths`,
  `SettingPreviewRow`, `SettingPreviewAge`), `SettingNote`; records layout (`UseRecordsLayout`, `Records` view).
- `UIMenuGeometry.SettingsTabs.cs` (category column, rows, widgets, description, preview box, hit tests),
  `UISettingsNavigation` (flattened row order, category jumps), `UIRecordsGeometry` (header tabs, board tabs, tier
  strip, podium, list, details, achievement column and list), `UIRecordsComponents` (view data structs).
- Drawing in `UIOverlayPanelSystem.Settings.cs` and `UIOverlayPanelSystem.Records.cs`.
- `LeaderboardEntry.Parts`.

### 4. Tests
Every settings row reachable by keys (walk) and by pointer (category click + row centre), category jumps, layout
inside the frame and no overlaps in every category, widgets inside their rows, menu scale 0.8-1.3 keeps everything on
screen, settings JSON round trip unchanged, records rows/tabs reachable by pointer, podium/list/details do not overlap,
`Parts` round trip and old files without it.

### Media
Settings before/after (stills + a navigating clip), the SCREEN SHAKE / RUMBLE rows, Leaderboards before/after,
Achievements after.
