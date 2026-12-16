# First treasure run

Proposed on 2026-12-14 against game/OSR at 04444dd. This breaks [roadmap iteration 3](ROADMAP.md) into playable steps. Only the goals in [Game Design](GAME_DESIGN.md) are confirmed. The layout, pickup behavior and tuning below are experiments.

**First question.** After finding treasure, does the player recognize the way out and deliberately choose a route back while the lantern burns down?

## Starting point

The [implementation log](IMPLEMENTATION_PLAN.md#iteration-2-playtest-setup) records earlier scripted checks for the gate, plate, pole and southern bypass. The current scene still contains the plate and grate. Recheck the route before placing anything. No fresh Play Mode run or uncoached player result is claimed here.

The project uses Unity 6000.3.10f1, URP 17.3.0, Input System 1.18.0 and Test Framework 1.6.0. OSRPrototype is first in build settings. Gym isolates mechanics and MegadungeonPlay generates a layout. Keep the route fixed for comparable runs. No treasure extraction, burden or food system was found in Assets/Scripts.

## 3A — Bring one treasure home

- [ ] In OSRPrototype, time a round trip to the far alcove via the direct passage and another via the southern bypass after dropping the grate. Check collision, lantern visibility, pole use and Restart. Record fuel remaining. If one route is broken, restore it before expanding the scene.
- [ ] Mark the entrance as the exit, visible from spawn. Place one distinctive treasure in the far alcove. Give the player one objective, “Bring the treasure back to the entrance.” Keep both hands available for their existing tools.
- [ ] Add a scene-independent rule in Assets/Scripts/Rules with three states (in room, carried, extracted). Automatic pickup changes state once. Entering the exit empty leaves the run active. Returning with treasure completes it once. Restart restores the initial state.
- [ ] Wire pickup and exit triggers to the delver body only. Check the collision matrix and multiple colliders. Use a separate status label near ExpeditionHud so tool hints and door prompts remain visible. Show the result and reuse PrototypeHud.Restart. Keep ExpeditionLight draining throughout exploration. Darkness alone does not end a run.
- [ ] Add a compact pickup and exit station through GymSceneMenu. Keep the full route in OSRPrototype. Avoid changes to the generator.
- [ ] Cover empty exit, repeated pickup, repeated exit and fresh state in EditMode. In Play Mode complete both routes, pass the pole over the treasure, restart before and after pickup and after success. Verify one treasure, no stale result, fresh fuel and an armed plate on restart.

**Playtest.** Give only the objective. Watch whether the player spots the plate, recognizes pickup, turns back, checks fuel and finds the exit. Ask what influenced the return route. If the grate already decided the route on the way in, record that separately. Test a fork beyond the treasure or an optional shortcut if there is no real return choice.

**Done when** both routes support extraction, the empty exit cannot win, restart is repeatable and an uncoached player can explain the objective and outcome. Fix navigation or feedback problems before adding resource pressure.

## Remaining iteration 3 experiments

Run each on the same route. Change one variable at a time and record the result before continuing.

| Step | Smallest change | Evidence to proceed |
| --- | --- | --- |
| 3B — Burden | Keep the first treasure light. Add optional heavy loot, a load indicator and a discard choice on overload. Trial a slower loaded return. Keep time running and allow recovery of dropped loot. | Observe whether the player can predict the cost, discard either item and still extract the other. Verify pickup and drop cannot duplicate loot and dropping restores speed. |
| 3C — Food | Add automatic elapsed-time depletion and a visible bar. Test waiting, opening a door and choosing what to drop. Leave starvation consequences open. | Compare with 3B. Record whether food changes a decision independently of light. If the bars convey the same pressure, revisit their roles before tuning penalties. |
| 3D — Review | Repeat with a fresh player. Compare route, time, remaining supplies and extracted loot. | Decide with the owner whether to refine the route or move to iteration 4. Record unresolved tuning and loss rules. |

## Run log

Copy one row per attempt. Separate observed behavior from suggested changes.

| Build / scene | Starting fuel, food, load | Outbound / return route | Plate and tool use | Time and supplies at exit | Loot kept / discarded | Confusion or reproducible issue | Next change |
| --- | --- | --- | --- | --- | --- | --- | --- |
| | | | | | | | |

## After the first expedition

Follow the roadmap with interruptible rest, then one avoidable encounter and escape. Define the scope of total loss before adding death. For a later generator trial, start with a fixed seed and verify a reachable treasure and a viable return path. Leave progression, persistence, hirelings and procedural trap placement for separate decisions.
