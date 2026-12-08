# Element Profiles — Design

## Intent

Tuning numbers for game elements live today on scene components. A change made in the Gym is local to
that scene and is lost on **OSR → Rebuild Gym Stations** (the builder writes values from code). The
owner wants to tune each kind of element in one place and have it apply everywhere: the Gym,
`OSRPrototype`, and any future generated dungeon. As elements multiply, this must scale.

## Goals

- One ScriptableObject **profile** per element type holds its tuning numbers (and shared art/audio).
- Every instance of that element references a profile; editing the asset changes all instances.
- Edits made to a profile in Play Mode persist (ScriptableObject behaviour) — tune while playing in the Gym.
- Variants are just more assets of the same profile type (e.g. a second tripwire profile).
- Gym rebuild assigns profiles instead of writing numbers.

## Non-goals

- Doors and keys: already global through `Door.prefab` / `Key.prefab` and `LockProfile` assets. Untouched.
- Substances and locks: already ScriptableObjects. Untouched.
- Camera (`CameraFollow`), `WallVisibility`, `TrackField`, dungeon generation settings: not game elements
  the player meets; left on the scene.
- Per-instance overrides of profile numbers. A different number means a different profile asset.
- Turning trap stations into prefabs (possible later; profiles stay valid then).

## Anti-goals

- Changing game feel during the refactor: every profile starts with the values the scenes use today.
- Losing scene data: renamed/moved fields keep working or are migrated explicitly, never silently reset.

## Approaches considered

- **A — Prefab per element.** Global through prefab edits, per-instance overrides possible. Rejected:
  Play Mode edits are lost, accidental scene overrides hide "global" changes, and Gym stations are built
  from code with `AddComponent`, so this is a larger restructure.
- **B — ScriptableObject profile per element type (chosen by the owner).** Matches the existing
  `LockProfile` / `SubstanceDefinition` pattern; Play Mode edits persist; variants for free.
  Trade-off: more asset files, no per-instance tweaks.

## Design

Profiles (namespace `OsrDungeon`, `[CreateAssetMenu(menuName = "OSR/Profiles/…")]`), assets in
`Assets/OSRPrototype/Profiles/`, one `*_Default.asset` each:

| Profile | Used by | Moves into the profile |
|---|---|---|
| `TrapdoorProfile` | `Trapdoor` | draft radius, closed/open sprites |
| `TripwireProfile` | `Tripwire` | lane radius, visibility radius, fade distance, wire alpha, fire delay, step-over duration, click/whoosh clips |
| `PressurePlateProfile` | `PressurePlateTrap` | wedged/sprung colours, probe range |
| `RubbleClimbProfile` | `RubbleClimb` | handholds, earliest, latest, cue, range |
| `LanternProfile` | `ExpeditionLight` | burn duration |
| `DelverProfile` | `PrototypePlayer`, `DelverHands`, `DelverGait`, `DelverHold`, `DelverFall`, `DoorOperator`, `DelverAim`, `TrackMaker` | all their tuning numbers and colours, grouped with headers (Movement, Hands & Pole, Gait, Knockdown, Fall, Doors, Pointer, Tracks) |

Stays on the instance: scene references (colliders, renderers, transforms, holes, HUD, lantern, audio
source), geometry that depends on placement (tripwire `laneLength`, door width), private constants.

Each component gets one `[SerializeField] private XProfile profile;` and reads values through it. A
missing profile is reported once with `Debug.LogError` naming the GameObject, and the component disables
itself (no hidden fallback numbers).

`GymSceneMenu` loads the default profiles by path and assigns them; station-specific numbers it writes
today (e.g. Trapdoor `draftRadius = 2f`) become either the default or a second profile asset (e.g.
`Trapdoor_Gym.asset`) — builder's call, keeping current behaviour.

## Migration

A one-off editor step (menu or MCP-run script) reads the current serialized values from the open scenes
(Gym first, then `OSRPrototype`), writes them into the default profiles, assigns the profiles to every
instance in both scenes, and saves. Where the two scenes disagree, Gym values win and the differences are
reported to the owner. The old serialized fields are then removed from the components.

## Left to the builder

- Exact field split for `DelverProfile` per component; whether one asset is too big (split later if so).
- Whether migration is a kept menu item or a throwaway script.
- Update `CLAUDE.md` (Gym section: "new elements get a profile") and the Gym station rule.
