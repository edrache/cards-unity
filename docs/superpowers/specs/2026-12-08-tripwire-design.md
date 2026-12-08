# Tripwire and Bolts — Design

Status: approved by the owner (2026-12-08). Trap 2 in `docs/TRAPS.md`. Values below are playtest hypotheses.

## Intent

Teach one rule: **holes in a wall mark a line of fire.** The owner wants to test knowledge transfer: trap 2 teaches the rule, trap 10 (door-frame spear) later checks whether the player applies it to a different object without being told. So the line of fire must be readable before, during and after the trap fires.

Second requirement: the bolts must be able to hit **anything standing in the line**, not only the delver, so that later enemies can be lured into it.

## Goals

- The player can see where the bolts come from and where they go, and the trace stays afterwards.
- The player can disarm the wire from outside the line of fire with the pole, or step over it carefully.
- Being hit costs time (and so light), never the run.
- Hit resolution does not assume the delver: any body marked as a bolt target can be hit.

## Non-goals

- Enemies themselves, health, wounds, damage numbers.
- A lantern knocked out of the hand (option B, kept for later if the knockdown feels too soft).
- Re-arming or resetting the wire in play; procedural placement.

## The trap

A thin wire across a passage, one tile above the floor line of a row of holes in one side wall.

### Clues

1. **Holes:** a row of small holes in the side wall, level with the wire. Always visible when lit, like other wall art.
2. **Wire:** fades in as the lantern (held or set down) comes near, from transparent to a tunable opacity (default 4%, set by the owner after playtesting), reaching it at ~1.5 tiles. Without light it is not drawn.
3. **After firing:** bolts stay stuck in the opposite wall on the line of the holes; the cut wire hangs loose. Permanent trace of the line of fire.

### Line of fire

The row of tiles between the holes and the opposite wall, along the wire. Each hole fires one bolt along its own lane, in the direction the hole faces, so holes may sit in different walls. A bolt hits the **first bolt target in its lane** counted from the holes and stops there; anything behind it in that lane is shielded. A bolt that hits nothing sticks in the opposite wall.

### Mechanism

- **Trigger:** a bolt target's body entering the wire. A click sounds, the wire catches the foot (the body is held in place until the bolts arrive), then after **0.3 s** the bolts fire. Walking into the wire means being hit.
- **Pole strike on the wire** (reach 2.5, as for other traps): cuts it and fires the bolts after the same 0.3 s. Standing outside the line of fire, the bolts fly past.
- **Stepping over:** when the wire is visible and the delver stands next to it, Interact steps over it carefully: ~1.5 s of world time, then the delver stands on the other side. The wire stays armed. Not offered when the wire is not visible.
- **One-shot:** once fired the wire is spent. In the Gym, rebuilding the station resets it.

### Being hit (the delver)

- The delver is **knocked down for ~5 s**: no movement, no hands, world time and the lantern keep burning.
- Clear feedback: a whoosh, the bolt visibly flying from the hole, a hit flash on the delver, a HUD message ("A bolt knocks you down."), the delver getting up after the delay.
- A held lantern stays in hand and lit.

## Approaches considered

1. **Pure rules class plus a scene component (picked).** Wire state, firing delay and per-lane hit resolution live in a pure C# class in `OsrDungeon.Rules` (like `TrapdoorLid`), covered by EditMode tests. A `Tripwire` MonoBehaviour reads the scene: it finds bolt targets in each lane, asks the rules which is hit, plays the bolt visuals. Deterministic and easy to tune; the same lane resolution serves trap 10.
2. **Physical bolt projectiles** (`Rigidbody2D` colliding with bodies). Looks more literal, but outcomes depend on physics and frame timing, are hard to test, and a player could dodge by luck.
3. **Generalising `PressurePlateTrap`.** Less code now, but that class has no rules layer and trap 10 sits on a door anyway.

## Decided by the owner

- Trap 2 is next, to set up the knowledge-transfer test with trap 10.
- Being hit = knockdown (option A), with a clear effect.
- Approach 1.
- Bolts must be able to hit future enemies lured into the line.

## Builder's calls (proposed, correct if wrong)

- **Bolt target** is a small component any body can carry (the delver now, enemies later) that receives a hit. The delver's reaction (knockdown) lives in its own controller component, alongside `DelverFall`; movement and hands are blocked while it is busy, as during a fall.
- The wire is tripped by any body carrying a bolt target, so a future enemy walking into it springs it too.
- Timing values (0.3 s delay, 5 s knockdown, 1.5 s step-over, 1.5-tile wire visibility) are serialized fields for tuning.

## Gym station

In the free bay (tiles x 40–55, y 4–13) under the label **TRIPWIRE**: a 3-tile-wide passage going south from the aisle, the wire across it about halfway, holes in the east wall on the wire's row, and enough floor north of the wire to strike it from outside the line of fire. A small bay beyond the wire so crossing has a destination. Built by a `BuildTripwireStation` method in `GymSceneMenu`; the "NEXT ELEMENT" free bay moves elsewhere.

## Playtest questions

- Does the player notice the holes before the wire, and connect them?
- After the first hit (or near miss), do they strike the wire from the side on their own?
- Do they treat the stuck bolts as a reminder of the line of fire?
- Is a 5 s knockdown readable and does it hurt enough to be remembered?

## Left to the builder

Art for holes, wire (intact and cut) and bolts; sound placeholders; exact collider sizes; how the bolt flight is animated.
