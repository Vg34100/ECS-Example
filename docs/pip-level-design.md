# PIP & MOTE: level design study (round 2, 2026-12-22)

The user asked for this study: "take note of the level design of Mario Wonder, and Mario Rainbow Stars... levels in
Rainbow Stars are more open, there are potentially multiple ways to finish a level. Also note the additional movement
they all bring, I want an air dive for example."

Two games are studied here: **Super Mario Bros. Wonder** (Nintendo, 2023) and **Super Mario and the Rainbow Stars**
(SMATRS, a free fan game). We take their structure only. PIP & MOTE copies no names, items, enemies, layouts or looks
from either game.

## 1. Findings

### Super Mario and the Rainbow Stars (SMATRS)
- **What it is.** A free fan game by Starshi, built on SMBX2 (an early demo used SMBX38a).
  - Chapter 1 came out in August 2024 and Chapter 2 in November 2026. Six chapters are planned.
  - It mixes Paper Mario / Mario & Luigi traits (partners, badges, cutscenes) into a 2D platformer.
  - Sources: [official site](https://superstarshi.github.io/smatrs/), [FAQ](https://superstarshi.github.io/smatrs/faq), [Time Extension, Nov 2026](https://www.timeextension.com/news/2026/11/after-2-years-of-sneak-peeks-fangame-super-mario-and-the-rainbow-stars-just-got-a-spooktacular-second-chapter).
- **Structure.** You explore a 3D overworld, then enter 2D levels "with various new gimmicks", bosses and cutscenes.
  Chapter 1 takes about 2 to 3 hours. Sources: [Time Extension, Aug 2024](https://www.timeextension.com/news/2024/08/this-adorable-new-super-mario-fan-game-looks-absolutely-incredible), [Time Extension, Mar 2025](https://www.timeextension.com/news/2025/03/this-incredible-super-mario-fan-game-just-got-even-better).
- **Partners are the per-chapter key.**
  - Chapter 1's partner can be aimed and thrown.
  - Chapter 2's flame partner lights lanterns that reveal hidden platforms and passages.
  - Later partners seem to bring their own traversal (sliding, land jumps).
  - So each chapter gives the player a new key for old kinds of locks. Sources: [Time Extension 2026](https://www.timeextension.com/news/2026/11/after-2-years-of-sneak-peeks-fangame-super-mario-and-the-rainbow-stars-just-got-a-spooktacular-second-chapter), [changelog](https://superstarshi.github.io/smatrs/changelog).
- **Movement.** The developer's changelog confirms:
  - wall slide and an instant wall jump
  - a ground pound you can cancel
  - a backflip
  - a cat suit with easier wall jumps
  - a "dive" (mentioned only in a bug-fix line)
  - a badge for entering side pipes instantly
  - Source: [changelog](https://superstarshi.github.io/smatrs/changelog).
- **Optional layers.**
  - Collectibles: Rainbow Shards in levels, Rainbow Stars, key coins, carryable lanterns.
  - Secret areas: a hidden pipe area that opens after an early level, a timed secret level and a "Rift" stage.
  - Replay modes: Daredevil (clear without checkpoints for a badge) and Time Trials.
  - The world map has fast travel. Source: [changelog](https://superstarshi.github.io/smatrs/changelog).
- **"More open, several ways to finish".** We could not find a written source for this. What we found fits it: a free
  overworld, secret areas and levels, partner-revealed passages, and several challenge layers per level. We take the
  user's playing impression as the design brief: open layouts with more than one route, and more than one way out.

### Super Mario Bros. Wonder
- **Surprise over difficulty.**
  - Director Shiro Mouri: the team aimed for at least one delightful surprise per course rather than ramping difficulty.
  - They wrote over 2,000 idea notes and worked by "first, take everything to the extreme", then dialed it back.
  - Source: [Ask the Developer, part 1](https://www.nintendo.com/sg/interview/aqmx/index.html).
- **Keep the basics trusted.** Players trust that pipes are solid, so twists change everything except that trust.
  Source: [part 1](https://www.nintendo.com/sg/interview/aqmx/index.html).
- **One twist per level, built twice.**
  - Each course was designed with and without its twist (the Wonder effect).
  - You can finish any course without triggering it.
  - Clearing the twist section pays a key item, and the goal pays another.
  - Sources: [Inverse interview](https://www.inverse.com/gaming/super-mario-bros-wonder-interview), [part 4](https://www.nintendo.com/sg/interview/aqmx/04.html), [mariowiki: Wonder Seed](https://www.mariowiki.com/Wonder_Seed) (wiki).
- **An open map gated by key items.**
  - Key items open blocked courses, so players pick among available courses.
  - Courses show difficulty stars.
  - Sources: [part 3](https://www.nintendo.com/sg/interview/aqmx/03.html), [part 4](https://www.nintendo.com/sg/interview/aqmx/04.html).
- **Varied secret exits.**
  - About seven secret exits each open an alternate map path or a hidden spot.
  - Each is found a different way:
    - a route above the course using bounce notes
    - bricks that only one power-up breaks
    - surviving the twist, which destroys the normal goal
    - a block puzzle past the normal goal
    - a sky route that opens a door back at the start
  - Sources: [Nintendo Everything](https://nintendoeverything.com/super-mario-bros-wonder-secret-exit-list-locations/), [Nintendo Life](https://www.nintendolife.com/guides/super-mario-bros-wonder-special-world-unlock-all-secret-warp-points).
- **Three big coins per course.** Some are in plain sight. Others need an interaction (a handle pull, a hidden-object
  reaction). Source: [mariowiki: 10-flower coin](https://www.mariowiki.com/10-flower_coin) (wiki).
- **Hint objects are also things to find.** Commentary flowers became objects in the course: some are hidden, some
  hang where reaching them is the puzzle. Source: [part 3](https://www.nintendo.com/sg/interview/aqmx/03.html).
- **Movement.**
  - The base set is wall jump, ground pound, spin jump and slope slide. Power-ups add body changes: a big body that
    hits more, throwable bounce bubbles, a drill that burrows.
  - One equipped badge adds a move, for example:
    - floating down slowly
    - an extra wall jump
    - a crouch-charged high jump
    - timed chained jumps
    - a midair vine that grabs walls
    - a once-per-fall bounce out of pits
  - Most badges are earned in short challenge courses built around that one ability.
  - Badges also stand in for a difficulty setting: beginner helpers and expert challenges.
  - Sources: [mariowiki: Wonder badges](https://www.mariowiki.com/Badge_(Super_Mario_Bros._Wonder)) (wiki), [part 4](https://www.nintendo.com/sg/interview/aqmx/04.html).
- **Rhythm.** One course was built around jumping on the beat. Source: [part 3](https://www.nintendo.com/sg/interview/aqmx/03.html).

### Wider references (the teach, develop, twist arc and the dive)
- **Four-beat levels.** Nintendo's levels follow four beats: introduce an idea, develop it, twist it, conclude.
  This is the kishōtenketsu shape Koichi Hayashida described for Super Mario 3D Land. Sources: [Game Developer](https://gamedeveloper.com/design/lessons-from-suzy-cube-level-design-breakdown), [Kotaku](https://kotaku.com/how-drawing-comics-helped-shigeru-miyamoto-make-great-m-5901805), [MCV on GMTK](https://www.mcvuk.com/development/video-nintendos-level-design-secrets-in-four-steps).
- **Dives in other games.**
  - Super Mario Odyssey: a short, fixed-distance arc. You can dive out of a ground pound, and it chains into a partner throw. Source: [mariowiki: Dive](https://www.mariowiki.com/Dive) (wiki).
  - Pizza Tower: a body slam or a dive from the same input, depending on state. Source: [Pizza Tower speedrun wiki](https://pizzatowerspeedrunning.wiki.gg/wiki/Slide) (wiki).
- **Forgiveness rules.** Celeste uses coyote time (about 5 frames) and dash corner correction to make hard moves fair.
  Source: [GameSpot](https://www.gamespot.com/articles/celeste-dev-explains-how-they-made-their-game-feel/1100-6474775/).

## 2. Rules for PIP & MOTE

### Moves
1. **AIR DIVE.** A forward lunge out of any jump, once per air time. It has a small hop and a mostly fixed arc: a dive at the
   jump's peak travels about 12 tiles. It is not tied to run speed, so routes are readable.
   - Landing turns into a BELLY SLIDE. A jump during the slide (or pressed just before landing) is a SLIDE HOP that keeps
     the speed.
   - The dive button on the ground starts a slide.
   - Diving into a wall ends the dive, so wall slide and wall jump take over (no punishing bonk).
   - Landing, a wall jump, a stomp or a Mote catch give the dive back.
2. **GROUND POUND.** Press down in the air: a short hang, then a fast straight drop.
   - Jump right as you land for a POUND JUMP (about 5.5 tiles, against 3.5 for a full jump).
   - The pound breaks soft soil, flips switches and pays out prize blocks underfoot, and dazes nearby ground enemies.
   - It can cancel a dive.
3. **DIVE CATCH.** This is the partner chain (Mote is our partner key, as in SMATRS). A diving Pip that reaches a thrown
   Mote catches it, gets the dive back and pops up: one catch per air time, so throw, dive, catch, dive crosses about
   22 tiles, a gap no single move can. (A longer chain was tried first: with three catches a flight crossed 40 tiles
   and skipped whole levels, so it was capped at one.)
4. **Forgiveness.**
   - Coyote time 0.1 s and a jump buffer of 0.12 s.
   - The buffer carries into slide hops and pound jumps.
   - Corner correction is 4 px.
   - The dive refreshes on a stomp, so combat chains with movement.

### Levels
5. **One gimmick per level, in four beats.**
   1. Teach it with no fail state.
   2. Develop it in two or three harder setups.
   3. Twist it once.
   4. End with a short run to the gate.
   - Signs appear only in the teach beat.
6. **Open, not a corridor.**
   - Every main level has at least one section with a high route and a low route that rejoin.
   - Levels are 24 to 34 tiles tall, so the camera has room to show both.
   - The main route needs only run, jump and Mote. Dive, pound jump and catch open shortcuts and the sunstone routes.
7. **Three sunstones, three kinds.** Collectibles reward exploration and move mastery. Each level's three are:
   1. one in sight that needs a move to reach (a dive gap, a pound-jump ledge, a catch chain)
   2. one behind an interaction (Mote breaks cracked rock, a switch, soft soil, a lantern)
   3. one off the main route (the other route, or behind the twist)
   - Every sunstone is checked reachable by the solver, which plays the level with the real motion code.
8. **Several ways to finish.**
   - Levels 1-2, 1-4 and 1-6 have a second exit (a purple gate), each found a different way:
     - 1-2: a sky route over the level that needs a dive-catch chain
     - 1-4: a switch puzzle past the normal gate (pound a switch from above)
     - 1-6: a dark lower cave behind soft soil
   - Each second exit opens a secret level on the map. S-1 and S-2 are also shortcuts that skip a level (1-3 and 1-5).
9. **Checkpoints.** One flag before each twist. Flags are about 50 to 60 tiles apart. Fainting restarts at the last flag;
   there is no game over.
10. **The world map is a graph, not a line.** Secret paths stay hidden until their exit is found. Shortcuts let players
    skip a level they dislike. The map shows sunstones per level.
11. **A move gets a level before levels rely on it.**
    - The dive is taught in 1-1, the dive catch on the way to 1-2's secret, and the pound in 1-3.
    - The secret levels are short challenge courses for one move each (in the spirit of Wonder's badge courses):
      - S-1: throw-dive-catch flights between floating gardens
      - S-2: pounds and pound jumps
      - S-3: dive, slide and hop speed
12. **The boss tests the moves.**
    - THORNBACK has his own arena after 1-7, with three phases: charge (Mote dazes, pound does double damage), quake (dive or
      pound-jump over the ridges, Mote flips him in the air) and fury (pound the floor to drop ceiling stones on him).

### What we do not take
No transformation flower, no badge names, no coins, enemies, pipes, power-up looks or move names from either game. Our
twists are our own ideas, each taken further within its level (a gust that turns, clouds that thin out, a switch you hit
from above, a dark cave whose lanterns show soft soil).
