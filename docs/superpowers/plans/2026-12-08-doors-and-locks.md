# Doors and Locks Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Real doors (open / closed / locked) in the generated megadungeon, with two lock-picking minigames (timing, tumblers), universal keys that speed opening up, and the old prototype gate migrated to the same system.

**Architecture:** Pure rules (lock attempt state machine, door/key placement selection) live in a new engine-free assembly `OsrDungeon.Rules` and are unit-tested. Unity side: `LockProfile` ScriptableObjects, a base `Door` prefab with Prefab Variants, `KeyPickup` + `KeyRing`, a `DoorOperator` on the Delver that replaces the single-gate logic in `PrototypePlayer`, HUD support for tumblers, and door/key spawning in `GeneratedDungeon`.

**Tech Stack:** Unity 6000.3.10f1, URP 2D (Light2D, ShadowCaster2D), legacy UGUI, new Input System, NUnit EditMode tests.

**Spec:** `docs/superpowers/specs/2026-12-08-doors-and-locks-design.md`

## Plan decisions beyond the spec

- No minigame-kind enum: a lock profile with one tumbler window *is* the timing lock; more windows make a tumbler lock. Both run the same `LockAttempt` rules, so a miss on any lock restarts the cue after `RetryDelay`.
- With keys in the pocket, Interact uses a key unless picking on that door already made progress.
- A key is consumed when the key-opening completes, not when it starts.

## Global Constraints

- Code, comments, docs, commit messages in English; namespace `OsrDungeon`; MonoBehaviours `sealed`; serialized references, no singletons; time via `Time.timeAsDouble`.
- A lock type's windows never vary per door or per seed. No locked door may require a key. World time never pauses.
- Do not touch `OsrDungeon.Generation` sources (no `Version` bump: generator output is unchanged).
- Do not modify vendor folders; do not regenerate `.meta` files of existing assets.
- Prefabs, ScriptableObject assets and scene wiring are built in the Editor by the owner, or by the agent through Unity MCP when the owner asks. Tasks marked **[Editor]** give exact steps.
- Commits only with the owner's go-ahead; branch `game/OSR`.
- Test command (Editor must be closed; otherwise use the Test Runner window or Unity MCP):
  `/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults TestResults/EditMode.xml -logFile - -testFilter "OsrDungeon.Rules.Tests"`

## Review Focus

1. Walking away mid-pick, then returning: picking resumes from the tumbler reached, never resets to zero (test in Task 1).
2. Confirm exactly on `earliest` / `latest`: both count as success (inclusive window) (test in Task 1).
3. Cue running out with no press (player hesitates): counts as a miss, steps back one tumbler, the cue restarts after the retry pause (test in Task 1).
4. Key-open interrupted (leaving range, focus loss): the key is consumed only when the opening completes, so an interruption never loses a key (Task 5 step).
5. A doorway that ends up with a door at both ends of a one-cell corridor, or a door next to the entrance: the player can still reach and open each door from either side (Task 7 playtest checklist; `FindSites` test in Task 2 asserts one site per door cell, no duplicates).

---

### Task 1: `OsrDungeon.Rules` assembly and `LockAttempt`

**Files:**
- Create: `Assets/Scripts/Rules/OsrDungeon.Rules.asmdef` (`rootNamespace` `OsrDungeon`, references `OsrDungeon.Generation`, `noEngineReferences: true`, `autoReferenced: true`)
- Create: `Assets/Scripts/Rules/LockAttempt.cs`
- Create: `Assets/Scripts/Tests/EditMode/Rules/OsrDungeon.Rules.Tests.asmdef` (copy of `OsrDungeon.Generation.Tests.asmdef` with name/rootNamespace `OsrDungeon.Rules.Tests`, references `OsrDungeon.Rules`, `OsrDungeon.Generation`, test runners)
- Test: `Assets/Scripts/Tests/EditMode/Rules/LockAttemptTests.cs`

