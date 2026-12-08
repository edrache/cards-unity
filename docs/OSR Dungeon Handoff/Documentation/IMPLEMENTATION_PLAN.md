# OSR Dungeon implementation plan

The first playable milestone is a small, authored route with top-down movement, a dwindling light source, and one heavy door that opens when the player presses the interaction button a second time at the right moment. The playtest asks whether players have time to inspect their surroundings and whether the gesture becomes easier through repetition. Gameplay time advances while the player waits, moves, or interacts.

## Iteration 0 — Unity baseline

| Area | Finding from repository inspection |
| --- | --- |
| Project | The existing Unity root is on branch `game/OSR`. The working tree includes untracked handoff documents and Unity asset metadata. Use the existing project and preserve those files. |
| Editor and packages | `ProjectSettings/ProjectVersion.txt` specifies Unity 6000.3.10f1, which is installed locally. The manifest and lockfile show URP 17.3.0, Input System 1.18.0, Test Framework 1.6.0, and UGUI 2.0.0. |
| Scene and runtime | `ProjectSettings/EditorBuildSettings.asset` lists `Assets/Scenes/SampleScene.unity` as the sole enabled scene. It contains a perspective camera, a directional light, and a Global Volume. Inspection found no project gameplay scripts, gameplay assembly definitions, player controller, collision layout, or HUD to reuse. |
| Input | `Assets/InputSystem_Actions.inputactions` is registered in the project settings. Its `Player` map already has `Move` and `Interact` bindings. `Interact` uses an action-level `Hold` interaction. |
| Rendering | The PC and Mobile URP assets point to Universal Renderer entries. A prototype camera using `Light2D` needs a 2D Renderer entry and lit sprites. |
| Play Mode | `SampleScene` entered Play Mode in Unity 6000.3.10f1. The Unity Console reported no warnings or errors during the baseline check. |

At implementation kickoff, open the project in 6000.3.10f1, run `SampleScene` in Play Mode, and record import, compilation, and Console results. Check that the selected PC URP asset can serve a prototype camera through an additional 2D Renderer entry. Resolve any issues found before wiring the slice.

## Iteration 1 — Explore and interact

| Order | Work | Likely files and verification |
| --- | --- | --- |
| 1 | Create a short route with a start point, a corner or detail worth inspecting, and one heavy door. Add an orthographic camera, `Rigidbody2D`, and 2D colliders. Drive movement from the existing `Move` action. | New `Assets/Scenes/OSRPrototype.unity` and movement code under `Assets/Scripts/`. Open the scene directly for editor tests. Verify cardinal and diagonal movement, wall collision, and that the closed door blocks passage. |
| 2 | Attach a local light to the player. Add a UGUI bar driven by the same remaining-light value used by the scene light. Use a black ambient light and camera background so unlit rooms are invisible. Make walls and the closed gate cast hard shadows from their collider outlines. Keep the HUD and Restart button visible after depletion. | Use the prototype camera's 2D Renderer. Check that the bar and light reach their depleted state together, that idle and interaction time consume light at the same rate, and that light reaches the passage once the gate opens. |
| 3 | Start timing on the first press in range and evaluate on the second press. Center a circular gauge on the gate and mark the timing window in gold. An early or late press and a timeout keep the door closed and allow a fresh attempt. Success opens the passage. Leaving range cancels the attempt and hides the interface. | Use the existing `Interact` bindings with press-only input. Keep the timing outcome independent of the UI under `Assets/Scripts/`. Check early, valid, late, and canceled attempts and verify that the door collider follows its state. |
| 4 | Add a visible restart. Reload the test scene so position, door, held input state, and light start from known values. | Prototype scene and a focused restart path. Register the scene in the build profile when verifying a standalone run, or earlier if required by the chosen scene reload path. Restart after a failed attempt, after opening the door, and after the light runs out. |

Provisional desktop controls are WASD or arrows to move and E to interact. Start the lighting check with 60 seconds of burn time and a radius that reveals the next corner from its approach. Start the door timing check with a 0.8–1.2 second timing window. Keep the values editable in the Inspector and record the ones used for each session. These are playtest settings.

### Playtest exit criteria

- The documented scene starts from a known state, passes the movement, light, interaction, and restart checks, and introduces no Console errors in the tested flow.
- Observe a first run with no verbal coaching, followed by several door attempts across one or more runs. Record whether the player notices the door, explains the timing cue, and succeeds more consistently with practice.
- Record where the player pauses to look, rushes, or loses their bearings. Keep the scene or build identifier, tuning values, and reproducible issues with the observations. Use that evidence to tune the slice or proceed to hands and traps. Confirm any lasting design decisions with the owner.

### Iteration 1 implementation and verification

- Open `Assets/Scenes/OSRPrototype.unity` in Unity and enter Play Mode. Move with WASD or the arrow keys, press E at the gate and press E again in the marked window, and select Restart to reset the route. The prototype is first in the scene list for builds. Both URP quality assets now include the 2D Renderer used by the prototype camera.
- Verified settings were 60 seconds of burn time, 4 world units of initial lantern radius, and a 0.8–1.2 second timing window. Unlit scenery is black. After the lantern goes out, only the HUD remains visible.
- The initial scripted Play Mode run checked normalized movement, wall and gate collision, light drain while idle and interacting, depletion, early and late release, cancellation on leaving range, rearming, successful passage, and restart through the mouse-driven button. The Console had no errors. Unity logged two Metal warnings about memoryless depth-surface load and store actions. The route and the lantern rendered in the inspected frames.
- A follow-up Play Mode run verified that releasing the first press leaves the timer running, holding through the window cannot open the gate, and an in-window second press opens it immediately. Early and late presses, timeout, and leaving range all ended the attempt. Sampled Game view pixels on unlit floor and wall were RGB zero. After depletion, sampled pixels at the player and gate were also RGB zero, and the HUD remained visible.
- The shadow and gauge check measured RGB zero behind a wall and behind the closed gate while the points were within lantern range. The passage was lit once the gate opened. The gauge was centered on the gate, drew its gold sector, and disappeared when the gate opened or the player left its range.
- A player playtest is pending. The scripted run confirms the mechanics. The first uncoached session will test whether the timing cue is understandable and whether the light leaves enough room to explore.

