# Element Profiles Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Move element tuning numbers from scene components into shared ScriptableObject profiles so one edit applies in every scene.

**Architecture:** Six profile ScriptableObjects (one per element type) in `Assets/Scripts/Runtime/Profiles/`, assets in `Assets/OSRPrototype/Profiles/`. Components keep scene references and read numbers through one `profile` field. Migration happens in three steps so no scene value is lost: add profile fields next to the old ones → copy current scene values into assets and assign them → delete the old fields.

**Tech Stack:** Unity 6000.3.10f1, C# (`Assembly-CSharp` / `Assembly-CSharp-Editor`), Unity MCP for running editor code and Play Mode checks.

**Spec:** `docs/superpowers/specs/2026-12-08-element-profiles-design.md`

## Global Constraints

- Namespace `OsrDungeon`; profiles are `sealed class XProfile : ScriptableObject` with `[CreateAssetMenu(menuName = "OSR/Profiles/<Name>")]`, private `[SerializeField]` fields keeping the **same names, attributes, tooltips and defaults** as the component fields they replace, exposed through read-only properties (PascalCase of the field name).
- Code, comments, commit messages in English.
- Game feel must not change: profile values come from the scenes as they are now, not from code defaults.
- Do not edit vendor folders or regenerate unrelated `.meta` files.
- A component with no profile: `Debug.LogError($"{name}: missing {nameof(XProfile)}", this); enabled = false;` in `Awake`, before anything else. No fallback numbers.
- Unity MCP calls hang while the Editor is in the background — ask the owner to focus Unity when a call stalls.

## Review Focus

- Scene values that differ from code defaults (e.g. Gym lantern `burnDuration = 600`, Gym trapdoor `draftRadius = 2`) — must survive into the assets; Task 2 reports them.
- Gym and `OSRPrototype` / `MegadungeonPlay` disagreeing on a Delver number — Gym wins, difference listed to the owner (Task 2).
- **OSR → Rebuild Gym Stations** after the change — must assign profiles, not leave stations empty (Task 4 rebuilds and checks).
- Values cached in `Awake` (e.g. `new TripwireRules(fireDelay)`, `LockAttempt` in `RubbleClimb`) — Play Mode edits to a profile apply from the next Play; acceptable, note it in the final report.
- A profile asset deleted or unassigned — component logs one clear error and disables, game does not throw every frame (Task 3).

---

## File Structure

Create, in `Assets/Scripts/Runtime/Profiles/`:

| File | Fields (moved verbatim from) |
|---|---|
| `TrapdoorProfile.cs` | `draftRadius`, `closedSprite`, `openSprite` (`Trapdoor`) |
| `TripwireProfile.cs` | `laneRadius`, `visibilityRadius`, `fadeDistance`, `wireAlpha`, `fireDelay`, `stepOverDuration`, `click`, `whoosh` (`Tripwire`) |
| `PressurePlateProfile.cs` | `wedgedColor`, `sprungColor`, `probeRange` (`PressurePlateTrap`) |
| `RubbleClimbProfile.cs` | `handholds`, `earliest`, `latest`, `cue`, `range` (`RubbleClimb`) |
| `LanternProfile.cs` | `burnDuration` (`ExpeditionLight`) |
| `DelverProfile.cs` | `[Header("Movement")] moveSpeed` (`PrototypePlayer`); `[Header("Hands & Pole")] pickupRange, poleRange` (`DelverHands`); `[Header("Gait")]` all 17 tuning fields of `DelverGait`; `[Header("Knockdown")] knockdownDuration, downTint, hitFlash` (`DelverHold`); `[Header("Fall")] fadeDuration` (`DelverFall`); `[Header("Doors")] barHoldDuration, tapDuration, searchRadius` (`DoorOperator`); `[Header("Pointer")] pointerRange, pointerSensitivity` (`DelverAim`); `[Header("Tracks")] foot, strideLength, sideOffset, angleJitter, positionJitter` (`TrackMaker`) |

