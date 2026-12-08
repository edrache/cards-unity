# OSR Dungeon Tasks

## Before implementation

- [ ] Verify access to the existing Unity root and authorization for project edits. Read the local instructions and complete the inspection in [Technical Design](TECHNICAL_DESIGN.md).
- [ ] Record the editor version, packages, entry scene, baseline, and reusable movement, light, UI, and interaction code. Identify any changes needed for the prototype.

## Iteration 1

**Question.** Can players explore under light pressure and learn a small timed interaction through repetition?

- [ ] Reuse or set up a compact authored route with a short stretch to inspect and one repeatable interactable, such as a heavy door. Provide a straightforward way to restart the slice.
- [ ] Verify top-down movement and collision through the route from the project's normal play entry point or a documented prototype scene.
- [ ] Add or reuse a light source with a readable remaining-light bar. Choose provisional range and burn time for a short test, and record the values used.
- [ ] Test one hold-and-release interaction. Give an understandable timing cue and distinct feedback for a successful, early, or late release. Make the outcome observable, such as a door opening on success. Decide how to reset the attempt and how leaving range cancels it.
- [ ] Check that light keeps draining while the player waits or performs the gesture, that timing outcomes follow the chosen rules, and that restarting restores a known state.
- [ ] Observe a playtest from spawn through a first attempt and several repetitions. Record whether the player noticed the interactable, understood the cue, improved with practice, and had time to observe the route. Record what they did and where they hesitated or became confused.
- [ ] Record the build or scene tested, provisional settings, observations, and issues. Decide whether to tune the slice or proceed to the next iteration in the [Roadmap](ROADMAP.md).

## Scope limit

Iteration 1 covers movement, light, and one timed interaction. Hands, the ten-foot pole, and the first trap follow in Iteration 2. Treasure extraction, food, encumbrance, resting, enemies, combat, death handling, progression, procedural generation, and hirelings remain outside this slice.
