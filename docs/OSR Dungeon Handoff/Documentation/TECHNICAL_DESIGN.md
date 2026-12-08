# OSR Dungeon Technical Design

## Status

Architecture is pending inspection of the existing Unity project. The handoff was prepared separately. Unity version, packages, render pipeline, scenes, code, assets, and build health are unverified. These notes describe required gameplay behavior and questions for the inspection.

## Read-only project inspection

1. Locate the authorized Unity root and read its repository instructions. Record repository status and existing changes where version control is available.
2. Read `ProjectSettings/ProjectVersion.txt`, `Packages/manifest.json`, and the package lockfile if present. Identify the editor version, installed input and rendering packages, and test facilities.
3. Identify the starting scene and how it is launched. Inspect scene and prefab references, player movement and input, camera, collision layers, light rendering and UI, runtime initialization, and any existing world state. Record relevant paths.
4. Identify existing reusable behavior, gaps for the first playtest, and any baseline warnings or blockers. When authorized to open the project, check it in the matching editor and record its baseline Play Mode result. Check with the owner before any editor or package migration.
5. For each gap, propose the smallest change that fits the existing project. Record the chosen hook, the affected files, and how to verify it. Resolve decisions that depend on the inspection before implementing the prototype.

## Behavior to support and ownership to establish

| Feature | Behavior to preserve | Evidence needed before choosing an implementation |
| --- | --- | --- |
| World time | Waiting and performing a task both advance active gameplay. Light and later food depletion continue while the player deliberates. | How the project currently advances gameplay and handles UI, pause, and scene changes. Determine whether existing time handling supports consistent elapsed-time behavior across frame rates. |
| Movement and light | A small route is navigable. Active light depletes over time and the player gets readable information about what they can inspect and how much light remains. | The existing controller, camera, rendering pipeline, UI, and level assets. Match lighting and feedback to this setup. |
| Timed interaction | The first gesture has clear start, release, outcome, and feedback. Define and verify what happens after an early or late release, on leaving range, and on restarting the scene. The world keeps running. | Existing input bindings, object targeting, and interaction lifecycle. Reuse those paths where possible. |
| Hands and tools | Later, each occupied hand is accounted for. A held light occupies one hand and a pole can probe a valid target from further away. Picking up and dropping should keep hand and world state consistent. | Existing item ownership, interaction range, and drop behavior. Decide how hand and carry state fit together after inspection. |
| Traps | A later authored trap gives observable clues and behaves consistently when probed, triggered, bypassed, or disabled. | Existing collision, event, and object-state patterns. Keep initial behavior small enough to test before considering a generator or shared component model. |
| Extraction and supplies | Later, extraction registers when treasure reaches the exit. Carried weight drives encumbrance; elapsed time drives food depletion. Rest can be interrupted. | Existing item and scene state and any expedition boundary. Defer persistence and reset architecture until scope and loss rules are defined. |

## Verification

Record the editor version, starting scene, steps, and observed results. In the first slice, verify movement and collisions, light consumption during idling and interaction, the timed release outcomes, and scene restart. Use the project's available verification workflow after inspection. Record remaining editor checks when access is limited.
