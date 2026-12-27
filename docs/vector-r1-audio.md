# VECTOR round 1: audio (more music, jingles, UI sounds, kill streak)

The user: "i really like the synth music, but maybe, is it only one track?" (it was 3: home, arcade, boss) and
"personally i really like the whole like, procedurally generated music, but it could always use jingles, and also ...
is there like ux audio? like the ui making sounds and what not?"

## What comparable games do (research, 2026-12-27)

| Game | Music | Changes when | Jingles / stingers | Effects vs music |
|---|---|---|---|---|
| Star Fox 64 | 39 tracks, 65 min | per planet (some planets share a theme), shared boss themes (Boss A/B/C), rival theme, 2-form final boss, "Route to Boss" | Mission Accomplished, Mission Failed, Player Down, Game Over, All Clear | separate |
| Geometry Wars 3 | techno/electro house by Chris Mann; some tracks per mode ("Deadline", "King", "Pacifism") | per mode/world | (not sourced) | multiplier "whine" climbs in pitch (anecdotal) |
| Vampire Survivors | 48-track OST | one theme per stage; Hyper mode = same theme faster/higher | 8 jingles; treasure chest jingles 9/14/19 s, longer for bigger chests | separate |
| Rez / Rez Infinite | each area split into layers by the composer | destroying nodes raises the layer (up to 10), then the boss | area clear | every shot/explosion/lock-on quantized "in time and key" |
| Tetris Effect | per stage, e.g. Bb Phrygian | layers enter over time (30 s, 50 s, ~1:10) and by level | landing stinger, line-clear stinger that changes notes each time, closing stinger | move/rotate plays in-mode pitched chops; Zone = low-pass + chords |
| Thumper | 9 levels, each ends in a boss | per level | | collisions are "musical opportunities"; failure drops percussion |
| Nova Drift | 34-41 tracks, electronic/ambient/DnB | playlist (not wave-driven, unsourced) | | |
| Peggle 2 | 7 music sections ending in Fever or a lose stinger | by shot phase | Free Ball choir chord, timpani roll, kept in tune | peg hits climb a diatonic scale of the current phrase |

UI sound conventions found: one family built from one sound (pitch, length, filter variations); confirm brighter/rising,
back falling/duller, denied = flat dull tone; hover/move is the most frequent sound, so the quietest and shortest; Esc
and pad B play the same back sound as the BACK button; small pitch variation for repeats; "when in doubt, leave it out".
No source for slider/purchase/unlock specifics (common practice: pitch follows the value, coin-like purchase, longer
rising arpeggio for unlock). Low-health heartbeats are a classic annoyance (players report discomfort and ask for a
toggle): VECTOR keeps none. Streaks: one semitone (or scale step) per chained action; Peggle climbs a diatonic scale
that follows the current phrase.

Sources: Star Fox 64 OST https://soundtrackcentral.com/albums/320 ; GW3 https://www.theouterhaven.net/2014/11/listen-game-soundtrack-geometry-wars-3-free ,
https://playpodcasts.com/podcasts/barsilence-a-video-game-music-podcast/geometry-wars , https://gamedeveloper.com/audio/the-power-of-pitch-shifting ;
Nova Drift https://steamdb.info/app/1156340 ; Vampire Survivors https://store.steampowered.com/sub/776163 , https://vampire-survivors.fandom.com/wiki/Stages ,
https://steamdb.info/app/2169090 ; Rez https://blog.playstation.com/archive/2017/10/20/classic-levels-deconstructed-tetsuya-mizuguchi-musician-adam-freeland-dissect-rez-infinites-area-5 ,
https://giantbomb.com/rez/3030-17578/ , https://en.wikipedia.org/wiki/Rez_HD ; Tetris Effect https://gamedeveloper.com/audio/game-audio-analysis---tetris-effect ;
Thumper https://drool.itch.io/thumper , https://gamedeveloper.com/audio/road-to-the-igf-drool-s-i-thumper-i- , https://www.superjumpmagazine.com/the-helpful-harmful-sounds-of-thumper/ ;
Peggle https://www.audiogang.org/peggle2-sonic-joy/ , https://www.audiogang.org/?p=3095 ; UI sound https://bugnet.io/blog/ui-sound-design-for-indie-games ,
https://morphic.com/de/resources/sounds/game-ui-sound-effects , https://learn.microsoft.com/en-us/windows/win32/uxguide/vis-sound ,
https://m2.material.io/design/sound/applying-sound-to-ui.html , https://bgm.cotorano.com/blog/button-hover-sound-yes-or-no/ ;
heartbeat https://tvtropes.org/pmwiki/pmwiki.php/Main/CriticalAnnoyance , https://soundingames.dei.uc.pt/index.php/Imminent_Death .

