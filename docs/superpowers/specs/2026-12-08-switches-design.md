# Switches: Trigger Plates, Levers, Teleport and Station Reset — Design

Status: approved by the owner (2026-12-08). Values below are playtest hypotheses.

## Intent

The dungeon needs things that make something happen somewhere else: a plate you step on, a lever you pull. Later they
open doors and portcullises and arm or disarm traps. The first users are in the Gym:

- **Teleport plates** at the start, one per station, each sending the delver to that station, where a return plate
  sends them back. Testing a station should not start with a long walk.
- **Reset levers** at every trap station, so a trap (and the oil and its burning) can be tried again without
  restarting Play.

The teleport has a quick, good-looking vanish/appear animation on the delver.

## Goals

- One general link from a source (plate, lever) to any number of targets, wired by dragging objects onto a list in the
  Inspector. Wiring must survive renames and be visible in the scene.
- A trigger plate: pressed while the delver stands on it, released when they leave.
- A lever: interacted with like other things in the world, flips between two positions, keeps its state.
- Teleport: delver vanishes and appears elsewhere in well under a second, with an animation and a sound.
- Each trap station can be reset to how it was at the start of Play: pressure plate, trapdoor A, trapdoor B, tripwire,
  fire (fire, scorch, oil pools, the seeded fuse, oil prints).

## Non-goals

- Doors, portcullises, traps as switch targets (next steps; the interface is designed for them).
- Furniture or creatures pressing plates (plates react to the delver only for now; enemies do not exist yet).
- Resetting in the real game: reset is a Gym tool. Teleport is a Gym tool for now too.
- Resetting the doors station, tracks of other substances, the zoo, the light budget.

## Anti-goals

- A global event bus or string-named method calls (chosen against: hard to trace, breaks silently on rename).
- A reset that leaves half-state behind (fuel without flames shown, burnt patch still invisible, pole stuck in a hinge
  of a trapdoor that is closed again).

## Approaches

- **A. `UnityEvent` on the sources.** Familiar, no code per target. Rejected: binds methods by name (silent break on
  rename), hard to see what drives what.
- **B. A switch interface on the targets (chosen by the owner).** Sources hold a list of targets; every target
  implements one method that receives the new on/off state and decides what it means.
- **C. Channel assets (event bus).** Rejected: a global bus the project avoids; wiring invisible in the scene.

## Design

### The link

