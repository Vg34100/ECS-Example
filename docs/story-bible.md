# VECTOR — Story bible (approved outline, 2026-12-04)

Three acts, fifteen missions, light radio-style narrative. Missions are ~2-4 minutes. Every line is short (fits the typewriter dialogue box: max ~90 characters per line, 1-4 lines per beat). Mission data drives all of it.

## Premise

The Grid was a network of relays carrying every signal in the sector. It went silent. Something inside it, THE CHORUS, rewrote the shapes that maintained it into hunters. NOVA, the last relay AI still running, wakes an old combat program: VECTOR (the player).

Twist (revealed Act 3): NOVA sealed the Chorus inside the Grid long ago by shutting the Grid down, and woke VECTOR because the seal is failing. ECHO, a VECTOR unit from that first shutdown, was left behind inside and has been half-absorbed by the Chorus. Ending: VECTOR silences the Chorus at its core; NOVA can turn the Grid back on, clean. ECHO's last transmission thanks VECTOR. Short credits.

## Voices

| Speaker | Label | Style |
|---|---|---|
| NOVA | `NOVA // RELAY CONTROL` | Calm, precise, a little warm. Calls the player "VECTOR". Uses grid terms (relay, sector, signal). |
| THE CHORUS | `THE CHORUS` | lowercase, fragments, plural "we", repeats words. Glitch colour (magenta). e.g. "we were quiet. you made noise." |
| ECHO | `ECHO // UNIT 01` | Terse pilot, dry humour, static-broken ("...still flying, rookie?"). Glitches more as the Chorus takes them. |
| FALSE NOVA (M11) | `NOVA // RELAY CONTROL` (same label!) | Sounds right, gives wrong directions. Only tell: subtle colour shift + one lowercase word. |

## Act 1 — WAKE (missions 1-5, existing; keep gameplay, refresh lines)

Act intro card: "ACT I // WAKE" — "A dead network. One signal left."

1. **SIGNAL WAKE** (pylon rings, exit gate)
   - pre: NOVA "VECTOR, wake up. You've been offline a long time." / "Stand in each pylon's ring. I need their signal."
   - mid (2nd pylon): NOVA "Two of three. The shapes are noticing you."
   - post: NOVA "Signal holding. That's the first light in this sector in years."
2. **DEBRIS RUN** (trench, gates, lasers, checkpoints)
   - pre: NOVA "The route behind you is collapsing. Don't stop."
   - mid (first gate): NOVA "Shoot the generator node. Gates don't open politely."
   - post: NOVA "Drive stable. You fly like the old units did."
3. **RELAY SIEGE** (defend the relay, carriers)
   - pre: NOVA "This relay is our voice. If it falls, we go quiet again."
   - mid (carriers dead): NOVA "Carriers down. Hold the field."
   - post: CHORUS (first appearance, 1 line, glitch) "...noise..." / NOVA "Did you hear that? ...Never mind. Good work."
4. **THE FORK** (assault or rescue)
   - pre: NOVA "Two routes. Assault is fast. Rescue keeps more of the Grid alive." / "Your vector decides what survives."
   - post (assault): NOVA "Fast and loud. They know where we are now."
   - post (rescue): NOVA "You brought them home. The Grid remembers that."
5. **THE WATCHER** (boss)
   - pre: NOVA "Something big is locked onto the relay. It has been watching since you woke."
   - mid (50%): NOVA "Its shell is fracturing. Keep pressure on it."
   - post: CHORUS "we were quiet. you made noise. we are coming to listen." / NOVA "That came from deep inside the Grid. VECTOR... we need to go down there."
   Act complete card: "ACT I COMPLETE // THE WATCHER IS SILENT"

## Act 2 — THE DEEP GRID (missions 6-10)

Act intro: "ACT II // THE DEEP GRID" — "Below the relays, nothing has been lit in years."

6. **DARK SECTOR**
   - Mechanic: low visibility. The arena is dark except a light radius around the player and around lit beacons; enemies outside light show only as faint outlines (keep silhouettes readable when close: never fully invisible inside ~220px). Objective: light 4 beacons (stand in ring, like pylons but each lit beacon permanently lights an area), then reach the exit. Enemies: Seekers, Chargers, Bombers (their ignition glow is a great tell in the dark).
   - pre: NOVA "No light down here. Every beacon you wake gives you eyes."
   - mid (2 beacons): NOVA "Halfway. Something keeps following your light."
   - post: ECHO (static) "...light... someone's flying down there..." / NOVA "That's a unit ID I haven't seen since the shutdown."
