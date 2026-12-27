# Steamworks mapping for VECTOR achievements

Every VECTOR achievement id is also its Steamworks **API name** (1:1, A-Z 0-9 _). When the Steam build exists:

1. In the Steamworks partner site (App Admin > Stats & Achievements) create one achievement per row below with the
   API name in the first column, the display name and description from the table, and "Hidden" ticked for secret ones.
   Upload a 256x256 icon (earned) and a gray one (locked) per achievement.
2. Add a Steamworks backend implementing `Mechanics/Achievements/Data/IAchievementBackend`: `Unlocked(id, live)` calls
   `SteamUserStats.SetAchievement(id)` then `SteamUserStats.StoreStats()`. Register it once at startup with
   `AchievementBackends.Register(...)`. Unlocks found in an old save (live = false) must be reported too, so Steam
   catches up with the local save.
3. Counted goals (target > 1) can also get a Steam stat for the progress bar; the local save stays the source of truth.
4. Never rename or reuse an API name that shipped: append new achievements at the end of `Data/ArenaAchievements.cs`.

Local save: `%LOCALAPPDATA%\VectorArena\vector_achievements.json`. Ranked Arcade runs only (never the sandbox); DAILY counts.

| API name | Group | Display name | Description | Target | Hidden |
|---|---|---|---|---|---|
| `STORY_FIRST_MISSION` | STORY | FIRST LIGHT | Clear the first Story mission. | 1 |  |
| `STORY_ACT_1` | STORY | ACT I COMPLETE | Clear every mission of Act I. | 1 |  |
| `STORY_ACT_2` | STORY | ACT II COMPLETE | Clear every mission of Act II. | 1 |  |
| `STORY_ACT_3` | STORY | ACT III COMPLETE | Clear every mission of Act III. | 1 |  |
| `STORY_ENDING` | STORY | THE GRID IS LIT | Finish the Story. | 1 |  |
| `STORY_FLEET_ACT_1` | STORY | NOBODY LEFT BEHIND | Earn the FLEET INTACT bonus on every Act I mission. | 1 |  |
| `STORY_PAR_10` | STORY | ON THE CLOCK | Beat the par time on 10 Story missions. | 10 |  |
| `STORY_ALL_MEDALS` | STORY | FULL MARKS | Earn every bonus on every Story mission. | 1 |  |
| `ARCADE_WAVE_5` | ARCADE | WARMED UP | Reach wave 5 in an Arcade run. | 5 |  |
| `ARCADE_WAVE_10` | ARCADE | DOUBLE DIGITS | Reach wave 10 in an Arcade run. | 10 |  |
| `ARCADE_WAVE_20` | ARCADE | LONG HAUL | Reach wave 20 in an Arcade run. | 20 |  |
| `ARCADE_WAVE_30` | ARCADE | SECOND LOOP | Reach wave 30 in an Arcade run. | 30 |  |
| `ARCADE_KILLS_1000` | ARCADE | THOUSAND POINTS OF LIGHT | Destroy 1,000 enemies across your Arcade runs. | 1000 |  |
| `VOLTAGE_1` | ARCADE | LIVE WIRE | Unlock VOLTAGE 1: beat the wave 10 boss. | 1 |  |
| `VOLTAGE_3` | ARCADE | HIGH TENSION | Unlock VOLTAGE 3. | 3 |  |
| `VOLTAGE_5` | ARCADE | OVERLOAD | Unlock VOLTAGE 5. | 5 |  |
| `VOLTAGE_MAX` | ARCADE | FULL VOLTAGE | Unlock the last VOLTAGE tier. | 1 |  |
| `MODE_DAILY` | MODES | SAME TIME TOMORROW | Finish a ranked DAILY run. | 1 |  |
| `MODE_DAILY_7` | MODES | REGULAR | Finish 7 ranked DAILY runs. | 7 |  |
| `MODE_BOSS_RUSH` | MODES | RUSH CLEARED | Beat every boss in one BOSS RUSH. | 1 |  |
| `MODE_BLITZ_15` | MODES | AGAINST THE CLOCK | Reach wave 15 in BLITZ. | 15 |  |
| `BOSS_WATCHER` | BOSSES | EYE CONTACT | Defeat THE WATCHER in the Arcade. | 1 |  |
| `BOSS_DIVIDER` | BOSSES | SPLIT DECISION | Defeat THE DIVIDER in the Arcade. | 1 |  |
| `BOSS_FALSE_MIND` | BOSSES | CLEAR THOUGHTS | Defeat THE FALSE MIND in the Arcade. | 1 |  |
| `BOSS_KING` | BOSSES | CHECKMATE | Defeat THE KING in the Arcade. | 1 |  |
| `BOSS_INSECT` | BOSSES | PEST CONTROL | Defeat THE INSECT in the Arcade. | 1 |  |
| `BOSS_HARD` | BOSSES | HARD LINE | Defeat a HARD MODE boss. | 1 |  |
| `SKILL_FLAWLESS_5` | SKILL | UNTOUCHED | Reach wave 5 without taking a hit. | 5 |  |
| `SKILL_UNHIT_100` | SKILL | GHOST | Destroy 100 enemies in a row without taking a hit. | 100 |  |
| `SKILL_GRAZE_500` | SKILL | CLOSE SHAVE | Graze 500 enemy shots across your Arcade runs. | 500 |  |
| `REWRITE_FIRST` | REWRITE | CHANGE OF HEART | REWRITE an enemy in the Arcade. | 1 |  |
| `REWRITE_100` | REWRITE | CONVERTER | REWRITE 100 enemies across your Arcade runs. | 100 |  |
| `REWRITE_SQUAD` | REWRITE | FULL SQUAD | Hold 3 REWRITE allies at once. | 3 |  |
| `SHIP_SECOND` | SHIPS | NEW HULL | Unlock a second ship. | 1 |  |
| `SHIP_PRISM` | SHIPS | SPECTRUM | Unlock PRISM. | 1 |  |
| `SHIP_ALL` | SHIPS | HANGAR FULL | Unlock every ship. | 1 |  |
| `LOADOUT_ALL_WEAPONS` | LOADOUT | ARSENAL | Unlock every Arcade weapon. | 1 |  |
| `LOADOUT_ALL_ABILITIES` | LOADOUT | TOOLKIT | Unlock every Arcade ability. | 1 |  |
| `LOADOUT_EVOLVE` | LOADOUT | EVOLVED | Take an EVOLVED upgrade. | 1 |  |
| `CHALLENGES_10` | LOADOUT | CHALLENGER | Complete 10 Arcade challenges. | 10 |  |
| `CHALLENGES_ALL` | LOADOUT | NOTHING LEFT TO PROVE | Complete every Arcade challenge. | 1 |  |
| `META_MAX_MODULE` | LOADOUT | FULLY CHARGED | Raise a meta module to its top rank. | 1 |  |
| `SECRET_CLOSE_CALL` | SECRET | BY A THREAD | Defeat a boss with 1 health left. | 1 | yes |
| `SECRET_CODEX` | SECRET | ARCHIVIST | Discover every Codex entry. | 1 | yes |