- `ISwitchTarget` with one method, `Switch(SwitchSignal signal)`. `SwitchSignal` carries `On` (bool) and `Activator`
  (the delver's `GameObject` that pressed/pulled, or null).
- Sources serialize `MonoBehaviour[] targets` (Unity cannot serialize interface fields). In `OnValidate` and `Awake`
  any entry that does not implement `ISwitchTarget` logs an error naming the object; it is skipped at runtime.
- Targets that are not `isActiveAndEnabled` are skipped (project rule).

### Trigger plate (`TriggerPlate`)

- Trigger collider on the plate. Counts delver bodies on it (a body with several colliders counts once).
- First body enters → sprite to pressed, click sound, sends `On` with that delver as activator.
  Last body leaves → sprite to released, sends `Off`.
- A plate has an `enabled` state only; no cooldown. Arrival points are never on a plate, so a teleport does not
  bounce the delver back.
- Profile `TriggerPlateProfile`: released/pressed sprites, press/release sounds, mixer group.

### Lever (`Lever`)

- Has a state (off/on) and an initial state. Interact within reach flips it: the delver is held for a short pull
  (`DelverHold`, so pulling costs world time), then the lever sprite flips, a clunk sound plays and it sends its new
  state with the delver as activator.
- Interaction goes through `PrototypePlayer` the way tripwires do: a serialized `Lever[] levers` list; the nearest lever
  in reach (and under the pointer when the mouse is used) takes the Interact press before doors and the pole. The HUD
  shows a prompt built from the Interact binding.
- Profile `LeverProfile`: off/on sprites, reach, pull duration, pull sounds, mixer group.

### Teleport

- `Teleporter : ISwitchTarget` with a `destination` transform. On `On` with an activator that has `DelverTeleport`,
  it asks that component to teleport to the destination. `Off` is ignored.
- `DelverTeleport` on the delver (like `DelverFall`): busy while it runs, which holds input (`PrototypePlayer.IsHeld`
  includes it), and refuses to start while falling, held, or already teleporting.
- Animation, total ~0.35 s:
  - **vanish (~0.15 s):** the delver's body squashes to a thin vertical streak and brightens to white, a small burst
    of sparks and a short flash of light at the spot.
  - **move:** body and rigidbody set to the destination; the camera follow snaps (no long pan).
  - **appear (~0.15 s):** the reverse, with sparks and flash at the arrival point.
  - A short whoosh sound.
- Held items come along because they are parented to the hands. A lantern lying on the floor stays where it is.
- Timings and look live in `DelverProfile` (teleport section); sounds there too, on the Delver mixer group.

### Station reset

- `StationReset : ISwitchTarget` reacts to any change (on or off) by calling `ResetToStart()` on its list of
  `IResettable` components (also serialized as `MonoBehaviour[]` with validation) and returning the delver's tools
  that lie inside its `area` (a box) to the delver's hands.
- `IResettable` is implemented by:
  - `PressurePlateTrap`: armed, plate colour, barrier hidden.
  - `Trapdoor` (rules `TrapdoorLid.Reset`): closed, sprite closed; a pole jammed in its hinge is released.
  - `Tripwire` (rules `TripwireRules.Reset`): armed, wire intact, bolts hidden and back in their holes, no pending fire.
  - `FireField`: all fire out, scorch removed, flame/light pools returned, crackle stopped; burnt oil patches restored
    (`SubstancePatch.Restore`) and their fuel added again; all oil prints removed from the `TrackField` (with their
    fuel); `OilTrailSeed` lays the fuse again. The delver's burning is put out and oil on their feet cleared.
- "Tools return to the hands": the pole lying or jammed inside the area goes back to the right hand; the lantern lying
  inside the area (including in a pit below the station) goes back to the left hand. Its light is not refilled (the
  light budget is out of scope; the Gym uses `Lantern_Long`), so a burnt-out lantern stays dark. Each reset logs
  nothing and plays the lever sound only.
- *(builder's call)* The return plates also recall both tools from anywhere: arriving back at the start the delver
  always holds the pole and the lantern, so a tool left at another station never forces a walk.

### Gym layout

- A small hub at the west end of the start aisle with one teleport plate per station, each with a label:
  Doors, Pressure plate, Trapdoor A, Trapdoor B, Tripwire, Tracks, Zoo, Fire. The delver's start and the return
  arrival point are next to the plates, not on one.
- Every station gets a return plate (labelled "BACK TO START") and an arrival point near its label, off the plate.
  Pits get a return plate too.
- Every trap station (pressure plate, trapdoor A, trapdoor B, tripwire, fire) gets a reset lever on the aisle side,
  outside the line of fire and off the trap, labelled "RESET".
- All of it built by `GymSceneMenu` (`BuildHub`, plus plates/levers added in each `Build…Station`); new profiles in
  `RequiredProfiles`: `TriggerPlate_Default`, `Lever_Default`.

### Audio

- New mixer group **Mechanisms** under SFX for plates and levers; teleport on **Delver**. Added through
  **OSR → Build Audio Mixer**.
- Sounds: plate click (press/release), lever clunk, teleport whoosh, 2 variants each. Generated with ElevenLabs
  (the owner chose it; under 1 USD for the six clips) into `Assets/OSRPrototype/Audio/`.

### Art

- Trigger plate (released/pressed) and lever (off/on) as small pixel-art PNGs in `Assets/OSRPrototype/Switches/`,
  32 px per unit, point filtering, drawn to match the existing prototype art. Spark sprite for the teleport.

### Tests (EditMode)

- `TrapdoorLid.Reset`, `TripwireRules.Reset`, `FireGrid` clear: return to the start state.
- Plate occupancy (pure helper): several colliders of one body count once; on/off edges only on first/last.

## Left to the builder

- Exact hub coordinates and arrival points in tiles, as long as the layout rules above hold.
- Spark/flash implementation (pooled sprites and one `Light2D` are enough).
- Names of internal helpers.