## Plan (what changes and why)

Takeaways: per-context themes (Star Fox: per act/planet, shared boss themes by family), a small fixed set of outcome
jingles, effects that stay in key (Rez/Tetris Effect/Peggle), one quiet consistent UI family.

1. **Music: 9 new procedural tracks** (same synthwave/vector synth, each with its own key, tempo and groove):
   - Story act themes: ACT I, ACT II, ACT III (missions play their act's theme instead of GRID RUN).
   - Arcade rotation by wave band: waves 1-4 GRID RUN (unchanged), then a new track after every boss
     (NEON 6-9, OVERCLOCK 11-14, REDLINE 16-19; the boss waves play the boss theme), looping. Every Arcade and act track has VECTOR's 7 reactive layers (same presence keys),
     so REACTIVE MUSIC keeps working everywhere it did.
   - Boss families: OVERSEER (existing) for the eye and the king; new themes for worm+insect, brain (False Mind,
     ECHO), and THE CHORUS (final boss).
   - The 3 existing tracks stay bit-identical (MusicEnginePinTests).
   - Memory: the new tracks render lazily on worker threads (generic: `ProceduralMusicPlayer.AddLazy/Prefetch`, at
     most 3 resident: playing, fading out, next; least recently used evicted; about 80 MB each for a 10-stem track). The music system prefetches what comes next (act theme at the
     briefing, next band/boss a wave ahead) and plays the old fallback track until a render lands, so there is never
     silence.
2. **Jingles** (generic `Music/MusicJingle*`): short phrases written as data relative to a tonic, rendered in the key of
   what is playing (background render per key, pitch-shifted fallback), music ducked under them, on the music volume (x0.85). Kinds: wave clear,
   level up, boss intro, boss defeated, run over, new best, mission complete, mission failed, unlock, act complete.
   Hook for vr1-store: `VectorAudioService.PlayJingle(JingleKind.Unlock)`. Most are detected by `ArenaJingleSystem`
   from game state (no edits in other systems).
3. **UI sounds** (generic `Audio/UiSounds`): move, confirm, back, locked, toggle (value up/down), tab, purchase, equip,
   error, open/close. One soft synth family, SFX volume, per-frame arbitration (a locked confirm plays only LOCKED),
   move rate-limited. Menu "locked" no longer uses the in-game WARNING alarm.
4. **Kill streak** (generic `Music/MusicStreak`): each kill climbs one scale degree of the current track (in key,
   on the 16th grid, voice-capped), resets after a 2 s gap, accent every 10th kill. Part of REACTIVE MUSIC, replacing
   the chord-tone kill pluck (the pluck stays defined, unchanged).
5. No low-health heartbeat.

## Generic pieces added (Mechanics/Audio)
- `Music/MusicMixer.Unregister`, `ProceduralMusicPlayer.AddLazy/Prefetch/IsReady/MaxLazyResident`.
- `Music/MusicKey`, `Music/MusicJingle`, `Music/MusicJingleRenderer`, `JinglePlayer`.
- `Music/MusicStreak`.
- `UiSounds/UiSound`, `UiSounds/UiSoundBus`, `UiSounds/UiSoundSet`.
- `--render-music` showcase additions for jingles, UI sounds and the streak demo.

## Status (2026-12-27)
Built as planned. Mission complete and challenge unlock call `PlayJingle` directly (falling back to the old upgrade
sound when no jingles are registered: tests, autoplay). Menu call sites (home, loadout, printer, firmware, modules,
VOLTAGE, modes, ships, Story select, Codex, Settings, pause, level-up cards) go through
`VectorAudioService.PlayUiSound`; `ArenaUiSoundSystem` (just before `ArenaViewSyncSystem`) plays one per frame.
Tests: `AudioRound1Tests`.
