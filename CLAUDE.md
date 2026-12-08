# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Language

All code, documentation, comments, and commit messages must be written in **English**.
Conversation with the user is conducted in **Polish**.

## Project Overview

Unity 6 (6000.3.10f1) project, URP 17.3.0 (PC and Mobile URP assets in `Assets/Settings/`; the 2D prototype uses `Assets/Settings/OSR2DRenderer.asset`).

The repository was created as a card-game scaffold ("cards-unity"), but the active work on branch `game/OSR` is **OSR Dungeon**: a top-down 2D real-time dungeon RPG where players survive by reading the environment, using tools and managing light/supplies. Combat is a last resort.

Design documents (read before planning features):

- `docs/OSR Dungeon Handoff/` — game design, technical design, roadmap, tasks. Its `AGENTS.md` lists the working rules: continuous real time (waiting and interacting cost world time), one small playable increment at a time, hypotheses become confirmed design only after the owner decides.
- `docs/TRAPS.md` — trap catalogue: shared clue rules and ten proposed traps, with which are built.
- `docs/DUNGEON_GENERATION.md` — semantic procedural dungeon generation spec (graph-first, tile-based room growth, iterations 1–4). Implement only the iteration that was approved.

## Current Prototype

Entry scene: `Assets/Scenes/OSRPrototype.unity` (first in build settings). It is a hand-authored room built from individual `SpriteRenderer` + `BoxCollider2D` GameObjects under a `Dungeon` root — no Tilemap is used yet. Sprites live in `Assets/OSRPrototype/` (32 pixels per unit, point filtering).

All gameplay scripts are in namespace `OsrDungeon`, are `sealed` MonoBehaviours, and are wired through serialized scene references (no singletons, no service locator):

