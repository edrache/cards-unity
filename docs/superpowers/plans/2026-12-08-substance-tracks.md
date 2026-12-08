# Substance Tracks Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The delver picks up blood, water, chalk, oil or mud from floor patches and leaves fading, directional prints that only show in light and are stored as queryable world records.

**Architecture:** Pure rules in `OsrDungeon.Rules` (`FootLoad` for what a maker carries, `TrackLog` for the print records) are the single source of truth. Thin MonoBehaviours in Assembly-CSharp read them: `TrackMaker` on any creature emits prints every stride, `SubstancePatch` soaks feet, and `TrackField` owns the log and syncs a pool of lit sprites. `SubstanceDefinition` ScriptableObjects hold the tunable numbers.

**Tech Stack:** Unity 6000.3.10f1, URP 2D (`Light2D`, Sprite-Lit material), C# (LangVersion 9 in the outside-Unity test project), NUnit.

**Spec:** `docs/superpowers/specs/2026-12-08-substance-tracks-design.md`

## Global Constraints

- Code, comments and docs in English; namespace `OsrDungeon`; MonoBehaviours are `sealed`, wired by serialized references (no singletons).
- `OsrDungeon.Rules` stays `noEngineReferences: true`: no UnityEngine types in rule code.
- World time is `double` seconds (`Time.timeAsDouble` at runtime).
- Default values (from the spec): Water 6 steps / 20 s on feet / 45 s print; Blood 14 / 120 / 900; Chalk 10 / 300 / 600; Oil 20 / 300 / 1200; Mud 12 / 180 / 900.
- Print strength = min(remaining step share, remaining time share). Opacity = strength × (1 − age / lifetime), clamped to [0, 1].
- `TrackLog` cap: 1000 records; the oldest is dropped when full.
- Default stride 0.36 world units.
- Do not hand-edit objects under `Gym`; everything there comes from `GymSceneMenu`.
- **No commits** unless the owner asks: the working tree carries the owner's unrelated uncommitted work (including in `GymSceneMenu.cs`). The "Checkpoint" steps below only list the files touched.

## Review Focus

1. **Teleport (fall into a pit, rubble climb exit).** Expected: no print chain stretched across the jump. → `TrackMaker` resets its anchor when one frame moves it more than 2 strides (Task 4, Step 4 check).
2. **Standing still inside a patch.** Expected: no prints, but the load stays full; walking out gives full-strength prints. → `FootLoad_SoakAgain_RefillsLoad` (Task 1).
3. **Two overlapping patches.** Expected: the latest entered wins; leaving it reverts to the other one still overlapped. → `TrackMaker` keeps an ordered list of overlapped patches (Task 4, Step 4 check).
4. **Prints at the moment of expiry.** Expected: `Near` never returns a print with opacity 0. → `Near_SkipsExpiredPrints` (Task 2).
5. **More than 1000 prints.** Expected: the oldest disappears, the game neither stalls nor grows the pool without bound. → `Add_BeyondCapacity_DropsOldest` (Task 2).

---

### Task 1: Substance profile and foot load (rules)

**Files:**
- Create: `Assets/Scripts/Rules/FootLoad.cs` (contains `SubstanceKind`, `SubstanceProfile`, `FootLoad`)
- Test: `Assets/Scripts/Tests/EditMode/Rules/FootLoadTests.cs` (namespace `OsrDungeon.Rules.Tests`)

**Interfaces:**
- Produces:
  - `public enum SubstanceKind { Water, Blood, Chalk, Oil, Mud }`
  - `public readonly struct SubstanceProfile { public SubstanceProfile(SubstanceKind kind, int stepsOnFeet, double secondsOnFeet, double printLifetime); SubstanceKind Kind; int StepsOnFeet; double SecondsOnFeet; double PrintLifetime; }`
  - `public sealed class FootLoad { bool HasLoad { get; } SubstanceProfile Profile { get; } void Soak(SubstanceProfile profile, double now); float Strength(double now); bool TryTakeStep(double now, out float strength); }`
  - `Strength(now)` = min(stepsLeft / StepsOnFeet, 1 − (now − soakedAt) / SecondsOnFeet), ≥ 0; 0 when no load.
  - `TryTakeStep` returns the current strength and uses one step; it returns false (and clears the load) when the strength is ≤ 0.