**Interfaces:**
- Produces:
  - `public readonly struct LockWindow { public LockWindow(double earliest, double latest, double cueDuration); double Earliest, Latest, CueDuration; }` — seconds from cue start; constructor clamps `Latest >= Earliest`, `CueDuration >= Latest + 0.1`.
  - `public enum LockStep { None, Advanced, Opened, Early, Late }`
  - `public sealed class LockAttempt`:
    - `public const double RetryDelay = 0.4;`
    - `LockAttempt(IReadOnlyList<LockWindow> windows)` (throws `ArgumentException` when empty)
    - `int TumblerCount`, `int Reached`, `bool IsOpen`, `bool IsRunning`, `LockWindow Current` (window of tumbler `Reached`)
    - `void Start(double now)` — no-op if open or running; begins the cue for tumbler `Reached`.
    - `LockStep Confirm(double now)` — only during a cue (else `None`). Inside `[Earliest, Latest]` inclusive: `Reached++`; returns `Opened` (stops running) when `Reached == TumblerCount`, else `Advanced` and the next cue starts at `now`. Outside: `Reached = max(0, Reached - 1)`, enters a retry pause until `now + RetryDelay`, returns `Early`/`Late`.
    - `LockStep Update(double now)` — cue elapsed `> CueDuration` → same miss handling, returns `Late`; pause over → next cue starts at pause end; otherwise `None`.
    - `void Cancel()` — stops running, keeps `Reached`.
    - `float Progress(double now)` — cue position 0..1 (0 during pause), `float WindowStart`, `float WindowEnd` — current window normalised by `CueDuration`.

- [ ] **Step 1: Write failing tests** in `LockAttemptTests` (windows `W = new LockWindow(0.8, 1.2, 1.6)`):
  - `SingleWindow_ConfirmInsideWindow_Opens`: Start(0); Confirm(1.0) == Opened; IsOpen; !IsRunning.
  - `Confirm_OnWindowEdges_Succeeds`: separate attempts; Confirm(0.8) == Opened and Confirm(1.2) == Opened.
  - `Confirm_TooEarly_ReturnsEarlyAndKeepsRunning`: Start(0); Confirm(0.5) == Early; IsRunning; Reached == 0.
  - `ThreeTumblers_SuccessesAdvanceThenOpen`: windows ×3; Start(0); Confirm(1.0)==Advanced (Reached 1); Confirm(2.0)==Advanced; Confirm(3.0)==Opened.
  - `Miss_StepsBackOneTumbler`: 3 windows; reach 2; Confirm early == Early; Reached == 1.
  - `Miss_AtZero_StaysAtZero`.
  - `CueTimeout_IsLateMiss`: Start(0); Update(1.7) == Late; Reached stays max(0, r-1).
  - `RetryPause_IgnoresConfirmThenRestartsCue`: after a miss at t, Confirm(t+0.1) == None; Update(t+0.4) starts the cue; Confirm(t+0.4+1.0) succeeds.
  - `Cancel_KeepsReached_AndStartResumes`: reach 2 of 3, Cancel(); !IsRunning; Reached == 2; Start(10); Confirm(11.0) == Opened.
  - `EmptyWindows_Throws`.
- [ ] **Step 2: Run tests** with the Global test command. Expected: compile failure / FAIL (types missing).
- [ ] **Step 3: Implement** `LockWindow`, `LockStep`, `LockAttempt` in `LockAttempt.cs` (state: `Idle`, `Cue`, `Pause`; fields `cueStartedAt`, `pauseUntil`).
- [ ] **Step 4: Run tests.** Expected: all `LockAttemptTests` PASS, existing Generation tests still PASS.
- [ ] **Step 5: Commit** `Add lock attempt rules for door minigames`.

### Task 2: `DoorPlanner` (sites, variants, keys)

**Files:**
- Create: `Assets/Scripts/Rules/DoorPlanner.cs`
- Test: `Assets/Scripts/Tests/EditMode/Rules/DoorPlannerTests.cs`