Name clash: `DelverFall.fadeDuration` vs `Tripwire.fadeDistance` live in different profiles — no clash. Inside `DelverProfile` all names are unique; keep them.

Create assets in `Assets/OSRPrototype/Profiles/`: `Trapdoor_Default`, `Tripwire_Default`, `PressurePlate_Default`, `RubbleClimb_Default`, `Lantern_Default`, `Lantern_Gym`, `Delver_Default`.

Modify: the 13 components listed above, `Assets/Scripts/Editor/GymSceneMenu.cs`, scenes `Gym`, `OSRPrototype`, `MegadungeonPlay`, `CLAUDE.md`.

Temporary: `Assets/Scripts/Editor/ProfileMigration.cs` (deleted in Task 5).

No automated tests: profiles are data and the components live in `Assembly-CSharp`, which test asmdefs cannot reference. Each task is verified by a clean compile (Unity console, no errors) and, from Task 3 on, by Play Mode checks through Unity MCP.

---

### Task 1: Profile classes and profile fields (old fields kept)

**Files:**
- Create: the six `Assets/Scripts/Runtime/Profiles/*.cs` above
- Modify: the 13 components — add only `[SerializeField] private XProfile profile;` (first serialized field after scene references); change nothing else

**Interfaces:**
- Produces: `TrapdoorProfile`, `TripwireProfile`, `PressurePlateProfile`, `RubbleClimbProfile`, `LanternProfile`, `DelverProfile` with properties named after their fields (e.g. `DelverProfile.MoveSpeed`, `TripwireProfile.FireDelay`, `TrapdoorProfile.ClosedSprite`). Each component has a private field `profile`.

- [ ] **Step 1:** Write the six profile classes per Global Constraints and the File Structure table.
- [ ] **Step 2:** Add the `profile` field to each component.
- [ ] **Step 3:** Focus Unity, wait for compile; `Unity_GetConsoleLogs` shows no compile errors.
- [ ] **Step 4:** Commit: `git add Assets/Scripts && git commit -m "Add element profile ScriptableObjects"`

### Task 2: Migrate scene values into profile assets

**Files:**
- Create: `Assets/Scripts/Editor/ProfileMigration.cs` — menu **OSR → Migrate Element Profiles**
- Create: the seven assets in `Assets/OSRPrototype/Profiles/`
- Modify: scenes `Gym.unity`, `OSRPrototype.unity`, `MegadungeonPlay.unity`

**Interfaces:**
- Consumes: Task 1 profile types and `profile` fields.

- [ ] **Step 1: Write the migration.** For scenes in order Gym, OSRPrototype, MegadungeonPlay: open the scene, find every instance of the 13 components (`Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)`), read each tuning field with `SerializedObject.FindProperty(name)` and copy it into the matching asset with `SerializedObject.CopyFromSerializedProperty` on the asset's `SerializedObject`. The first scene to supply a field sets it; a later instance with a different value is added to a report line `"<scene>/<object>.<field>: <value> (asset keeps <value>)"`. Exception: `ExpeditionLight` in Gym writes into `Lantern_Gym`, in the other scenes into `Lantern_Default`. Then assign the asset to each instance's `profile` field, mark the scene dirty, save it. Create missing assets with `AssetDatabase.CreateAsset`; `AssetDatabase.SaveAssets()` at the end. Print the report with `Debug.Log`. No reflection — `SerializedObject` only.
- [ ] **Step 2: Run it** via Unity MCP (`Unity_RunCommand` calling `ProfileMigration.Run()`), with all three scenes closed/saved first.
- [ ] **Step 3: Verify.** Check: `Lantern_Gym.burnDuration == 600`, `Lantern_Default.burnDuration == 60` (or whatever OSRPrototype holds), `Trapdoor_Default.draftRadius == 2`, `Tripwire_Default.click` not null, every instance in the three scenes has a non-null `profile` (query via `Unity_RunCommand`). Save the report text for the owner.
- [ ] **Step 4:** Commit assets, metas and the three scenes: `git commit -m "Migrate element tuning values into profile assets"`.

