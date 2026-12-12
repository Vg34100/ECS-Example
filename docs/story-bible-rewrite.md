# VECTOR: Story revision around REWRITE (APPROVED 2026-12-12)

Builds on `story-bible.md` (approved 2026-12-04); where they differ, this revision wins. Same 3 acts, 15 missions, voices, bosses and twist. What changes: REWRITE becomes the thread that runs through every mission, and ships are units you take back from the Chorus. The user approved it 2026-12-12 ("i think i approve").

## Why REWRITE fits the story

The premise already says the Chorus "rewrote the shapes that maintained the Grid into hunters". So every enemy is a captured maintainer, and VECTOR is the one program that can write them back. The Chorus takes voices; VECTOR gives them back. That makes the core move the plot, not a power-up.

Light twist on top of the existing one (Act III): REWRITE is the same tool the Chorus uses. NOVA built it to maintain the Grid; the Chorus is what happened when the rewrite ran wild during the first shutdown. ECHO says it first ("you write the way they do, rookie"). The ending is VECTOR using the Chorus's own power on the Chorus.

## Rules for using REWRITE in Story

- Story always has REWRITE on (no hook toggle), from the moment NOVA hands it over in M1.
- It grows in three steps, one per act:
  - **Act I, enemies.** Take shapes back (what the prototype does today).
  - **Act II, the Grid.** Rewrite *objects* too: gates, hazard lasers, pylons, egg clusters. Their effect flips to your side.
  - **Act III, the Chorus writes back.** The Chorus can rewrite your allies back to its side, and the final boss is beaten with one last rewrite.
- One new REWRITE idea per mission at most, taught by one NOVA line. No tutorial panels.
- Ships: Act I is the plain VECTOR (no rule). From Act II you rewrite a captured unit in a mission and it becomes a ship (NEEDLE M6, ECHO M8, ANCHOR M9, TETHER M12; PRISM stays open, post-game or M14).

## Act I: WAKE (learn the verb)

1. **SIGNAL WAKE**: NOVA unlocks REWRITE after the 2nd pylon; a damaged Chaser waits by pylon 3. Objective adds "rewrite 1 shape".
   - NOVA "These shapes were mine once. Hold REWRITE close to one. Bring it home."
   - post: NOVA "It remembers. They all might."
2. **DEBRIS RUN**: a Shielder guards each generator gate; rewritten, it escorts you down the trench and blocks laser shots.
   - NOVA "That Shielder is guarding the wrong side. Fix that."
3. **RELAY SIEGE**: rewritten allies help hold the relay; carriers can't be rewritten (too big yet), which sets up the cap.
   - NOVA "Three at a time, VECTOR. More than that and I lose the thread."
   - post: CHORUS "...you took one back... noise..."
4. **THE FORK**: the routes become a REWRITE choice. ASSAULT: destroy the captured maintainers (fast). RESCUE: rewrite 6 captive shapes held in cages (slower, the Grid keeps more of itself). Same mission code, new objective on the rescue route.
   - post (rescue): NOVA "Six voices back. The Grid remembers that."
5. **THE WATCHER**: its shield pylons fire at you; rewrite a pylon and its beam turns on the Watcher's shell.
   - mid (50%): NOVA "Its pylons answer to whoever writes last. Make it you."
   - post: CHORUS "you write like us. we are coming to listen." (new line, plants the twist)

## Act II: THE DEEP GRID (rewrite the world)

6. **DARK SECTOR**: rewritten shapes glow cyan and carry light, so allies are moving lamps. A captured fast scout (NEEDLE) is hidden near beacon 3: rewrite it to unlock the **NEEDLE** ship.
   - NOVA "Anything you take back shines. Use them."
7. **COURIER**: the courier is itself a rewritten Tank (it trusts you, which is why it only moves near you). Enemies can't rewrite it back yet.
   - mid: NOVA "The maps mention ECHO. And a key I wrote, a long time ago."
8. **ECHO** (big change): the duel can't be won by damage alone. At 0 health ECHO is pinned and you must hold REWRITE through a final volley to free them. ECHO joins as a voice and unlocks the **ECHO** ship.
   - mid (50%): ECHO "...you write the way they do, rookie... do it fast..."
   - post: ECHO "...clean signal. Feels weird. Thanks." / NOVA "...ECHO. I'm sorry."
9. **COLLAPSE**: the 3 anchor nodes are rewritten instead of destroyed (each one you take stops its floor section falling). The last node is the **ANCHOR** unit itself: rewriting it unlocks the ANCHOR ship.
   - post: NOVA "I sealed them in, VECTOR. I used this key to do it. It went wrong."
10. **THE DIVIDER**: its split pieces are rewritable; turn the halves against each other. Hazard lasers in the trench can be rewritten off (or aimed at the hunter).
   - post: CHORUS "you took our body. we will take your voice." (unchanged)

## Act III: THE SOURCE (the Chorus writes back)

11. **FALSE SIGNAL**: the False Mind's clones are rewritable; the real one isn't (the rewrite ring breaks on it). That's how you find it. FALSE NOVA tells you to "rewrite the left one".
12. **HIVE**: egg clusters can be burned or rewritten. Rewritten clusters hatch shapes for you for a few seconds. The cluster's keeper is the **TETHER** unit: rewriting it unlocks TETHER.
   - NOVA "Burn them, or teach them. Your choice."
13. **LAST RELAY**: the Chorus starts rewriting your allies back (an enemy channel with a visible magenta ring you can interrupt by shooting the caster). The ally cap goes up to 5 for this mission only.
   - mid: CHORUS "so many voices. we only need one."
14. **THE THRONE**: the King's guards are rewritable and will hold the shrinking walls back a little. ECHO's line changes to fit them flying beside you.
15. **THE CHORUS**:
   - Phase 1 RING: fragments are rewritable (they turn and hit the ring).
   - Phase 2 SPLIT: the Chorus rewrites your allies back.
   - Phase 3 CHOIR: the core's shield drops; the last hit is a long REWRITE on the core, under fire.
   - post: CHORUS "...we... remember... the Grid..." / ECHO "...thanks, rookie..." / NOVA "Grid online. Every relay. Every sector." / NOVA "Welcome back, VECTOR."
   - The ending changes from silencing the Chorus to taking it back: the shapes go home.

## New tech this needs (generic, for planning, built after approval)

- `Conversion` extended to objects: a `Rewritable` marker plus an `OnRewritten` effect (gate opens, laser turns off or changes owner, pylon beam flips, cluster spawns for you).
- Enemy-side channel: enemies (and the Chorus) can channel REWRITE on your allies, shown as a magenta ring that breaks when the caster is hit.
- Boss "rewrite finish": a boss pinned at 0 health that ends with a channel (ECHO, the Chorus).
- Story objective type "rewrite N" and a per-mission ally cap.
- Ships: selection screen plus the per-ship rules (EARNED / GRAZE / WRECKAGE / REWRITE specialist).

## Build order after approval

1. Story REWRITE always on, plus Act I changes (M1 handover, M2 Shielder escort, M4 rescue route, M5 pylons).
2. Object rewriting plus Act II, with the ship unlocks (needs the ship select screen).
3. Enemy-side rewriting plus Act III and the new final.

Each act ships as its own branch with footage in the Build Log.
