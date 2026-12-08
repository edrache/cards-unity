# Doors and Locks — Design

Status: owner answers incorporated, awaiting approval (2026-12-08). Precedes Roadmap Iteration 3 (Treasure and the Return), which will be played in `Assets/Scenes/MegadungeonPlay.unity`.

## Intent

The generated megadungeon currently has bare doorways. The owner wants real doors in it before treasure and the return trip are added: a door prefab with variants (open, closed, locked), where locked doors are opened through small lock-picking minigames.

Why locks exist: **a lock costs time, a key saves it.** World time keeps running during every interaction, so picking a lock burns light. A key opens a locked door quickly. Locks never block progress: every locked door can always be picked without a key. Breaking doors down is a later option.

Skill must transfer: **a lock type always behaves the same.** Its timing windows and tumbler count are fixed per type, never randomised per door. A player who learned the "iron" lock can open every iron lock in every dungeon with the same gesture. Variety comes from the number of lock types, and each type must be recognisable by sight before the attempt starts.

## Goals

- One base door prefab plus Prefab Variants built in the Editor: open, closed, locked (one variant per lock type).
- Two minigames:
  1. **Timing** — the existing gate gesture from `TimedDoor`/`DoorTimingDial` (start the attempt, confirm inside a window), with per-lock-type window positions and widths.
  2. **Tumblers** — the same gesture repeated N times in a row; each tumbler has its own fixed window (typically narrower towards the end). The player presses once to start; after a successful confirm the next tumbler's cue starts by itself (a click-click-click rhythm). A miss (early, late, or the cue running out) steps back by one tumbler and the attempt continues. Progress is stored on the door: walking out of range, losing window focus or stopping keeps the reached tumbler, and the next attempt resumes from it.
- Picking a lock needs no free hand for now: the delver always carries lockpicks (not shown, no item, no hand). Neither picking nor using a key touches `DelverHands`.
- Closed and locked doors block like walls: movement, lantern light (shadow casting) and the pole/aim line. The player cannot see past a door until it is open.
- Keys: a universal key item lying in rooms. Walking over it picks it up into a pocket counter (no hand is used). Using a key on a locked door consumes it and opens the door after a short fixed duration.
- Doors placed by `GeneratedDungeon` on the layout's door cells, chosen from a weighted list of prefabs, deterministic for a given dungeon seed.
- `PrototypePlayer` works with any number of doors (the nearest usable door in reach), not one serialized gate.
- The existing gate in `OSRPrototype.unity` is migrated to the new door so only one door system exists.

## Non-goals (this increment)

- The third minigame (rotating a pick to find a hidden sweet spot) — later.
- Breaking doors down — later.
- Lockpicks as an item that has to be held in a free hand (owner: add later; the free-hand rule was discussed and postponed).
- Specific keys matched to specific locks; key types; keys in hands.
- Closing or re-locking doors; doors that lock behind the player; secret doors.
- Doors or locks as data in the generation core (`OsrDungeon.Generation`); the generation spec defers locks, and the core stays geometry-only.
- Treasure, exit, food, encumbrance (next increment).

## Anti-goals

- Lock timing that varies per door instance or per seed (breaks skill transfer).
- Any locked door that cannot be opened without a key (softlock).
- A lock type the player cannot identify before trying it.
- Pausing world time during a minigame.

## Constraints from the existing project

- Gameplay scripts: namespace `OsrDungeon`, `sealed` MonoBehaviours, serialized references, no singletons. Time via `Time.timeAsDouble`.
- `TimedDoor` has serialized fields with `FormerlySerializedAs`; scene references to it exist in `OSRPrototype.unity` and `OSRPrototype 1.unity`, and `PrototypePlayer`/`PrototypeHud` reference it.
- Interaction currently: `PrototypePlayer.Update` handles the gate first; otherwise Interact goes to `DelverHands` (pole pickup / probe). Aiming uses `DelverAim.CanReach` and pointer overlap on the door collider; gamepad works without aim. `PrototypeHud` shows messages and the `DoorTimingDial` (a `MaskableGraphic` drawing one window and a moving needle).
- Generated layout: `DungeonLayout.Connections`; a `Door` connection has one `DoorCell` + `Direction`, a `Corridor` connection has doors at both ends (`DoorCell`, `EndDoorCell`, with directions). `GeneratedDungeon` paints at `tilesPerCell` (default 2), so a door cell becomes a `tilesPerCell`×`tilesPerCell` walkable block in the wall line between a room and the next room or corridor.
- Sprites are 32 px per unit, point filtered, simple pixel art in `Assets/OSRPrototype/`.