- [ ] **Step 1: Write the failing tests** (profile `new SubstanceProfile(SubstanceKind.Water, 6, 20, 45)` unless stated)
  - `TakeStep_WithoutLoad_ReturnsFalse`
  - `FreshLoad_FirstPrintIsFullStrength`: soak at 0, step at 0 → true, strength 1.
  - `Steps_DepleteLinearly_ThenStop`: soak at 0, six steps at t=0 → strengths 1, 5/6, 4/6, 3/6, 2/6, 1/6 (within 1e-4); the seventh returns false and `HasLoad` is false.
  - `Time_WeakensAndEndsLoad`: soak at 0; a step at t=10 → 0.5; a step at t=20 → false.
  - `WeakerShareWins`: Blood (14, 120, 900) soaked at 0; 7 steps at t=0, then a step at t=90 → strength 0.25 (time share 0.25 < step share 0.5).
  - `Soak_OtherSubstance_ReplacesLoad`: soak Water, take 3 steps, soak Blood → `Profile.Kind == Blood`, next strength 1.
  - `FootLoad_SoakAgain_RefillsLoad`: soak at 0, 3 steps, soak at 5 → step at 5 gives strength 1.

- [ ] **Step 2: Run and see them fail**
  Throwaway SDK project in the scratchpad (`net7.0`, LangVersion 9, NUnit 3 + NUnit3TestAdapter + Microsoft.NET.Test.Sdk) with `<Compile Include>` of `Assets/Scripts/Generation/*.cs`, `Assets/Scripts/Rules/*.cs` and `Assets/Scripts/Tests/EditMode/Rules/*.cs`.
  Run: `dotnet test --filter FullyQualifiedName~FootLoadTests`. Expected: build fails (types missing).

- [ ] **Step 3: Implement `FootLoad.cs`** to the interface above. XML doc on `FootLoad` states the rule in one sentence.

- [ ] **Step 4: Run the whole rules suite.** Run: `dotnet test`. Expected: all tests pass, including the existing ones.

- [ ] **Step 5: Checkpoint** — touched: `FootLoad.cs`, `FootLoadTests.cs`.

### Task 2: Track log (rules)

**Files:**
- Create: `Assets/Scripts/Rules/TrackLog.cs` (contains `FootKind`, `TrackShape`, `FootSide`, `TrackRecord`, `TrackLog`)
- Test: `Assets/Scripts/Tests/EditMode/Rules/TrackLogTests.cs`

**Interfaces:**
- Consumes: `SubstanceKind` (Task 1).
- Produces:
  - `public enum FootKind { Boot }`, `public enum TrackShape { Footprint, Smear }`, `public enum FootSide { Left, Right }`
  - `public readonly struct TrackRecord` with a constructor taking all fields: `float X, Y; float AngleDegrees; SubstanceKind Substance; int MakerId; FootKind Foot; TrackShape Shape; FootSide Side; double MadeAt; float Strength; double Lifetime`.
  - `public sealed class TrackLog { public const int DefaultCapacity = 1000; TrackLog(int capacity = DefaultCapacity); int Count; IReadOnlyList<TrackRecord> Records /* oldest first */; void Add(TrackRecord record); static float Opacity(in TrackRecord record, double now); int Expire(double now); List<TrackRecord> Near(float x, float y, float radius, double now); }`
  - `Opacity` = Strength × clamp01(1 − (now − MadeAt) / Lifetime).
  - `Expire` removes records with opacity ≤ 0 and returns how many it removed.
  - `Near` returns records within `radius` (Euclidean distance) with opacity > 0, newest first.

- [ ] **Step 1: Write the failing tests**
  - `Opacity_FadesLinearlyWithAge`: strength 0.8, lifetime 100, made at 0 → 0.8 at 0, 0.4 at 50, 0 at 100 and at 150.
  - `Expire_RemovesOnlyDeadPrints`: lifetimes 10 and 100, both made at 0; `Expire(10)` returns 1 and the 100-second one stays.
  - `Add_BeyondCapacity_DropsOldest`: capacity 3, add made-at 0, 1, 2, 3 → `Count == 3`, `Records[0].MadeAt == 1`.
  - `Near_ReturnsInRangeNewestFirst`: prints at (0,0) t=1, (1,0) t=2, (5,0) t=3; `Near(0,0,1.5, 3)` → made-at 2 then 1.
  - `Near_SkipsExpiredPrints`: a print with lifetime 10 made at 0 is not returned by `Near` at t=10.
  - `Near_KeepsMakerAndSide`: returned record keeps `MakerId` 7 and `Side == Right`.

- [ ] **Step 2: Run and see them fail.** Run: `dotnet test --filter FullyQualifiedName~TrackLogTests`. Expected: build fails.

- [ ] **Step 3: Implement `TrackLog.cs`.** It is backed by a `List<TrackRecord>` in insertion order; `Add` removes index 0 when at capacity.

