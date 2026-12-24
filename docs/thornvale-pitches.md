# THORNVALE: three directions (round 4, 2026-12-24)

The user's verdict on round 3: short (the "end" in 24 minutes, no end boss), dungeons over too quickly, not enough juice,
the world too small, no story, side quests, characters or dialogue with flair, "most generic". Of the round-3 pitches:
THE LAST LAMPLIGHTER is the safe one, FLOODGATES is out, CHANGELING and THE WALKING TOWN need to be seen first.

Each pitch below has something playable in the build (DevMode title screen > PITCHES, or `--scenario pitch:<name>`).
All three are separate from the current game: nothing they do is saved.

Shared by all three (built this round): dialogue boxes with a portrait (expression per line), a name plate in the
speaker's color, a typewriter you can skip, a voice blip per speaker (`TdVoices`), and text effects (shake, wave,
color words, erased letters, pauses) through the generic `Dialogue/Data/RichText` + `Typewriter` + `RichTextLayout`.

---

## 1. THE LAST LAMPLIGHTER (playable slice, about 15-25 minutes for a person)

**Story spine.** A grey fog called the Hush has settled on the vale. It does not kill: it makes people and places forget.
Names go first, then colors, then the paths between villages. Each region kept one great lamp lit from the FIRST FLAME,
and every lamp is out. You are an apprentice lamplighter from the last village that still has light. You carry a lantern
from region to region, take each region's flame back from the thing the Hush left to guard it, and relight the lamps.
Each lamp you light gives a region its memory back, and the people tell you what the Hush took from them. The end:
the Hush was not an invader. It is what the vale asked for after a war it wanted to forget, and the last lamp is the
choice of whether to make everyone remember.

**World-scale mechanic.** Every region exists twice: faded and restored (the TWO VALES layers, reused). Faded: fog walls,
erased bridges and signs, Hush creatures, people without names. Relighting the lamp sends a visible wave out from the
square that recolors the map tile by tile, removes fog, rebuilds bridges, brings shops and side quests back. The lantern
is a light radius (dark rooms, fog thins near it) that grows with upgrades (OIL in the slice). Later regions could need
a lit lantern to stay faded on purpose (some secrets only exist in the faded layer).

**Regions (names).** MERRYWICK (village and fields, the slice), THE SALTMARSH (stilt houses, tide), BELLHOLLOW (a quarry
town whose bells stopped), THE GREYWOOD (a forest that forgot its paths, it rearranges), HIGH CAIRN (a cold upland of
standing stones), THE DROWNED LIBRARY (a sunken archive), and THE LAST LAMP (a lighthouse on the edge of the map).

**Dungeon ideas.**
1. THE LAMP HOUSE (in the slice): a dark stair lit only by your lantern, a wick room that locks you in, a gallery
   switch, and the warden.
2. THE BELL FOUNDRY: ring bells to move fog walls through the rooms; the bell pattern is the key.
3. THE DROWNED LIBRARY: water level by floor; faded and restored layers swap which floors are dry.

**Side quests.** Memory objects (a ribbon gives a name back, a music box gives a song back: both in the slice), finding
people who forgot their own houses, rebuilding things in the restored layer that need parts found in the faded one,
letters that only become readable when a region is restored.

**Final boss.** THE HUSH ITSELF at the last lamp: a fight in which every phase erases one of your tools (sword, lantern,
the map) and the people you helped call them back.

**Code reuse.** WorldPhase layers + the new `PhaseWave` (restore wave), Lighting-like darkness in the pitch overlay, the
existing dungeon/room/shutter/key code, boss bar, the dialogue upgrade, IMPRINT not needed. Very little new tech: mostly
content.

**Full-game length.** 7 regions x (overworld ~25 min + dungeon ~40 min + side quests ~15 min) is about 9 hours.

**Risk.** It is the most familiar shape (lamps = dungeons, faded/restored = light/dark world). The feeling of the restore
wave and the people getting their names back is what makes it its own thing; it lives or dies on writing.

---

## 2. CHANGELING ("see it first": lineup + 3-5 minute vignette)

**Answering the user's question:** yes, you are no longer human. You are a changeling, a small creature that takes the
shape of whatever creature it touches. Three designs on the lineup screen (pick with left/right):
- **FERN**, a moss sprite with moth-feather ears: curious and gentle, ears flatten when scared.
- **SOOT**, a little fox made of shadow: shy and sly, wisps trail off it, white tail tip.
- **BURL**, a seedling behind a carved bark mask: stubborn and brave, waddles on root feet.
Each keeps its own eyes and colors in a borrowed shape, so you always know which mossling is you. These are the mascot
candidates.

**Story spine.** Changelings are told about in stories as things that steal children. The villages lock their gates.
You can talk to people in your own shape and to creatures in theirs, and you are the only one who can do both. The vale's
creatures and people have stopped understanding each other since the old stones broke; you carry messages, settle
quarrels and learn what both sides want, until the final choice of which world you belong to.

**World-scale mechanic.** IMPRINT (round 3) as the core verb: touch a creature, become it. Each shape is a key (HOP over
ditches, SPARK lights things, SHELL takes hits and pushes, more later: burrow, swim, glide). People react to the shape
you wear (barks over their heads, different lines: Reeve shoos a mossling, shouts at a changeling), and creatures only
talk to you when you wear their shape. Dungeons would be built around one or two shapes each.

