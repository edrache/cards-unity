# OSR Dungeon Roadmap

Current proposal — [First treasure run](NEXT_STEPS.md) breaks iteration 3 into playable steps and includes a playtest log.

The order below is a proposed playtest sequence. The discussion sketched both a narrow movement, light, and timing experiment and a fuller playable dungeon. Start with the narrow experiment, then build toward the fuller loop in small increments.

| Iteration | Playable scope | Playtest evidence to collect |
| --- | --- | --- |
| 0. Project baseline | Read-only Unity inspection and a baseline Play Mode check when authorized. | Identify the existing entry scene, reusable systems, and actual blockers. Confirm what must change for the first slice. |
| 1. Explore and interact | A tiny authored route with top-down movement, depleting light and a light bar, and a repeatable hold-and-release interaction. | Watch a first attempt and several repeats. Can players read the route, understand the timing cue, and get more fluent without losing room to think? |
| 2. Hands, pole, and trap | Two hands, a held light, a ten-foot pole, and an authored trap with clues and a route past it. | Do players notice the clues before triggering the trap? Can they explain the mechanism, test it from a distance, and make an intentional hand or route choice? |
| 3. Treasure and the return | Short authored expedition with a treasure, a choice of routes, an exit, automatic food depletion, and encumbrance with discard on overload. | Do players recognize the costs of keeping heavy loot? Observe when they turn back, what they discard, and whether they can bring treasure out. This is the first fuller dungeon loop. |
| 4. Rest and interruption | Test resting anywhere, with a consequence for remaining exposed. Add the smallest dungeon event or simple enemy behavior needed to interrupt rest. | Can players choose a resting place for a reason, recognize the interruption, and react without losing track of their resource state? |
| 5. Avoidance, combat, and death | A small encounter with avoidance and escape routes, simple combat, and the current total-loss death rule once reset boundaries are defined. | Is avoidance a viable choice? Can players read when to escape and understand what they lost after death? |

Keep hirelings, equipment progression, larger dungeon structure, persistence, and procedural trap generation for later decisions. For trap variation, test transfer of knowledge across authored configurations before investing in generation. Close each iteration with observations, reproducible issues, and a decision to refine the slice or proceed.