**Interfaces:**
- Consumes: `DungeonLayout`, `Connection`, `GridPoint`, `SeededRandom` (`Derive(seed, salt)`, `Next(maxExclusive)`) from `OsrDungeon.Generation`.
- Produces:
  - `public readonly struct DoorSite { GridPoint Cell; GridPoint Direction; int ConnectionId; bool VerticalWall => Direction.X != 0; }`
  - `public static class DoorPlanner`:
    - `IReadOnlyList<DoorSite> FindSites(DungeonLayout layout)` — connections in order; `Door` → 1 site (`DoorCell`, `Direction`); `Corridor` → 2 (`DoorCell`/`Direction`, `EndDoorCell`/`EndDirection`).
    - `int[] PickVariants(int siteCount, IReadOnlyList<int> weights, int seed)` — weighted pick per site with `new SeededRandom(SeededRandom.Derive(seed, 0x0D00))`; negative weight or all-zero → `ArgumentException`.
    - `IReadOnlyList<GridPoint> PickKeyCells(DungeonLayout layout, int count, int seed)` — distinct rooms other than the entrance, chosen with `SeededRandom.Derive(seed, 0x0CE7)`, one cell per room = `room.Center`; count capped at rooms − 1.

- [ ] **Step 1: Write failing tests** (layout from `new MegaDungeonGenerator(new MegaDungeonSettings { TotalRooms = 30 }).Generate(seed)`, seeds 1–3):
  - `FindSites_OneSitePerDoorCell`: count == Doors + 2 × Corridors; all `Cell`s have `CellType.Door`; no duplicate cells.
  - `PickVariants_SameSeed_SameResult` and `..._DifferentSeed_Differs` (over 100 sites).
  - `PickVariants_ZeroWeightNeverPicked`: weights {0, 1, 3} over 1000 sites → no 0 index; index 2 picked more than index 1.
  - `PickVariants_AllZero_Throws`.
  - `PickKeyCells_NotInEntrance_DistinctRooms_Deterministic`; `PickKeyCells_CountCapped` (count 1000 → rooms − 1).
- [ ] **Step 2: Run tests.** Expected: FAIL (types missing).
- [ ] **Step 3: Implement** `DoorSite`, `DoorPlanner`.
- [ ] **Step 4: Run tests.** Expected: PASS.
- [ ] **Step 5: Commit** `Add door and key placement rules`.

### Task 3: Door runtime pieces and sprites

**Files:**
- Create: `Assets/Scripts/Runtime/LockProfile.cs`, `Assets/Scripts/Runtime/Door.cs`, `Assets/Scripts/Runtime/KeyPickup.cs`, `Assets/Scripts/Controllers/KeyRing.cs`
- Create: `Assets/OSRPrototype/Doors/DoorClosed.png`, `DoorOpen.png`, `LockPlate.png`, `Key.png` (generated pixel art)

**Interfaces:**
- Consumes: `LockWindow`, `LockAttempt` (Task 1).
- Produces:
  - `[CreateAssetMenu(menuName = "OSR/Lock Profile")] public sealed class LockProfile : ScriptableObject` — fields `displayName` (string), `tumblers` (`List<TumblerWindow>`, serializable class with `earliestConfirm`, `latestConfirm`, `cueDuration` floats), `keyOpenDuration` (float, default 0.6), `plateColor` (Color). API: `string DisplayName`, `float KeyOpenDuration`, `Color PlateColor`, `IReadOnlyList<LockWindow> CreateWindows()`.
  - `public enum DoorState { Open, Closed, Locked }`
  - `public sealed class Door : MonoBehaviour` — serialized: `initialState` (Closed), `lockProfile`, `closedVisual` (GameObject: tiled SpriteRenderer + BoxCollider2D + ShadowCaster2D), `openVisual` (GameObject), `lockPlate` (SpriteRenderer), `widthInTiles` (Range 1–4, default 2), `interactionRange` (1.45), `openDuration` (0.5). API: `DoorState State`, `bool IsOpen`, `LockProfile Lock`, `LockAttempt Picking` (created in Awake for locked doors, kept for the door's lifetime), `Collider2D Target`, `float InteractionRange`, `float OpenDuration` (lock's `KeyOpenDuration` when locked, else `openDuration`), `bool IsInRange(Vector2)`, `void Open()`, `void SetWidth(int tiles)`.
    - `SetWidth` sets the tiled renderers' `size.x`, the BoxCollider2D `size.x` (height stays 1 unit) and is also applied in `OnValidate`/`Awake`.
    - Locked without a profile: `Debug.LogError` and behave as `Closed`. Lock plate visible only when locked, tinted `PlateColor`.
  - `public sealed class KeyRing : MonoBehaviour` — serialized optional `Text countLabel`; `int Count`, `void Add(int amount)`, `bool TryUse()`; label text `Keys: {Count}`.
  - `public sealed class KeyPickup : MonoBehaviour` — `[RequireComponent(typeof(Collider2D))]`; `OnTriggerEnter2D`: `other.attachedRigidbody` with `KeyRing` → `Add(1)`, destroy self.