- [ ] **Step 4: Run the whole rules suite.** Run: `dotnet test`. Expected: all pass.

- [ ] **Step 5: Checkpoint** — touched: `TrackLog.cs`, `TrackLogTests.cs`.

### Task 3: Track art

**Files:**
- Create: `Assets/OSRPrototype/Tracks/BootPrint.png`, `Assets/OSRPrototype/Tracks/Smear.png`, `Assets/OSRPrototype/Tracks/Patch.png` (+ the `.meta` files Unity generates)
- Script (not in the repo): `<scratchpad>/make_track_art.py`, standard library only (zlib + struct PNG writer; PIL is not installed)

**Interfaces:**
- Produces: three white-on-transparent sprites, imported by `GymSceneMenu`'s `LoadSprite` (128 PPU, point filtering).
  - `BootPrint.png`: a left boot, 16×28 px, toe pointing **up** (+Y): sole and heel as two blobs with a gap, ragged pixel edges. A sprite's up equals the travel direction at rotation 0.
  - `Smear.png`: 32×16 px streak, for later.
  - `Patch.png`: an irregular 64×48 px puddle blob with a slightly lighter rim.

- [ ] **Step 1: Write and run the script.** Run: `python3 -I <scratchpad>/make_track_art.py Assets/OSRPrototype/Tracks`. Expected: three PNGs exist, and `file` reports the stated sizes with RGBA.
- [ ] **Step 2: Look at each PNG** (Read tool) to confirm that the shape reads as a boot print and as a puddle.
- [ ] **Step 3: Checkpoint** — touched: the three PNGs.

### Task 4: Runtime components

**Files:**
- Create: `Assets/Scripts/Runtime/SubstanceDefinition.cs`, `Assets/Scripts/Runtime/SubstancePatch.cs`, `Assets/Scripts/Runtime/TrackField.cs`, `Assets/Scripts/Controllers/TrackMaker.cs`

**Interfaces:**
- Consumes: `SubstanceProfile`, `FootLoad` (Task 1); `TrackLog`, `TrackRecord`, enums (Task 2).
- Produces:
  - `SubstanceDefinition : ScriptableObject`, `[CreateAssetMenu(menuName = "OSR/Substance")]`. Serialized `kind`, `color`, `stepsOnFeet`, `secondsOnFeet`, `printLifetime`. Getters `Kind`, `Color`, `Profile` (a new `SubstanceProfile`). Editor-only `public void Configure(SubstanceKind, Color, int, float, float)` for the Gym builder.
  - `SubstancePatch : MonoBehaviour`, `[RequireComponent(typeof(Collider2D))]`. Serialized `definition`; getter `Definition`. In `Awake` it tints its `SpriteRenderer` with `definition.Color`.
  - `TrackField : MonoBehaviour`. Serialized `printSprite`, `smearSprite`, `material`, `substances` (`SubstanceDefinition[]`, kind → colour), `sortingOrder`. Public `TrackLog Log`, `void Add(TrackRecord record)`.
    - `LateUpdate`: call `Log.Expire(Time.timeAsDouble)`, grow a child pool of `SpriteRenderer`s to `Log.Count` (never shrink; disable the extras). Set each sprite: position (X, Y), rotation `AngleDegrees`, `flipX` for `Right`, sprite by `Shape`, colour = substance colour with alpha × `TrackLog.Opacity`.
  - `TrackMaker : MonoBehaviour`. Serialized `field` (`TrackField`), `foot` (`FootKind`), `strideLength` = 0.36, `sideOffset` = 0.06.
    - `Update` measures distance from the last print anchor. When it reaches `strideLength`:
      1. if the maker overlaps a patch, `Soak` the newest overlapped patch's profile;
      2. `TryTakeStep`;
      3. on success, add a record at anchor + travel direction × stride, offset sideways by ±`sideOffset` for the side. `AngleDegrees` = travel angle − 90 (sprite toe is +Y). `MakerId = GetInstanceID()`, `Shape = Footprint`, `Lifetime = Profile.PrintLifetime`;
      4. alternate the side and move the anchor.
    - If one frame moves more than `2 × strideLength`, reset the anchor without printing (teleport).
    - `OnTriggerEnter2D` / `OnTriggerExit2D` keep an ordered `List<SubstancePatch>` of overlapped patches; entering also soaks immediately.

