# Trapdoor — Design

Status: approved by the owner as the next trap to prototype (2026-12-08). Values below are playtest hypotheses.

## Shared trap rules (apply to every future trap)

- Every trap is trigger → mechanism → effect. The trigger is detectable; the effect visibly comes from somewhere.
- Clues mean the same thing everywhere: cleaner tiles in the dust = something moves here; a draft (lantern flame flicker) = a void nearby.
- The ten-foot pole is the universal test: a strike from a distance either reveals, triggers or blocks. One hand = short reach with the lantern held; two hands = longer reach and a stronger push, lantern set down.
- Traps cost resources (time, light, the pole, the route), not instant death.

## The trap

A 2×2-tile lid in the floor of a passage, flush with the floor.

### Clues

1. **Dust:** the lid tiles look cleaner than the surrounding floor (art only).
2. **Draft:** within ~2.5 tiles of the lid the lantern flame flickers (light intensity pulses). The draft depends on where the lantern is, held or set down.
3. **Hollow tap:** a pole strike on the lid gives a third tap sound and impact colour ("hollow"), distinct from floor and wall.

### Mechanism

- **Trigger:** the delver's weight. Entering a closed lid drops the delver into the pit. Entering an open hole does the same.
- **One-handed pole strike** on the lid: hollow tap only.
- **Two-handed pole strike** on the lid (lantern set down): pushes the lid open on its counterweight for 3 s, then it closes. Shows exactly where the hole is.
- **Pole strike on the hinge gap** (a thin strip along one edge of the lid): the pole jams the lid shut and stays there. The delver no longer holds the pole. The lid is then safe to walk on.
- **Picking the jammed pole up** re-arms the lid.
- After a fall the lid stays ajar (permanently open, visible hole).

### Setups

- **A (ledge):** a one-tile solid floor strip along a wall beside the lid. Tapping reveals it; walking along it passes.
- **B (full width):** no ledge. The way past is to jam the hinge with the pole, leaving the pole behind, or to come back for it and re-arm the lid.

### Fall

- Screen fades, the delver lands in a small pit room. No damage (no health system yet).
- Whatever is held comes along (a held lantern stays lit). A lantern set down stays above, so the pit is dark.
- A lantern set down on the lid falls into the pit when the lid opens.
- Climbing out: rubble climbed with the lock-picking gesture: 5 handholds, a miss slips one handhold back. Target ~15–20 s of world time.
- The delver comes out beside the lid; the lid stays ajar.

### Playtest questions

- Does the player notice a clue before stepping on the lid, and which one?
- After the first hollow tap, do they start sounding the floor on their own?
- In setup B, do they understand they left the pole and come back for it deliberately?
- Is the pit penalty readable, too soft or too harsh?

### Out of scope

Real dungeon levels, damage, procedural placement, gamepad aiming of the pole at the lid.