**Regions (names).** HOLLIN (the vignette's village), THE MOSSDEEPS, EMBER HEATH, THE SHELL COAST, ROOKWOOD, THE GLASS
FEN, and THE OLD STONES.

**Dungeon ideas.**
1. THE BURROW WARREN: only small shapes fit the tunnels; puzzles swap between digger and climber.
2. THE KILN: wisp shape lights the fires, shellback shape walks through them.
3. THE MIRROR HALL: your borrowed shapes appear as rivals that copy you.

**Side quests.** Creature requests only you can hear (the vignette's hook: a mossling mother's sprout lost in the thorn
garden), village jobs you can only do in disguise, trust per village (gates open as people come round).

**Final boss.** THE CHANGER: the first changeling, who took one shape forever. It cycles through every creature shape
you have used; you counter each with the shape that beats it.

**Code reuse.** IMPRINT (generic `Imprint/`), shape art in `TdChangelingArt`, barks + reactions are small. New work: more
shapes (each needs movement code), a reputation table per village, creature dialogue. Medium amount of new tech.

**Full-game length.** 7 regions, about 8 hours if each region has 2 shapes and 1 dungeon.

**In the vignette.** Lineup, then HOLLIN: the gate is shut to you, Gran tells you to borrow a mossling's shape, you HOP
the ditch under the wall, HOP the stepping stones to the islet, borrow the wisp's SPARK and light the beacon. The
village watches, changes its mind, lays a plank and opens the gate. Then, in mossling shape, you understand the mother
in the thorn ring (the side-quest hook). About 3 minutes.

---

## 3. THE WALKING TOWN ("see it first": scene + vignette)

**Story spine.** Your town lives on the back of a huge, slow beast that has walked the vale for ninety years. She is
getting old. Each time she stops, something ahead is wrong (a chasm, a flood, a wall, a sick forest), and the scouts
climb down to fix it so she can walk on. You are the newest scout. The town is your hub and it moves; each stop is a
new region. The end: finding the place she was walking toward all along, where she can lie down, and the town
becoming a town on the ground.

**World-scale mechanic.** The hub travels. The town (shops, people, your house, upgrades) is always with you, but you
only get to the next region by solving the stop's obstacle. Regions open in a chain chosen by where she walks (with
forks: two ways round the chasm). Back on the beast between stops, the town changes (new people who joined, stalls that
learned from what you brought back). Ideas for depth: her mood/health as a meter, things you can build on her back,
calling her to step on something.

**Regions (names).** THE SPLIT (the chasm in the vignette), REEDMERE (a flooded valley), THE THORNWALL, ASHFALL (a
burnt forest), THE SALT FLATS, COLDMOUTH (a pass in the snow), and THE RESTING PLACE.

**Dungeon ideas.**
1. THE OLD LAND BRIDGE: a ruin under the chasm whose pieces you raise to build her a way across.
2. INSIDE THE BEAST: she swallowed something bad; a dungeon in her own body (handled kindly, not gross).
3. THE LOCK: an old flood gate to drain REEDMERE (keep it far away from the rejected FLOODGATES idea: one dungeon only).

**Side quests.** Townspeople's errands at each stop, new people asking to come aboard, stalls that need goods from the
region, the beast herself (food she likes, a thorn in her foot).

**Final boss.** THE DROVER: a rival beast-rider whose machine-beast walks over everything in its way; fought on two
moving backs.

**Code reuse.** Open-map areas, scenario/bot code; new: a moving hub (beast state, the drop and the ground sliding by are
drawn, the town map would grow), a stop/region chain, scene rendering. Medium-high amount of new tech; the camera pull-out
in the vignette is a one-off screen, a real game would want it in-engine with the real zoom.

**Full-game length.** 7 stops, about 7-8 hours.

**In the vignette.** A 26-second scene (side view of the beast with houses, stalls, lanterns and ropes on her back, then
top down over the real 120x70 vale with the camera pulling out to show her size), then the town on her back while she
walks (the ground slides past below the rim, a thump every stride), Old Hob, Kit and Vey, she slows and stops, the rope
ladder drops, and below Vey shows you THE SPLIT: the land bridge is gone, and she can't cross. About 3 minutes.

---

## What the current 24-minute game is missing next to a 6-10 hour adventure of this kind

- **A spine.** No reason to go anywhere except "three wardstones". No villain, no turn, no ending that pays anything off.
- **Length.** 3 dungeons of 6-8 rooms each; a full game wants 7-9 dungeons of 15-25 rooms with a mid-dungeon item and a
  map/compass rhythm.
- **An end boss** and boss fights with more than one idea each (round 4's HUSH WARDEN is the first with real phases).
- **People.** 8 NPCs with a line or two; a full game wants named villages with schedules, recurring characters, and
  people who change as the story moves.
- **Side quests.** None of substance: a trading chain, heart-piece quests, a few character stories.
- **Juice.** Hit stop and shake exist, but there is no item-get fanfare music, no room-clear jingle, no screen-wide
  moments (the restore wave is the first).
- **A world that changes.** Nothing in the vale changes after a dungeon is done.
- **Secrets.** Few: bombable walls, a couple of hidden rooms; a full game has 20+ heart pieces and optional caves.
- **Items as verbs in the world.** The round-3 dungeon tools (HEFT, SWAP, BIND) work but only in their labs/one dungeon.
- **Writing and presentation.** Dialogue had no flair (fixed this round: portraits, voices, effects), no title/ending
  cutscenes, no music variety per region.