- [ ] **Step 1: Write the four files** to the interfaces above, each with an XML summary.
- [ ] **Step 2: Compile in the Editor** (Unity MCP: refresh assets, then read console errors). Expected: no compile errors or warnings from these files.
- [ ] **Step 3: Run EditMode tests in the Editor** (Test Runner or MCP). Expected: `FootLoadTests` and `TrackLogTests` pass inside Unity too.
- [ ] **Step 4: Review Focus check by reading:** confirm the teleport reset and the "newest overlapped patch wins" ordering are in `TrackMaker`.
- [ ] **Step 5: Checkpoint** — touched: the four scripts and their `.meta` files.

### Task 5: Gym station, playtest and docs

**Files:**
- Modify: `Assets/Scripts/Editor/GymSceneMenu.cs` (add `BuildTracksStation`; move the free bay; add `Context` sprites `BootPrint`, `Smear`, `Patch`)
- Create (by the builder method): `Assets/OSRPrototype/Substances/{Water,Blood,Chalk,Oil,Mud}.asset`
- Modify: `Assets/Scenes/Gym.unity` (by **OSR → Rebuild Gym Stations** only)
- Modify: `CLAUDE.md` (one bullet each under Current Prototype for tracks and under Gym for the new station)

**Interfaces:**
- Consumes: everything from Task 4.
- Produces: `private static void BuildTracksStation(Context context, HashSet<Vector2Int> floor, GameObject player)`, called from `BuildStations`.

- [ ] **Step 1: Assets.** `EnsureSubstance(kind, color, steps, seconds, lifetime)` loads `Assets/OSRPrototype/Substances/<Kind>.asset`, or creates it with the spec defaults if missing. It **never overwrites** an existing asset. Colours: Water (0.35, 0.45, 0.55, 0.45), Blood (0.45, 0.05, 0.05, 0.9), Chalk (0.92, 0.9, 0.84, 0.85), Oil (0.08, 0.07, 0.06, 0.9), Mud (0.35, 0.24, 0.14, 0.9).
- [ ] **Step 2: Layout.** Replace the free-bay lines (`AddRect(floor, 63, 14, 76, 21)` and its label) as follows:
  - tracks floor `AddRect(floor, 63, 14, 92, 21)`, label `"TRACKS\nstep in, walk on"` at `Tiles(77, 20.6f)`;
  - five patches at `Tiles(66 + 4n, 16.5f)`, n = 0..4, scale ≈ 1 tile × 1.5. Each has a trigger `BoxCollider2D` sized to the sprite, a `SubstancePatch` and a lit `SpriteRenderer` (`context.LitMaterial`). Each label shows `"<Kind>\n<steps> st · <seconds>s · <lifetime>s"` at `Tiles(66 + 4n, 14.6f)`;
  - new free bay `AddRect(floor, 93, 14, 106, 21)` with the `"NEXT ELEMENT"` label at `Tiles(100, 20.6f)`.
- [ ] **Step 3: Wiring.** A `Track Field` child under the Gym root with `TrackField` (sprites, `context.LitMaterial`, the five definitions). Add a `TrackMaker` to the delver if missing and `Set(maker, "field", trackField)`. Sorting: read the floor `TilemapRenderer`'s and the delver's lowest `SpriteRenderer`'s `sortingOrder` in the scene. Put patches at floor + 1 and prints at floor + 2, both below the delver. If there is no gap, use the same order with `sortingLayer` unchanged and note it in the code comment.
- [ ] **Step 4: Rebuild.** Run **OSR → Rebuild Gym Stations** (via Unity MCP `RunCommand` of `GymSceneMenu`'s menu item). Expected: no console errors; the `Gym` root holds `Tracks` objects; the five `.asset` files exist.
- [ ] **Step 5: Playtest via MCP** (Play Mode needs `runInBackground`; see memory). Teleport the delver into the blood patch, then script a straight walk east of ~3 world units.
  - Assert: `TrackField.Log.Count` is between 7 and 9.
  - Assert: strengths decrease.
  - Assert: angles point east (≈ −90°).
  - Capture the scene once with the lantern held and once with the lantern dropped far behind: prints visible only in light.
- [ ] **Step 6: Docs.** Add a `CLAUDE.md` line under Current Prototype: `Runtime/TrackField`, `Controllers/TrackMaker`, `Runtime/SubstancePatch` + `SubstanceDefinition` assets in `Assets/OSRPrototype/Substances/`, rules `FootLoad`/`TrackLog`. Add a Gym line naming the tracks station.
- [ ] **Step 7: Checkpoint** — touched: `GymSceneMenu.cs`, `Gym.unity`, substance assets, `CLAUDE.md`. Ask the owner to playtest and whether to commit.