### Task 3: Components read from profiles; old fields removed

**Files:**
- Modify: the 13 components.

**Interfaces:**
- Consumes: Task 1 profile properties.
- Public API unchanged: `Trapdoor.DraftRadius`, `PressurePlateTrap.ProbeRange`, `DelverAim.PointerRange`, etc. now return the profile value.

- [ ] **Step 1:** In each component delete the moved fields and replace every use with `profile.<Property>`. Add the missing-profile guard (Global Constraints) at the top of `Awake`; components without `Awake` get one. Keep `PointerRange => Mathf.Max(profile.PointerRange, requestedRange)` semantics.
- [ ] **Step 2:** Compile; no errors, no new warnings in our scripts.
- [ ] **Step 3:** Play Mode check per scene (Gym, OSRPrototype, MegadungeonPlay) through Unity MCP (`runInBackground` on): enter Play, wait 2 s, `Unity_GetConsoleLogs` shows no `missing …Profile` errors and no exceptions; exit Play.
- [ ] **Step 4:** Missing-profile check: in Gym, temporarily clear the Tripwire's `profile` from MCP (not saved), enter Play, expect exactly one `missing TripwireProfile` error and no exception spam; exit Play and reload the scene without saving.
- [ ] **Step 5:** Commit: `git commit -m "Read element tuning from profiles"`.

### Task 4: Gym builder assigns profiles

**Files:**
- Modify: `Assets/Scripts/Editor/GymSceneMenu.cs` (`burnDuration` write near line 137, `draftRadius` write near line 294, trapdoor sprite assignment, tripwire clip assignment, `AddComponent<RubbleClimb>` / `<Tripwire>` / `<Trapdoor>` sites).

**Interfaces:**
- Consumes: asset paths `Assets/OSRPrototype/Profiles/<Name>.asset`.

- [ ] **Step 1:** Add `private static T LoadProfile<T>(string assetName) where T : ScriptableObject` loading `Assets/OSRPrototype/Profiles/{assetName}.asset`; when null, `Debug.LogError` and make `BuildStations` return false (same failure path the builder already uses).
- [ ] **Step 2:** Replace the numeric writes and the sprite/clip assignments with `profile` assignments: Trapdoor → `Trapdoor_Default`, Tripwire → `Tripwire_Default`, RubbleClimb → `RubbleClimb_Default`, ExpeditionLight → `Lantern_Gym`, plus any Delver component the builder adds (`TrackMaker`) → `Delver_Default`.
- [ ] **Step 3:** Run **OSR → Rebuild Gym Stations** via MCP; save the scene; repeat the Task 3 Step 3 Play check for Gym; confirm the scene diff touches only the profile references (no value drift).
- [ ] **Step 4:** Global-edit check: set `Tripwire_Default.fireDelay` to 1.0 from MCP, confirm the Gym instance reads 1.0 (`Tripwire` exposes it through rules after Play; read the asset-bound property in edit mode), restore 0.3 (or the migrated value). Asset ends unchanged.
- [ ] **Step 5:** Commit: `git commit -m "Gym builder assigns element profiles"`.

### Task 5: Clean up and document

**Files:**
- Delete: `Assets/Scripts/Editor/ProfileMigration.cs` (+ `.meta`)
- Modify: `CLAUDE.md`

- [ ] **Step 1:** Delete the migration script; compile clean.
- [ ] **Step 2:** In `CLAUDE.md`: add a "Profiles" bullet under Current Prototype (where profiles live, which components use them, missing-profile behaviour) and extend the Gym rule: every new game element gets a profile asset in `Assets/OSRPrototype/Profiles/` for its tuning numbers, assigned by its `Build…Station`.
- [ ] **Step 3:** Commit: `git commit -m "Document element profiles; remove migration script"`.
- [ ] **Step 4:** Report to the owner: list of profile assets, the Task 2 difference report, and that `Awake`-cached values (tripwire fire delay, climb timing) apply from the next Play.