- [ ] **Step 1: Generate sprites** with a Python/PIL script kept in the scratchpad: `DoorClosed.png` 32×32 vertical wooden planks with dark iron bands (tiles horizontally), `DoorOpen.png` 32×32 dark threshold with frame posts at both ends, `LockPlate.png` 8×8 white plate with a dark keyhole (tinted at runtime), `Key.png` 16×16 brass key. Palette: reuse colours sampled from `Assets/OSRPrototype/Gate.png`.
- [ ] **Step 2: Write the four scripts.**
- [ ] **Step 3: [Editor] import settings** for the four PNGs: copy from `Gate.png` (32 pixels per unit, Point filter, no compression); Mesh Type **Full Rect** for `DoorClosed`/`DoorOpen` (needed for Tiled draw mode).
- [ ] **Step 4: Verify** the project compiles with no console errors (Unity MCP `Unity_GetConsoleLogs` or the Console window).
- [ ] **Step 5: Commit** `Add door, lock profile and key components`.

### Task 4: HUD for locks and keys

**Files:**
- Modify: `Assets/Scripts/UI/PrototypeHud.cs` (remove `TimedDoor door`, add anchor + lock display)
- Modify: `Assets/Scripts/UI/DoorTimingDial.cs` (tumbler pips)

**Interfaces:**
- Produces:
  - `PrototypeHud.SetAnchor(Transform anchor)` — `LateUpdate` follows `anchor` (null → leaves panel where it is).
  - `PrototypeHud.ShowMessage(string)`, `HideInteraction()`, `IsOverTimingDial(Vector2)`, `Restart()` — unchanged.
  - `PrototypeHud.ShowLock(string message, float windowStart, float windowEnd, float progress, int reached, int total)` — message + dial.
  - `DoorTimingDial.SetTiming(float start, float end, float position, int reached = 0, int total = 0)` — when `total > 1` draws `total` small discs in a row below the dial centre, filled with `targetColor` for `i < reached`, `trackColor` otherwise.

- [ ] **Step 1: Implement** the changes. Delete the old `ShowTiming(double)` (its only caller is removed in Task 5).
- [ ] **Step 2: Verify** compile (errors only from callers fixed in Task 5 are expected if Task 5 is not done yet — do Tasks 4 and 5 before checking the console).
- [ ] **Step 3: Commit** together with Task 5.

### Task 5: `DoorOperator` and `PrototypePlayer` refactor; remove `TimedDoor`

**Files:**
- Create: `Assets/Scripts/Controllers/DoorOperator.cs`
- Modify: `Assets/Scripts/Controllers/PrototypePlayer.cs` (drop `door` field, `UpdateDoor`, `CanUseGate`, gate state, `OnApplicationFocus`)
- Delete: `Assets/Scripts/Runtime/TimedDoor.cs` (+ `.meta`)

**Interfaces:**
- Consumes: `Door`, `DoorState`, `LockAttempt`, `LockStep`, `KeyRing`, `DelverAim` (`HasPointer`, `PointerWorld`, `PointerScreen`, `CanReach`, `Reach`), `PrototypeHud` (Task 4).
- Produces: `[RequireComponent(typeof(Rigidbody2D), typeof(DelverAim), typeof(KeyRing))] public sealed class DoorOperator : MonoBehaviour` — serialized `PrototypeHud hud`, `float searchRadius = 2f`; API:
  - `bool UpdateFocus(bool requireAim)` — picks the focused door; returns true when the pointer aims at a usable door (used to hide the pole preview).
  - `bool Handle(bool pressed, bool requireAim)` — runs prompts/actions; returns true when the press was consumed.