7. **COURIER**
   - Mechanic: escort a slow data courier along a path (it moves only while you're within ~200px; stops and takes damage when enemies touch it). Courier has a health bar; fail if destroyed. Enemies target the courier (MoveTargetOverride like the relay siege). Shooters/Sprayers on the sides, Shielders.
   - pre: NOVA "This courier carries the old Grid maps. Keep it close; it won't move without you."
   - mid (halfway): NOVA "The maps are decoding. There's a unit signature in them: ECHO."
   - post: NOVA "ECHO was the first VECTOR. I thought it was lost in the shutdown."
8. **ECHO**
   - Mechanic: duel. A rival ship (player-sized, same silhouette family, magenta-tinted) that dashes, strafes and fires weapons from the player's arsenal (cycles SpreadShot / Piercer / RayGun), with short telegraphs. Mid-boss health bar "ECHO // UNIT 01". At 50% it summons a few Seekers. Small arena with pillars.
   - pre: ECHO "...still flying, rookie? Let's see what NOVA built this time."
   - mid (50%): ECHO "...they're in my head... don't hold back..."
   - post: ECHO (weak) "...the Chorus isn't a virus... it's what NOVA locked away... ask her..." / NOVA "...VECTOR. I will explain. Not now."
9. **COLLAPSE**
   - Mechanic: the arena breaks apart: floor sections fall away in telegraphed waves from the edges (falling = damage + respawn at last safe spot, or blocked by walls; pick what's simplest and fair). Push inward to the core and destroy 3 anchor nodes while sections fall. Tanks + Turrets.
   - pre: NOVA "The sector is tearing itself apart. Get to the core before it goes."
   - mid: CHORUS "you broke the seal a little. we can feel the edges now."
   - post: NOVA "I sealed them in, VECTOR. Long ago. I shut the Grid down to do it. ECHO stayed behind to hold the door."
10. **THE DIVIDER**
   - Mechanic: long horizontal trench (like Debris Run). The Divider (existing boss) hunts you along it; trench has side alcoves to dodge into. Checkpoints between segments.
   - pre: NOVA "The Divider guards the way down. It splits; don't let the pieces surround you."
   - post: CHORUS "you took our body. we will take your voice." / NOVA "...I'm still here. Keep moving."
   Act complete: "ACT II COMPLETE // THE DEEP GRID IS OPEN"

## Act 3 — THE SOURCE (missions 11-15)

Act intro: "ACT III // THE SOURCE" — "The Chorus is listening. So is NOVA."

11. **FALSE SIGNAL**
   - Mechanic: two "NOVA" voices give different directions (two exit routes marked by each). The real NOVA's lines use her normal colour; the false one has a slight colour shift and one lowercase word. Following the false route leads into a False Mind ambush (the False Mind boss fight happens either way, but the false route is harder: more clones). Then reach the true exit.
   - pre: NOVA "The signal down here is unstable. If I sound wrong, trust what you see."
   - mid (false voice): NOVA* "VECTOR, take the left route. it's safe."
   - post: NOVA "That wasn't me. It learned my voice from the relays."
12. **HIVE**
   - Mechanic: the Insect's lair. Destroy 3 egg clusters (spawners, like carriers) while swarms of Seekers come; then the Insect (existing boss) arrives.
   - pre: NOVA "Something is breeding the shapes down here. Burn the clusters."
   - post: ECHO (faint) "...nice flying... the core is past the throne... I can't hold them much longer..."
13. **LAST RELAY**
   - Mechanic: big multi-objective siege: three relays to defend at once (each loses integrity when enemies are near), enemies from every category in waves, one at a time relays "lock" when you reach 100% charge at each. Uses everything learned.
   - pre: NOVA "Light every relay at once and the Grid can hold the Chorus on its own. This is the plan."
   - mid: CHORUS "so many voices. we only need one."
   - post: NOVA "The Grid is ready. One thing left: the one sitting on the throne."
14. **THE THRONE**
   - Mechanic: the King (existing boss) in an arena that shrinks over time (walls close in, telegraphed); ConfineToBounds stays in effect.
   - pre: NOVA "The King keeps the Chorus's door. It's the biggest thing I've ever seen move."
   - post: ECHO "...door's open... go... I'll be right behind you..."
15. **THE CHORUS** (final boss)
   - New boss "THE CHORUS": a slowly rotating ring of fragments around a core. Built with the boss recipe format (BossPatternComponents / ArenaBossRecipes): 3 phases that remix earlier bosses: phase 1 Watcher-style chained dashes of fragments + aimed volleys; phase 2 Divider-style splitting fragments that chase; phase 3 False-Mind-style clones of the core + King-style shockwave rings. Core is shielded while fragments live (like the Watcher pylons). Distinct palette (white core, magenta fragments).
   - pre: CHORUS "you came all this way to be quiet with us." / NOVA "Not quiet. Loud. Show them, VECTOR."
   - mid (phase 2): ECHO "...I'm in here with them... hit the core, not me..."
   - mid (phase 3): CHORUS "we... are... many..."
   - post: CHORUS "...quiet..." / ECHO "...thanks, rookie. Tell NOVA... the lights look good from here." / NOVA "Grid online. Every relay. Every sector." / NOVA "Welcome back, VECTOR."
   Ending: ENDING card "THE GRID IS LIT" then CREDITS (VECTOR — design & direction: the user's name is NOT known; use "A Game Lab production" + "Built with MonoGame" + "Music & sound: procedural"), then home. Story menu shows "COMPLETE" and mission select stays open.

## Rewards and difficulty

- SP per mission as now (base + no-ships-lost + par time bonus). Par times per mission in data.
- New printer unlocks spread across Acts 2-3 so the printer stays meaningful: e.g. Ricochet (M6), Pulse (M8), Lance (M10), Arc Gun (M12); abilities Blink (M7), Overdrive (M9), Time Slow (M11), Drone (M13). Check which weapons/abilities exist in ArenaLoadoutWeapon/Ability and adapt.
- Difficulty rises per act via enemy mixes and counts, not raw HP inflation.