## Approaches considered

- **A. Base prefab + Prefab Variants + `LockProfile` ScriptableObjects (chosen).** Variants are visible and editable in the Editor; a new lock type is a new asset plus a new variant, no code. Several variants may share one profile, which guarantees identical behaviour.
- B. One prefab configured by the spawner at runtime. Fewer assets, but the variants the owner asked for would not exist in the Editor.
- C. Doors and locks as data in the generation core. Deterministic and testable outside Unity, but mixes dungeon contents into geometry against the generation spec. Determinism is achieved in A anyway by seeding door placement from the dungeon seed.

## Design

### Data

- `LockProfile` (ScriptableObject): display name, minigame kind (`Timing`, `Tumblers`), a list of tumbler windows (one entry for Timing; N entries for Tumblers), each `earliestConfirm`/`latestConfirm`/`cueDuration` in seconds, key-open duration, and the colour/sprite used to identify the type on the door and in the HUD.
- The minigame logic is plain C# (no Unity scene dependencies) driven by elapsed time: start, confirm → Early / Success / Late, tumbler progress and step-back rule. This is unit-testable in EditMode.

### Door prefab

- `Door` MonoBehaviour: state (`Open`, `Closed`, `Locked`), optional `LockProfile`, closed and open visuals, a blocking collider while not open. Opening an unlocked closed door is one interaction with a short fixed duration (proposal: 0.5 s) that costs world time.
- Door width along the wall is a prefab setting: generated doors use `tilesPerCell` (2) tiles; the prototype gate uses 3.
- Blocking: while not open the door's collider is on the same blocking setup as walls for movement and `DelverAim` reach/pole checks, and it has a 2D shadow caster so the lantern does not light the far side.
- Orientation: the spawner rotates or picks visuals for horizontal vs vertical walls from the connection direction; the door fills the doorway (`tilesPerCell` tiles wide).
- Lock type is shown on the closed door (lock plate tinted/shaped by the profile).
- Variants (owner builds in the Editor; the plan will give exact steps): `Door_Open`, `Door_Closed`, `Door_Locked_<Type>` for each starting lock type. Starting set (proposal): one Timing lock, one easy Tumbler lock (3 tumblers), one hard Tumbler lock (4 tumblers, narrower windo playtest asks for it.
- `PrototypePlayer` finds the nearest door in reach (aimed at with the mouse, or nearest in range with a gamepad) instead of one serialized `TimedDoor`. Prompt, attempt, cancel-on-leaving-range and focus-loss rules stay as they are today.
- On a locked door with a key in the pocket: the prompt offers the key; using it consumes one key and opens the door after the profile's key-open duration. Interact on a locked door uses a key when the pocket has one, unless a pick attempt on that door has already made progress (then Interact continues picking). Choosing to pick while holding keys is not offered in this increment (plan decision).
- HUD: the dial shows the current tumbler's window plus a tumbler progress row (e.g. pips), and the lock type name; messages for early/late/step back/open. Key count shown on the HUD.

### Placement

- `GeneratedDungeon` gets a weighted list of door prefabs (including an "empty doorway" entry) and a key prefab with a count/density. Every door cell of every connection rolls one entry using a random seeded from the dungeon seed. Keys are placed on room floor cells away from the entrance. Same seed → same doors and keys.

### Migration

- `TimedDoor` is replaced by `Door` + a Timing `LockProfile` matching today's values (0.8 s / 1.2 s / 1.6 s). Scene wiring in `OSRPrototype.unity` is updated (by Unity MCP or exact manual steps), with a 3-tile-wide door. `PrototypeHud` drops its direct `TimedDoor` reference. `Assets/Scenes/OSRPrototype 1.unity` (an unused duplicate) is deleted — owner approved.

## Testing

- EditMode tests for the minigame logic (window boundaries, tumbler step-back, completion) and for deterministic door/key selection given a seed.
- Play test in `MegadungeonPlay`: doors appear on doorways and block until opened, each lock type is recognisable, keys are picked up and consumed, light keeps draining while picking.

## Left to the builder

- Exact class names, file layout, how the HUD draws tumbler pips, input binding for "pick instead of key", door sprites (simple pixel art in the existing style), starting weights and key density — chosen in the plan and listed for the owner to tweak.