- `Controllers/PrototypePlayer` — Rigidbody2D movement (`linearVelocity` in `FixedUpdate`) and the timed-gate interaction loop; forwards Interact to `DelverHands` when not at the gate.
- `Controllers/DelverHands` — two-hand state (lantern in left hand, ten-foot pole in right), dropping/picking the lantern, probing the pressure plate via `Physics2D.Linecast`; drives `ExpeditionHud` hints.
- `Runtime/TimedDoor`, `Runtime/PressurePlateTrap` — world objects with small explicit state (`TimingResult`, `TrapState`) that toggle GameObjects.
- `Runtime/ExpeditionLight` — URP `Light2D` that burns down over real time and drives the light bar.
- Substance tracks — `Runtime/SubstancePatch` (trigger patch referencing a `SubstanceDefinition` asset in `Assets/OSRPrototype/Substances/`) soaks the feet of any `Controllers/TrackMaker`, which leaves one print per stride facing its `facing` transform (the aim rig), not the direction of travel. `Runtime/TrackField` owns the scene's print records and draws them as pooled lit sprites (visible only in light). The rules are pure: `Rules/FootLoad` (load wears off by steps and by time) and `Rules/TrackLog` (fading, expiry, cap, `Near` query for future AI). Spec: `docs/superpowers/specs/2026-12-08-substance-tracks-design.md`.
- Fire — pure rules `Rules/FireGrid` (fuel per 0.5-unit cell, 8-neighbour spread after a delay, event-ordered so results do not depend on frame rate) and `Rules/BurnState` (a burning creature's meter: slow drain standing, faster per unit moved). `Runtime/FireField` (one per scene) owns the grid: oil `SubstancePatch`es and oil prints (via `TrackField.fire`) add fuel, prints that fade take it back, burnt cells leave scorch, remove their oil prints and burn patches out; flames are unlit sprites with a pooled `Light2D` per 2×2 block and a crackle loop. In a cell's last `dyingSeconds` of fuel (at most the second half of its burn) its flame, light and share of the crackle shrink (`FireGrid.FlameStrengthAt`), and where the last flame dies a burnout sound plays. Every fire light (`FireField.ApplyFireLight`, tuned in `FireProfile`) is brighter and wider than the lantern. `Controllers/DelverBurning` catches fire on a burning cell, carries its own fire light, never takes control away, burns off oil on the feet and raises `BurnTicked` (the future HP hook). The lantern lights oil: thrown with `Player/Throw` (RMB; while the lantern is held RMB never probes, `F` does) or set down on it, and a lantern on the floor lights oil that reaches it. Tuning in `FireProfile` (`Fire_Default`) and the throw in `DelverProfile`. Spec: `docs/superpowers/specs/2026-12-08-fire-spread-design.md`.
- Switches — a source sends `SwitchSignal(on, activator)` to its `MonoBehaviour[] targets` that implement `ISwitchTarget` (`Runtime/Switches/`; `SwitchTargets` reports and skips entries that do not). `TriggerPlate` is pressed while a delver stands on it (`Rules/PlateOccupancy` counts a body once) and sends on/off; `Lever` is pulled with Interact (`PrototypePlayer.levers`, nearest in reach, before doors and the pole), holds the delver for the pull and sends its new state. Targets: `Teleporter` (on → `Controllers/DelverTeleport`: the body squashes into a streak with sparks and a flash, jumps, the camera snaps, grows back; optional tool recall) and `StationReset` (gives back the pole/lantern lying in its area, then calls `IResettable.ResetToStart()` on its elements: `PressurePlateTrap`, `Trapdoor`, `Tripwire`, `FireField` — all fire, scorch, oil prints, pools back —, `OilTrailSeed`, `DelverBurning`). Tuning in `TriggerPlateProfile`, `LeverProfile` and the Teleport section of `DelverProfile`; sounds on the Mechanisms mixer group. Spec: `docs/superpowers/specs/2026-12-08-switches-design.md`.
- Profiles — tuning numbers (and shared art/sounds) live in ScriptableObject profiles in `Runtime/Profiles/`, one asset per variant in `Assets/OSRPrototype/Profiles/`: `TrapdoorProfile`, `TripwireProfile`, `PressurePlateProfile`, `RubbleClimbProfile`, `LanternProfile` (`Lantern_Default` 60 s, `Lantern_Long` 600 s for Gym and MegadungeonPlay) and `DelverProfile` (shared by all delver components: movement, hands, gait, knockdown, fall, doors, pointer, tracks). Components keep only scene references and placement-dependent geometry plus one `profile` field; editing an asset changes every instance, also during Play. A component without a profile logs one error and disables itself; callers skip elements that are not `isActiveAndEnabled`. Values cached in `Awake` (tripwire fire delay, climb timing) apply from the next Play. Doors, locks and substances are global already (prefabs, `LockProfile`, `SubstanceDefinition`). Spec: `docs/superpowers/specs/2026-12-08-element-profiles-design.md`.
- Sounds — clips are `AudioClip[]` variant lists in the profiles (and `LockProfile`), generated with ElevenLabs into `Assets/OSRPrototype/Audio/`; `Runtime/SoundEffects.PlayRandom` picks one and plays it on the owner's `AudioSource` for that mixer group, adding a 2D one when missing, so no scene wiring is needed. Every sound routes through `Assets/OSRPrototype/Audio/OSRMixer.mixer` (Master → Ambience, SFX → Delver → Footsteps, Traps, Doors): each profile holds its `AudioMixerGroup`, and **OSR → Build Audio Mixer** (`Editor/AudioMixerMenu`) creates missing groups and assigns them to the profiles. A new sound gets a group in the same change.
- Ambience — `Runtime/DungeonAmbience` on the `Dungeon Camera` plays the seamless loops of `Ambience_Default` (`AmbienceProfile`) back to back with `PlayScheduled`, a random loop per pass; the Gym and Megadungeon builders add it. Loops are WAV (MP3 adds a gap at the seam).
- `UI/*` — legacy UGUI (`UnityEngine.UI.Text`); `DoorTimingDial` is a custom `MaskableGraphic` that builds its own mesh.

Input: the new Input System via `Assets/InputSystem_Actions.inputactions` (`Player/Move`, `Player/Interact`, `Player/Lantern`, `Player/Probe`, `Player/Throw`). Scripts `Clone()` the actions they read and own their Enable/Disable/Dispose lifecycle; prompts are built from `GetBindingDisplayString`. Rewired is installed but not used by gameplay code.

Time: gameplay uses `Time.timeAsDouble`; there is no pause or custom world clock yet.

## Gym (test scene)

`Assets/Scenes/Gym.unity` is a large test hall with one station per game element (start with lantern and pole, doors and locks with keys, pressure plate, trapdoors A/B with pits and rubble climbs, tripwire, substance tracks with one patch per substance, the furniture zoo, a fire bay with oil pools, a seeded fuse and a wall stub). It is built by `Editor/GymSceneMenu`: **OSR → Open Gym** creates it from a copy of `OSRPrototype` the first time; **OSR → Rebuild Gym Stations** rebuilds the tiles, everything under the `Gym` root and the scene wiring from code. Layout coordinates there are tilemap tiles (0.5 world units).

West of the start is a teleport hub (one plate per station); every station and both pits have a BACK plate (it also returns the pole and the lantern), and every trap station has a RESET lever (`BuildSwitches`).

**Every new game element gets a station in the Gym** in the same change that adds it: add a `Build…Station` method to `GymSceneMenu`, wire its references there, and rebuild. Its tuning numbers go into a profile asset in `Assets/OSRPrototype/Profiles/` (add the name to `RequiredProfiles`), which the station assigns — never write numbers from the builder. Do not hand-edit objects under `Gym` (a rebuild discards them).

## Dungeon Generation

`Assets/Scripts/Generation/` (asmdef `OsrDungeon.Generation`, `noEngineReferences: true`) is pure C# — no UnityEngine types, own `GridPoint` and `SeededRandom` (SplitMix64) so the same seed + settings + generator `Version` give identical layouts. Bump `DungeonGenerator.Version` / `MegaDungeonGenerator.Version` when a change alters output for existing seeds.

- Grid convention: one cell = one tile; walls are derived (every empty cell 8-adjacent to floor), so room interiors must stay at Chebyshev distance ≥ 2 and shared walls are exactly one cell thick. Doors only on a straight wall segment (`DoorSocket.FindSockets`).
- `DungeonGenerator` — one sector: rooms from `LayoutRequest` (graph of required direct doors) placed by room growth with forward checking, backjumping, a trial budget and deterministic restarts.
- `MegaDungeonGenerator` — sectors of 8–14 rooms, each generated by `DungeonGenerator` in a working area, then packed as rigid groups (BFS from the entrance sector) with a minimum gap of `SectorSpacing` (1 = sectors share a one-cell wall; 3+ leaves room for corridors). Links prefer a door in a shared wall, otherwise an A* corridor (`CorridorRouter`). Corridors never touch other rooms or corridors (no junctions yet); routing retries with a reordered link list, packing retries with a new variation.
- `LayoutValidator` re-derives hard constraints from the finished `DungeonLayout`; generators report failure explicitly instead of returning invalid layouts.
- Debug view: `Runtime/DungeonLayoutPreview` (gizmos + optional tile art via `DungeonLayoutTiles`), scene created by menu **OSR → Open Dungeon Generation Preview** (`Editor/DungeonPreviewSceneMenu`).

The generation code and its tests also run outside Unity: a throwaway SDK-style test project that `<Compile Include>`s `Assets/Scripts/Generation/*.cs` and `Assets/Scripts/Tests/EditMode/*.cs` with NUnit, run via `dotnet test` (LangVersion 9). Use this for fast iteration and benchmarks while the Editor is busy.

## Assemblies and Tests

- `OsrDungeon.Generation` — pure generation core (see above).
- `OsrDungeon.Generation.Tests` — EditMode tests in `Assets/Scripts/Tests/EditMode/`.
- Everything else under `Assets/Scripts/` compiles into `Assembly-CSharp` (no runtime asmdef yet); `Assets/Scripts/Editor/` into `Assembly-CSharp-Editor`.

The Editor only recompiles while its window is focused; Unity MCP calls hang while it is in the background.

## Verification Commands

Run from the repository root. Batchmode fails if the project is already open in the Editor — close it first or use the Unity MCP / Test Runner window instead.

EditMode tests:

```bash
/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults TestResults/EditMode.xml -logFile -
```

Single test or fixture: append `-testFilter "Namespace.FixtureName.TestName"` (regex accepted).

PlayMode tests:

```bash
/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults TestResults/PlayMode.xml -logFile -
```

Do not combine `-runTests` with `-quit` (it makes the runner exit before tests run).

## Key Third-Party Assets

DOTween (`Assets/Plugins/`), Rewired, Feel/MMFeedbacks, Quibli (toon shaders), TrueShadow, Cinemachine, Timeline, Post Processing, Unity MCP (`com.coplaydev.unity-mcp`). Do not modify vendor folders.

## Workflow

- Keep runtime data and generation/resolver logic free of Unity scene dependencies unless a `MonoBehaviour` is genuinely required.
- Preserve existing asset references and serialized field names (use `FormerlySerializedAs` when renaming, as `TimedDoor` does).
- Do not rewrite or regenerate `.meta` files unless the asset operation requires it.
- The user builds prefabs/scenes/ScriptableObjects in the Editor; when a feature needs scene wiring, describe the exact steps or do it through the Unity MCP.
