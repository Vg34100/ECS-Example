# Dig - Game Design Doc

> **2026-12-12:** the run structure and progression are now in `dig-loop-plan.md` (shifts of short levels with a CLOCK OUT / GO DEEPER choice at each lift). It replaces the Core Loop, Run Structure and Deposit Rules sections below.

## Premise
`Dig` is a 2D mining-action roguelite set in a space prison mining operation.
The player is forced underground to work off a large debt.

The main long-term goal is simple:
- pay off your debt

The short-term tension is also simple:
- carry enough gold to survive and buy upgrades
- deposit enough gold to reduce debt
- do not die before cashing in

## Core Fantasy
- descend into unstable cave systems
- mine routes through dirt and rock
- spot valuable ore and larger deposits
- use traversal tools to survive difficult terrain
- decide when to spend, when to bank, and when to push deeper

## Pillars
- Risk vs reward: deeper zones pay better but are harder to escape alive
- Route carving: the terrain is the level, and mining is movement
- Economic tension: carried gold is useful now, deposited gold is progress forever
- Run improvisation: caves, shops, hazards, and enemy nests shift each run

## Core Loop
1. Start at the prison surface outpost / mine shaft.
2. Enter the procedural cave network.
3. Gather gold, iron, bars, relics, and utility items.
4. Spend carried gold in underground shops if needed.
5. Deposit some carried gold at relay terminals or return to the surface terminal.
6. Push deeper for better rewards and rarer finds.
7. Escape or die.
8. Repeat until the debt is paid.

## Economy
### Gold States
Two separate gold states create the main run tension.

- `Carried Gold`
  - found in the cave
  - used for shops during the run
  - lost on death if not deposited
- `Debt Paid`
  - permanently banked progress
  - not spendable
  - directly reduces the prison debt total

### Iron
- secondary resource
- intended mainly for upgrades / progression systems
- not primarily used to pay debt

### Relics
Relics are special objective items.

Recommended rule:
- relics do not act like normal shop currency
- relics convert directly into debt payoff only
- relics are high-value objective finds that justify dangerous detours

This keeps the earlier “goal relic” idea while preserving the carried-gold shop tension.

## Deposit Rules
### Surface Terminal
- converts carried gold to debt at full value
- safest and most efficient banking point

### Relay Terminals
- found deeper underground
- convert carried gold to debt at reduced efficiency
- example tuning target: `80%` conversion value

Purpose:
- let the player reduce risk without fully removing the incentive to return to the surface

## Shops
### Shop Role
Shops are temptation, not just reward.

They should force the player to ask:
- do I bank this gold toward debt?
- or do I spend it now so I can survive and go deeper?

### Shop Currency
- shops use `Carried Gold` only
- deposited debt is never spendable again

### Shop Structure
- underground generated structure
- built out of indestructible material
- contains a background shopkeeper entity
- contains 3 purchasable items on pedestals

### Candidate Shop Items
Strong current candidates:
- stronger drill motor
- bomb pack
- reinforced suit
- lantern upgrade
- shock pick

Possible later additions:
- grapple cable extension
- medkit / repair kit
- rope ladder pack
- ore scanner pulse

## Death / Failure
Recommended baseline:
- lose all carried gold on death
- keep debt already paid
- keep any meta-unlocks tied to iron or long-term progression

Possible later pressure system:
- quota / interest / prison performance penalties
- should be added only after the base loop feels good

## Run Structure
Recommended structure is a hybrid of extraction-based roguelite and objective runs.

Each run contains:
- freeform mining and economy decisions
- one or more concrete objectives

Example objectives:
- retrieve a relic
- destroy an enemy nest heart
- reach a biome gate / target depth
- recover a prisoner cache or black-box crate

## Tools
### Default / Core Tools
- pickaxe
- drill
- grappling hook
- placeable bomb

### Tool Roles
- `Pickaxe`
  - reliable burst mining
  - stronger per hit
- `Drill`
  - continuous weaker mining
  - better for tunneling quickly
  - likely wants heat / battery later
- `Grappling Hook`
  - traversal
  - fall safety
  - repositioning in open caves
- `Bomb`
  - terrain burst removal
  - combat utility
  - bar-breaking utility

### Possible Later Traversal
- rope ladders / placeable anchors

## Health / Survival
Current direction:
- 5-hit health bar

Agreed future systems:
- fall damage
- lantern / darkness mechanic, but not too extreme

Possible later systems:
- air meter
- pressure / depth hazards

## Terrain and Materials
### Terrain Types
- dirt
- rock
- gold pixels
- iron pixels
- gold bars
- iron bars
- indestructible rock / bedrock

### Material Behavior
- dirt should collapse when support becomes weak
- large dirt masses should remain stable
- rock should be more rigid than dirt
- indestructible rock defines boundaries and route constraints

### Indestructible Rock Use
- outer boundaries / fail-safe edges
- cave routing veins inside the world
- shop walls and pedestals
- should shape routes without creating softlocks

## Ores and Bars
### Pixel Ore
- small-value gold and iron found exposed in cave walls

### Ore Bars
- larger embedded deposits
- require multiple hits
- break as a single larger reward event

Purpose:
- create “jackpot” finds
- encourage choosing between quick small profit and bigger risky detours

## World Generation
### Current Direction
- layered biomes
- cave pockets
- open route networks
- ore distribution by depth
- occasional structures like shops

### Strong Future Additions
- enemy nests
- gas pockets
- falling boulders
- water pockets
- fragile floors
- relic chambers
- prison machinery / abandoned shafts

## Biomes
Agreed direction:
- layered biomes are desirable

Suggested first pass:
1. Dirt Layer
   - more open beginner caves
   - basic gold and early shops
2. Stone / Iron Layer
   - tighter routing
   - heavier support structures
   - more iron and hazards
3. Deep Prison Layer / Relic Layer
   - stronger enemies
   - nests
   - relic chambers
   - better debt payoff targets

## Enemies
Current starting point:
- bat enemy

Agreed future direction:
- enemy nests
- environmental threats

Suggested early enemy set:
- bats
- burrower / crawler
- nest heart / hive core

## Long-Term Structure
Primary campaign goal:
- pay off prison debt

Recommended twist after debt is paid:
- debt payoff unlocks endgame rather than ending the game immediately
- possible outcomes:
  - escape run
  - sabotage prison operation
  - reveal that the debt system was fraudulent

## Open Questions
These are not resolved yet.

- exact shop item pool and pricing
- whether iron is only meta-progression or also lightly usable in-run
- whether relay terminals should always be less efficient than the surface
- whether quotas / interest should exist at all
- whether backpack capacity is core or optional
- whether relics are fixed objectives or probabilistic rare finds

## Near-Term Implementation Priorities
1. fix movement feel: unstuck logic and step-up behavior
2. add visible aiming / pickaxe indicator
3. add drill, grappling hook, and bombs
4. add 5-hit health and fall damage
5. add gold bars and iron bars
6. add indestructible veins and boundaries
7. add shop structures with placeholder items
8. add first relic objective type tied directly to debt payoff