## Following iterations

| Iteration | Deliverable and question |
| --- | --- |
| 2. Hands, pole, and trap | Two occupied hands, a light source, a ten-foot pole, and one authored trap with clues and a bypass. Can the player reason about the trap before triggering it and deliberately choose a tool or route? |
| 3. Treasure and the return | A short expedition with route choice, extraction, automatic food depletion, and encumbrance with discard on overload. Does a heavier treasure change what the player carries and when they head back? This is the first full expedition loop. |
| 4. Rest and interruption | Rest anywhere and add the smallest dungeon event needed to interrupt it. Does the player choose a location for a reason and react to the interruption? |
| 5. Avoidance, combat, and death | Add one encounter with a way around it, an escape route, and simple combat. Agree with the owner on what total loss resets before implementing death. |

Progression, hirelings, persistence, megadungeon structure, and procedural trap generation remain deferred. Test whether knowledge transfers between authored trap setups before designing a generator.

### Iteration 2 playtest setup

- Start in `Assets/Scenes/OSRPrototype.unity`. The top-down character turns toward the cursor. Click the pole to pick it up. Aim at the gate and click to start, then click the gate or its dial while the marker is in the gold sector. The lantern occupies the left hand and the pole occupies the right.
- Aim at the plate and click or use **F** to probe it. The pole reaches 1.45 world units with the lantern held and 2.5 with both hands available. Use **Q** to set down or recover the lantern. It stays lit and consumes fuel while on the ground. Solid objects block probing.
- With the pole equipped, the faint ring shows where a tap will land. It follows the cursor up to the pole's reach and stops at the first solid surface. Left-clicking taps the indicated point, with distinct floor and wall sounds. In reach, the gate keeps its click interaction.
- Stepping on an armed plate drops a grate across the direct route. A passage to the south reaches the same far alcove while the grate is closed. Restart restores the starting hands, loose pole, closed first gate, and armed plate.
- The scripted Play Mode run checked pole pickup, a stationary burning lantern, retrieval, two-handed probing, a blocked probe behind the first gate, passage across the wedged plate, and reset. Keyboard movement reached the far alcove via the southern bypass with the plate armed and after the grate had dropped.
- The cursor-control run verified facing and separate equipment anchors, off-target clicks, door timing with the mouse, a blocked probe through the closed gate, one- and two-handed reach at the same target, a close one-handed probe, and mouse-driven restart.
- The pole contact check verified that the preview and impact agree for floor and wall taps, that the pole tip reaches the indicated point during the stroke, and that only a tap that reaches the plate wedges it. The gate interaction and restart also passed.
- In an uncoached session, observe whether the player notices the plate and recessed grate track, understands why they need to free a hand, and chooses the pole or the bypass deliberately. Keep the 60-second lantern duration as the starting test value.

## Dungeon authoring

- Duplicate `Assets/Scenes/OSRPrototype.unity` to start with the player, camera, HUD, and existing interactions. To start the layout from scratch, add `Assets/OSRPrototype/Tiles/DungeonGrid.prefab` to the scene and unpack the instance before painting. Grid cells are 0.5 world units.
- Open **Window → 2D → Tile Palette** and select **OSRDungeonPalette**. Choose **Floor** as the active target for **Flagstone** and **Walls** for **Masonry**. The Walls layer merges painted cells into composite collision and uses the resulting shape to block the lantern.
- Editable terrain artwork lives in `Assets/OSRPrototype/Tiles/OSRDungeonTileset.png`, a multiple-sprite texture with 16 × 16 pixel cells and 32 pixels per unit. Each row has four variants of one family. From the bottom the rows are floor, isolated wall, end, straight, corner, T-junction, and crossing. Preserve existing named slices when editing the sheet. The **Flagstone** and **Masonry** Tile assets hold the variant sprite references.
- **Masonry** connects to adjacent **Masonry** cells in the four cardinal directions and rotates the artwork to match. Painted scenes pick a stable variant for each cell. The [Dungeon Generation Preview](../../../Assets/Scenes/DungeonGenerationPreview.unity) paints the generated layout using its seed for visual choices. In the Game view, disable **Gizmos** to see the artwork without debug overlays.
- Leave openings in **Walls** for doors and passages. The prototype gates close a three-cell opening. Move or duplicate interactive objects separately from the painted layout. Add a duplicated scene to the build profile if you want to use its Restart button.
- Play Mode verification checked the registered palette, the empty grid prefab, automatic collision after painting and erasing a wall cell, lantern occlusion by painted walls, and passage through the opened gate and southern bypass.

See [Game Design](GAME_DESIGN.md), [Technical Design](TECHNICAL_DESIGN.md), [Roadmap](ROADMAP.md), and [Tasks](TASKS.md).
