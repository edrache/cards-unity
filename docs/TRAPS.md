# Trap Catalogue

Status: proposals from 2026-12-08. Except where marked **Built**, every trap here is a hypothesis to playtest; none is confirmed design until the owner decides. Build one at a time, each with a Gym station (see `CLAUDE.md`).

## Shared trap rules

- **Trigger → mechanism → effect.** The trigger is detectable, and the effect visibly comes from somewhere: a hole, a slot, a gap, a channel.
- **Clues mean the same thing everywhere:**
  - cleaner tiles in the dust: something moves here;
  - holes in a wall: something shoots along that line;
  - a slot in the ceiling: something drops;
  - a flickering lantern flame: a draft, so a void nearby;
  - bones: someone already died here.
- **The ten-foot pole is the universal test.** A strike from a distance either reveals, triggers or blocks a trap. Items need at most one hand, so the pole has the same reach and effects whether the lantern is held or set down. Where the lantern sits still matters: it lights clues, carries the draft clue, and can be lost.
- **Traps cost resources, not instant death:** time (and with it light and food), the route, an item, the pole. Only ignoring several warnings should kill.

## Traps

### 1. Pressure plate and grate — **Built** (`PressurePlateTrap`)
- **Clues:** the plate is cleaner than the floor around it; a slot in the ceiling above the passage.
- **Solution:** press the plate with the pole from a distance, or wedge it.
- **Teaches:** a plate underfoot and a slot overhead are one mechanism.

### 2. Tripwire and bolts — **Built** (`Tripwire`, `BoltTarget`, `DelverHold`; spec `docs/superpowers/specs/2026-12-08-tripwire-design.md`)
- **Clues:** a thin wire above the floor, visible only up close in lantern light; holes in the opposite wall.
- **Solution:** pull the wire with the pole from outside the line of the holes, so the bolts fly past, or step over it.
- **Effect:** each hole fires one bolt that hits the first bolt target in its lane (the delver now, enemies later) and knocks it down for ~5 s; missed bolts stay stuck in the opposite wall.
- **Teaches:** wall holes mark a line of fire. Prepares trap 10.

### 3. Corridor pendulum
- **Clues:** a long ceiling slot along the corridor, horizontal scratches on both walls, a rhythmic whoosh.
- **Mechanism:** a plate before the corridor starts a blade swinging at a fixed rhythm.
- **Solution:** cross in time with the swing, using the same hold-and-release gesture as timed doors and locks. Or push the pole into the slot to stop the blade, and lose the pole.
- **Teaches:** the door gesture is useful elsewhere.

### 4. Trapdoor — **Built** (`Trapdoor`, `RubbleClimb`; spec `docs/superpowers/specs/2026-12-08-trapdoor-design.md`)
- **Clues:** lid tiles without dust, lantern flicker from the draft, a hollow pole tap.
- **Solution:** a pole strike swings the lid open for 3 s and reveals the hole. Walk the ledge (setup A), or jam the hinge with the pole and leave it behind (setup B).
- **Effect:** a fall into a pit and a timed climb out.
- **Teaches:** sound the floor before trusting it.

### 5. Flooding chamber
- **Clues:** a horizontal sediment line on the walls, wet tiles, a blocked drain, a door with no handle on the inside.
- **Mechanism:** weight on the threshold slams the door shut, and inlets start letting water in. Water puts out a lantern standing on the floor.
- **Solution:** wedge the door open with the pole before entering (the pole stays in the door), or unblock the drain.
- **Teaches:** the sediment line shows how high the water rises. A lantern set down can be lost.

### 6. Firedamp chamber
- **Clues:** soot on the ceiling, charred bones, a hiss, a greenish lantern flame.
- **Mechanism:** the gas ignites when an open flame enters.
- **Solution:** set the lantern down outside and cross in the dark from what was seen earlier, or open a far door and wait for the gas to clear (costs time).
- **Teaches:** light can be the enemy. The strongest test of the hands and light choice.

### 7. Needle lock
- **Clues:** a greenish stain around the keyhole and a second, smaller hole beside it.
- **Mechanism:** the needle fires only on a failed lock-pick. A real key is safe.
- **Effect:** poison, so the food bar drains faster. A resource penalty, not death.
- **Teaches:** keys are worth collecting instead of forcing every lock. Fits the existing lock-picking minigames.

### 8. Weighted pedestal *(needs treasure and encumbrance, roadmap iteration 3)*
- **Clues:** a gap around the pedestal, chains disappearing into the ceiling, a grinding sound when the treasure is touched.
- **Mechanism:** lifting the heavy treasure starts gratings lowering over the exits. They move slowly and can be heard all the time.
- **Solution:** leave an item of similar weight from the pack, or run at once.
- **Teaches:** weight matters. Ties the trap to treasure and encumbrance.

### 9. Crumbling bridge *(needs treasure and encumbrance, roadmap iteration 3)*
- **Clues:** cracked planks, bones at the bottom of the chasm, creaking underfoot.
- **Mechanism:** the bridge holds only a light delver. Empty-handed you cross; carrying treasure back, you do not.
- **Solution:** carry the loot over in parts, drop something, or find another way back. A pole tap knocks a weak plank loose and shows how fragile it is.
- **Teaches:** a route that works one way may fail on the way back. The best test of discard decisions.

### 10. Door-frame spear
- **Clues:** holes in a door frame, scratches on the floor right before the threshold.
- **Mechanism:** opening the door from up close fires a spear at waist height.
- **Solution:** push the door open with the pole from the side, outside the line of the holes.
- **Teaches:** a transfer check after trap 2: the same clue on a different object. If the player works it out alone, knowledge transfers.

## Suggested order

- Traps 1, 2 and 10 test whether knowledge transfers: one wall-hole rule in three places.
- Traps 4 and 6 test the lantern and the hands.
- Traps 8 and 9 wait for treasure and encumbrance.
