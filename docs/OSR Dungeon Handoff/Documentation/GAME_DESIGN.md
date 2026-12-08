# OSR Dungeon Game Design

## Confirmed decisions

| Area | Decision |
| --- | --- |
| Format | A simple old-school revival (OSR) dungeon RPG in Unity with a top-down 2D presentation. Sparse visuals should leave room for imagination while keeping meaningful details visible. Simple pixel art is a preference. |
| Expedition | Explore, survive, and carry valuable treasure out. The long-term setting is a megadungeon with room for shorter dungeons that can be cleared more quickly. Treasure extraction remains a goal while the reward and progression rules are deferred. |
| Time | World time runs continuously during play. Planning, hesitating, and interacting do not pause it. |
| Light and food | Light and food are expedition resources, shown as bars alongside encumbrance. The food bar falls over time automatically. Eating requires no player action. |
| Hands and encumbrance | The character has two hands. A held light source occupies one hand. Items require at most one hand to use. Routine pickups require no manual item shuffling. When overloaded, the player can choose what to discard. |
| Tools and traps | The ten-foot pole is a signature tool for probing from a distance. Traps should be detectable through clues and understandable through consistent rules. Trap variation should give players new setups to investigate and work out how to disarm. |
| Interactions | Aim for small, learnable interactions that become fluent with practice. Holding a button and releasing it at the right moment is the owner's example. The exact gestures and how broadly to apply them are open. |
| Rest | The player may rest anywhere. Enemies or other dungeon events can interrupt rest. |
| Combat and death | Combat should be satisfying and mechanically simple, with avoidance preferred. The current death rule is total loss. The precise state covered by that rule and the reset flow still need definition before implementation. |
| Development | Build in small increments and playtest each one before expanding. |

## Hypotheses to test

| Hypothesis | What to watch for |
| --- | --- |
| Movement and a time-limited light source create deliberate exploration. | Players use their light to inspect the route and judge how long they can linger. Compare this with players rushing past details or failing to see them. |
| A repeated hold-and-release gesture becomes fluent. | Players can explain what to do, succeed more reliably with practice, and move on without repeated prompts. Compare a basic on-screen cue with animation or sound only if the basic interaction works. |
| Two occupied hands create meaningful choices. | Players deliberately free a hand to use a tool and can predict what happens to the light source. Setting a torch down and letting it continue to burn is a candidate interaction. |
| Trap knowledge transfers between setups. | Players can connect visible clues to a cause, test it with the pole, and infer a way to bypass or disable a related trap. Begin with authored setups. A compatible trigger, mechanism, and effect model is a later experiment. |
| Resources create trade-offs on the return trip. | A heavy treasure may slow the player and increase light and food use. Test whether the player recognizes why and can make a deliberate decision to keep or drop something. The slowdown curve and thresholds remain open. |
| Interruptible rest creates a decision about location. | Players explain why they chose a spot or moved. Test gradual fatigue recovery and whether an interruption should preserve recovery already earned. |
| Information can carry tension. | Compare readable environmental clues, light coverage, and sound cues. Walk, sneak, and run trade-offs and distinct light-source types are candidates for later tests. |

## Deferred features and decisions

- **Progression.** The owner prefers equipment that opens up ways to survive. Treasure-to-reward rules, unlocks, and item persistence are deferred.
- **Hirelings and dungeon scale.** Hirelings are part of the long-term vision. Their hiring, roles, and controls are deferred, as are megadungeon layout, shortcuts, and persistence between expeditions.
- **Trap generation.** The target is understandable variation. Generation rules, compatibility, clue placement, and fairness checks will follow authored examples.
- **Enemy behavior, combat, and death handling.** Explore avoidance, pursuit, escape, and simple combat after the exploration loop. Define what a loss resets before implementing death.
- **Other open choices.** Resource rates and depletion effects, rest recovery and timing, action bindings, detailed art direction, and the full interaction vocabulary.

## Source and decision status

[Projekt gry RPG OSR](chatgpt-conversation://6b17e443-8064-83eb-98fc-1af222bd76b9) records the original design discussion. The owner's later clarifications establish continuous time, automatic food depletion, and discard decisions on overload. The assistant's suggested timings, controls, system models, and prototype sequences are proposals.