Behaviour (decides what the spec leaves open):
- Candidates: `Physics2D.OverlapCircleAll(body.position, searchRadius)` → `GetComponentInParent<Door>()`, not open, `IsInRange`. With a pointer: the door whose `Target.OverlapPoint(PointerWorld)` and `aim.CanReach(PointerWorld, range, Target)`; gamepad: nearest by `Target.ClosestPoint` with `CanReach`. While an action runs, keep the current door while in range and accept presses with the pointer over the dial (today's exception).
- Focus lost / out of range during an action: picking → `Picking.Cancel()` and message `Attempt paused. Come back to continue.`; timed open → cancelled, nothing consumed.
- Prompts (prefix `Click or press E / Y: `): Closed `open the door`; Locked with keys and `Picking.Reached == 0` → `use a key ({n} left)`; Locked otherwise → `pick the {DisplayName} lock`.
- Press on Closed → timed action `OpenDuration`, message `Opening...`, then `door.Open()`. Press on Locked with key (rule above) → timed action `KeyOpenDuration`; `KeyRing.TryUse()` **at completion**, then `Open()`. Otherwise picking: `Start(now)` or `Confirm(now)`; each frame `Update(now)` and `hud.ShowLock(...)`.
- Feedback messages for ~0.8 s: Early `Too early - a tumbler slipped.`, Late `Too late - a tumbler slipped.` (on a single-tumbler lock: `Too early.` / `Too late.`), Advanced none (pips show it), Opened/timed done `Door open`. `aim.Reach(0.13f)` on every press that hits a door.
- `OnApplicationFocus(false)` and `OnDisable` cancel like leaving range.
- `PrototypePlayer.Update` becomes: compute `pressed`, `pointerInput`, `overInterface`, `requireAim` as today; `bool aimedAtDoor = doors.UpdateFocus(requireAim);` `hands.PreviewPole(!overInterface && !aimedAtDoor);` `if (doors.Handle(pressed, requireAim) || !pressed) return;` then the existing pole logic.

- [ ] **Step 1: Implement** `DoorOperator`, refactor `PrototypePlayer`, delete `TimedDoor`.
- [ ] **Step 2: Verify** compile: console has no errors (missing-script warnings in `OSRPrototype.unity` are expected until Task 8).
- [ ] **Step 3: Commit** (with Task 4) `Replace the single timed gate with a door operator`.

### Task 6: [Editor] Lock profiles, door prefab and variants, key prefab

Folder `Assets/OSRPrototype/Doors/`. Sorting layer/order: same as the wall tilemap so doors draw like walls.

- [ ] **Step 1: Lock profiles** (Create → OSR → Lock Profile) in `Doors/Locks/`:
  - `Lock_Iron` — "Iron", 1 tumbler 0.8 / 1.2 / 1.6, key 0.6 s, plate grey.
  - `Lock_Brass` — "Brass", 3 tumblers: 0.7/1.1/1.5, 0.6/0.95/1.3, 0.55/0.85/1.2; key 0.6 s; plate yellow.
  - `Lock_Steel` — "Steel", 4 tumblers: 0.6/0.9/1.3, 0.5/0.78/1.15, 0.45/0.7/1.05, 0.4/0.6/0.95; key 0.6 s; plate blue-white.
- [ ] **Step 2: Base prefab `Door.prefab`**: root with `Door`; child `Closed` (SpriteRenderer `DoorClosed`, Draw Mode Tiled, size 2×1; BoxCollider2D 2×1, not trigger; ShadowCaster2D, Casting Source = Collider 2D, Casts Shadows on); child `Closed/Lock Plate` (SpriteRenderer `LockPlate`, centred, order above door); child `Open` (SpriteRenderer `DoorOpen`, Tiled 2×1, inactive). Assign the three references on `Door`, `widthInTiles` 2.
- [ ] **Step 3: Prefab Variants** of `Door.prefab`: `Door_Open` (initialState Open), `Door_Closed` (Closed), `Door_Locked_Iron` / `Door_Locked_Brass` / `Door_Locked_Steel` (Locked + matching profile).
- [ ] **Step 4: `Key.prefab`**: SpriteRenderer `Key`, CircleCollider2D trigger radius 0.4, `KeyPickup`.
- [ ] **Step 5: Verify** by dragging `Door_Locked_Brass` into an empty scene: brass plate visible, collider 2×1, no console errors. Commit `Add door and key prefabs`.

### Task 7: Spawn doors and keys in `GeneratedDungeon`; wire `MegadungeonPlay`

**Files:**
- Modify: `Assets/Scripts/Runtime/GeneratedDungeon.cs`
- Modify: `Assets/Scripts/Editor/MegadungeonPlaySceneMenu.cs` (the removed prototype root name becomes `Prototype Door`, see Task 8)
- Modify (Editor): `Assets/Scenes/MegadungeonPlay.unity`

**Interfaces:**
- Consumes: `DoorPlanner`, `DoorSite` (Task 2), `Door.SetWidth` (Task 3), `KeyPickup` prefab (Task 6).
- Produces (serialized on `GeneratedDungeon`): `[Serializable] public sealed class DoorVariant { public Door prefab; [Min(0)] public int weight = 1; }` (`prefab == null` = empty doorway); fields `doorVariants`, `keyPrefab`, `keyCount` (default 8), `contentRoot` (Transform parent for spawned objects).

- [ ] **Step 1: Implement**: extract `Vector3 CellCenter(GridPoint cell)` from `MoveTo`; after `Paint`, `PlaceDoors(layout)` (sites → `PickVariants(sites.Count, weights, seed)` → instantiate under `contentRoot` at `CellCenter(site.Cell)`, rotated 90° about Z when `site.VerticalWall`, `SetWidth(tilesPerCell)`) and `PlaceKeys(layout)` (`PickKeyCells(layout, keyCount, seed)`). Invalid weights → `Debug.LogError` and spawn no doors (the dungeon stays playable).
- [ ] **Step 2: [Editor] wire `MegadungeonPlay.unity`**: on `Delver` add `KeyRing` (label → a new HUD `Text` "Keys: 0" under the hand labels) and `DoorOperator` (hud → Prototype HUD); on `Dungeon` (`GeneratedDungeon`) set `doorVariants`: empty 30, `Door_Open` 20, `Door_Closed` 30, `Door_Locked_Iron` 10, `Door_Locked_Brass` 6, `Door_Locked_Steel` 4; `keyPrefab` = `Key`; `contentRoot` = a new child `Dungeon Content`.
- [ ] **Step 3: Playtest checklist** (play 3 seeds; fixed seed once with `randomSeedOnPlay` off, twice, to confirm identical doors and keys):
  - doors sit in every doorway, rotated correctly, and block movement, light and the pole while closed;
  - closed door opens after ~0.5 s; each lock type recognisable by its plate before trying;
  - Iron opens with one timed press; Brass/Steel show pips, misses step back one pip, leaving and returning resumes;
  - keys are picked up by walking over them, counter updates, a key opens a locked door in ~0.6 s and is consumed;
  - the lantern keeps burning during every door action; doors at both ends of a short corridor are each reachable.
- [ ] **Step 4: Commit** `Spawn doors and keys in the generated megadungeon`.

### Task 8: Migrate `OSRPrototype` and delete the duplicate scene

- [ ] **Step 1: [Editor] `OSRPrototype.unity`**: replace the `Heavy Door` root (children `Closed Gate`, `Raised Gate`, `Gate Threshold`) with a `Door_Locked_Iron` instance named `Prototype Door` at the same position, `widthInTiles` 3 (the opening is three tiles), rotated to match. Add `KeyRing` (with the HUD label) and `DoorOperator` to `Delver`. Remove the missing-script components left by `TimedDoor` (on the old door and nowhere else). Re-check `PrototypeHud` has no missing references.
- [ ] **Step 2: Delete** `Assets/Scenes/OSRPrototype 1.unity` (+ `.meta`) — owner approved; it is not in Build Settings.
- [ ] **Step 3: Playtest** `OSRPrototype`: the gate opens with one timed press in the 0.8–1.2 s window; a miss now restarts the cue after 0.4 s instead of waiting for a new click (uniform lock rule), restart works, pole/trap/lantern untouched.
- [ ] **Step 4: Run the full EditMode suite** (Global test command without `-testFilter`). Expected: all PASS.
- [ ] **Step 5: Commit** `Migrate the prototype gate to the door system`; then record playtest notes (Task 7 Step 3, this Step 3, and the step-0 notes: collisions OK, light to be tuned) in `docs/OSR Dungeon Handoff/Documentation/TASKS.md` or a short playtest log next to it.
