# Fire Spread on Oil Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Oil patches and oil prints hold fuel; the delver lights them by throwing the lantern (right mouse button) or by setting it down on oil; fire creeps cell by cell, runs along print trails, lights the dark, and sets the delver alight, who puts it out by moving.

**Architecture:** Two pure rule classes in `OsrDungeon.Rules` — `FireGrid` (fuel and fire per 0.5-unit cell, event-ordered so spread is frame-rate independent) and `BurnState` (a burning creature's meter) — are the truth. Thin MonoBehaviours read them: `FireField` (one per scene, like `TrackField`) owns the grid, takes fuel from oil patches and oil prints and draws flames, scorch and lights; `DelverBurning` catches and ticks the delver's fire; `DelverHands` gains the lantern throw. Numbers live in a new `FireProfile` and in `DelverProfile`.

**Tech Stack:** Unity 6000.3.10f1, URP 2D (`Light2D`, Sprite-Lit / Sprite-Unlit materials), new Input System, C# (LangVersion 9 in the outside-Unity test project), NUnit.

**Spec:** `docs/superpowers/specs/2026-12-08-fire-spread-design.md`

## Global Constraints

- Code, comments and docs in English; namespace `OsrDungeon`; MonoBehaviours are `sealed`, wired by serialized references (no singletons, no service locator). No reflection in editor scripts (`SerializedObject` only).
- `OsrDungeon.Rules` stays `noEngineReferences: true`; rule code may use `GridPoint` (from `OsrDungeon.Generation`, already referenced).
- World time is `double` seconds (`Time.timeAsDouble`).
- Cell size 0.5 world units, grid origin at world zero: `cell = (floor(x / 0.5), floor(y / 0.5))` — the same cells as Gym tiles.
- Spread to all 8 neighbours. A cell spreads once, `spreadDelay` after it ignites, and only if it is still burning then.
- Defaults (`FireProfile`): spread delay 0.25 s, burn rate 1 fuel/s, fuel per patch cell 8, fuel per oil print 0.6 × print strength but at least `spreadDelay × burnRate` (0.25), catch amount 1, extra per unit of foot oil strength 1, standing drain 0.125 /s, moving drain 0.125 per world unit (≈ 8 s standing, ≈ 1.9 s running at 3.2 u/s together with the standing drain).
- `DelverProfile`: throw range 4 world units, throw flight time 0.35 s.
- Every fire reference is optional and null-safe: OSRPrototype and MegadungeonPlay must run unchanged without a `FireField`.
- Owner's decisions: the delver is never knocked down or slowed by fire; right mouse button throws the lantern whenever it is held (probe then only with `F`); the lantern does not break; no HP/damage yet — only a `BurnTicked` event.
- Art and sound are free (script-drawn sprites, `synth-sound` skill). Paid ElevenLabs/fal.ai only with the owner's explicit consent — do not call them.
- Do not hand-edit objects under `Gym`; everything there comes from `GymSceneMenu`. Every tuning number goes into a profile asset, never into the builder.
- **No commits** unless the owner asks: the working tree carries the owner's unrelated uncommitted work (staged audio deletions, `DelverGait.cs`, `DelverProfile.cs`, `Gym.unity`, `AudioMixerMenu.cs`). "Checkpoint" steps only list the files touched. Never `git add -A` / `git commit -a`.
- `DelverProfile.cs` already has the owner's uncommitted edits: add fields, do not reformat or revert anything there.

## Running rule tests

Fast loop outside Unity: a throwaway SDK-style project in the scratchpad (`/private/tmp/claude-501/s/429536172998/scratchpad/rules-tests/RulesTests.csproj`, `net8.0`, `LangVersion 9`, NUnit + NUnit3TestAdapter + Microsoft.NET.Test.Sdk) that `<Compile Include>`s `Assets/Scripts/Generation/*.cs`, `Assets/Scripts/Rules/*.cs` and `Assets/Scripts/Tests/EditMode/Rules/*.cs` by absolute path. Run: `dotnet test /private/tmp/claude-501/s/429536172998/scratchpad/rules-tests --filter FullyQualifiedName~<Fixture>`. Final check in Unity: the Test Runner via Unity MCP, or batchmode EditMode (CLAUDE.md) with the Editor closed.

## Review Focus

1. **Low frame rate / one long frame.** A fuse must burn in the same time and to the same end whether `Advance` is called once with a big step or many times. → `Advance_OneBigStep_EqualsManySmallSteps` (Task 1).
2. **A faint, old print in a fuse.** Expected: it still passes fire on (fuel floor), and a print that already expired leaves no fuel behind. → `FireField` math covered by `RemoveFuel_FromFresh_DropsCellAtZero` (Task 1) and the minimum in Task 4 Step 3; manual check in Task 7.
3. **Delver standing in a burning pool.** Expected: stays alight the whole time (meter refilled, not stacked), goes out a few seconds after leaving while moving. → `Catch_WhileBurning_RefillsNotStacks` (Task 2).
4. **Throw at a wall right next to the delver.** Expected: the lantern lands on the delver's side of the wall, never inside or behind it. → landing point from `DelverAim.GetPoleContact` pulled back 0.2 u along the throw from a solid hit (Task 6 Step 2); manual check in Task 7.
5. **Pick-up during flight / throw while falling or held.** Expected: no pick-up and no second throw until it lands; no throw while `DelverFall`/`DelverHold` are busy. → guarded in Task 6 Step 2 (`lanternInFlight`), manual check in Task 7.

---

### Task 1: `FireGrid` rules

**Files:**
- Create: `Assets/Scripts/Rules/FireGrid.cs` (contains `FireCellState`, `FireSettings`, `FireCellChange`, `FireGrid`)
- Test: `Assets/Scripts/Tests/EditMode/Rules/FireGridTests.cs` (namespace `OsrDungeon.Rules.Tests`)

**Interfaces:**
- Produces:
  - `enum FireCellState { None, Fresh, Burning, Burnt }`
  - `readonly struct FireSettings(double spreadDelay, double burnRate)` with properties `SpreadDelay`, `BurnRate` (both clamped ≥ 0.001)
  - `readonly struct FireCellChange(GridPoint cell, FireCellState state)`
  - `sealed class FireGrid(FireSettings settings)`:
    - `void AddFuel(GridPoint cell, double amount)` — `None`/`Fresh` → `Fresh` with more fuel; `Burning` → extends its burnout by `amount / BurnRate`; `Burnt` → `Fresh` with `amount` (reported as a change).
    - `void RemoveFuel(GridPoint cell, double amount)` — only on `Fresh`; at ≤ 1e-9 the cell becomes `None` (dropped from storage, reported).
    - `bool Ignite(GridPoint cell, double time)` — only `Fresh` with fuel > 0.
    - `void Advance(double now)`
    - `FireCellState StateOf(GridPoint cell)`, `double FuelAt(GridPoint cell)` (for `Burning`: remaining at the last `Advance` time), `bool IsBurning(GridPoint cell)`
    - `IEnumerable<GridPoint> BurningCells`
    - `void DrainChanges(List<FireCellChange> into)` — appends every state change since the last drain, in order, then clears.

- [ ] **Step 1: Write the failing tests** (settings `new FireSettings(0.25, 1.0)` unless noted; `P(x, y)` = `new GridPoint(x, y)`):

```csharp
[Test] public void Ignite_WithoutFuel_ReturnsFalse() { var g = Grid(); Assert.That(g.Ignite(P(0,0), 0), Is.False); }
[Test] public void Ignite_Fresh_Burns() { var g = Grid(); g.AddFuel(P(0,0), 8); Assert.That(g.Ignite(P(0,0), 0), Is.True); Assert.That(g.StateOf(P(0,0)), Is.EqualTo(FireCellState.Burning)); }
[Test] public void BurnsOut_AfterFuelOverRate() { var g = Grid(); g.AddFuel(P(0,0), 2); g.Ignite(P(0,0), 0); g.Advance(1.99); Assert.That(g.IsBurning(P(0,0)), Is.True); g.Advance(2.01); Assert.That(g.StateOf(P(0,0)), Is.EqualTo(FireCellState.Burnt)); }
[Test] public void Line_SpreadsInNTimesDelay() // 10 cells x=0..9, fuel 1 each, ignite x=0 at t=0
{ /* Advance(9 * 0.25 - 0.01): x=9 Fresh; Advance(9 * 0.25 + 0.01): x=9 Burning */ }
[Test] public void Advance_OneBigStep_EqualsManySmallSteps() // two grids, same 10x3 pool fuel 8; one Advance(20) vs Advance every 1/60 s to 20; same StateOf for every cell at t = 0.6, 3, 20 (check intermediate snapshot at 0.6 too)
[Test] public void Diagonal_TrailBurnsEndToEnd() // cells (0,0),(1,1),(2,2),(3,3) fuel 1; ignite (0,0); Advance(2): all Burnt or Burning-then-Burnt, (3,3) state != Fresh
[Test] public void Gap_OfOneEmptyCell_StopsFire() // (0,0) and (2,0) fuel 8; ignite (0,0); Advance(20): (2,0) is Fresh
[Test] public void CellBurningShorterThanDelay_DoesNotSpread() // (0,0) fuel 0.1, (1,0) fuel 8; ignite (0,0); Advance(5): (1,0) Fresh
[Test] public void SpreadAtExactBurnout_StillPasses() // (0,0) fuel 0.25, (1,0) fuel 1; ignite (0,0) at 0; Advance(0.3): (1,0) Burning
[Test] public void AddFuel_ToBurning_ExtendsBurn() // fuel 1, ignite 0, AddFuel 1 at Advance(0.5) state; Advance(1.9): still Burning; Advance(2.1): Burnt
[Test] public void AddFuel_ToBurnt_MakesFreshAgain() // burn out, AddFuel 3 -> Fresh, FuelAt == 3
[Test] public void RemoveFuel_FromFresh_DropsCellAtZero() // AddFuel 1, RemoveFuel 1 -> StateOf None, Ignite false
[Test] public void RemoveFuel_IgnoresBurningAndBurnt()
[Test] public void DrainChanges_ReportsEachTransitionOnce() // AddFuel, Ignite, Advance past burnout: drained = [Fresh, Burning, Burnt] for that cell; second drain empty
```

Write each test body fully from its comment; the values in the comments are the assertions.

- [ ] **Step 2: Run the fixture, expect compile failure** — `dotnet test … --filter FullyQualifiedName~FireGridTests` → FAIL (`FireGrid` not found).

- [ ] **Step 3: Implement `FireGrid`.** Storage: `Dictionary<GridPoint, Cell>` with a private mutable `Cell { State, Fuel, IgnitedAt, BurnoutAt }`. Time ordering: a min-heap (or `SortedSet` with a sequence tie-break) of events `(time, kind, cell, seq)`; at equal time **Spread sorts before Burnout**. `Ignite(cell, t)` sets `IgnitedAt = t`, `BurnoutAt = t + Fuel / BurnRate`, pushes `Spread@t+SpreadDelay` and `Burnout@BurnoutAt`. `Advance(now)` pops every event with `time ≤ now` in order: **Spread** — if the cell is still `Burning`, call `Ignite(n, eventTime)` on each `Fresh` 8-neighbour (ignition time is the event time, never `now`: this is what makes it frame-rate independent); **Burnout** — skip if stale (`BurnoutAt != eventTime`, after `AddFuel` extended it, the newer event handles it), else `Burnt`, `Fuel = 0`. Then remember `now` for `FuelAt`. Every state change appends a `FireCellChange`.

- [ ] **Step 4: Run the fixture, expect PASS.**

- [ ] **Step 5: Checkpoint** — `FireGrid.cs`, `FireGridTests.cs` (+ `.meta` files Unity creates).

### Task 2: `BurnState` rules

**Files:**
- Create: `Assets/Scripts/Rules/BurnState.cs`
- Test: `Assets/Scripts/Tests/EditMode/Rules/BurnStateTests.cs`

**Interfaces:**
- Produces: `sealed class BurnState(double catchAmount, double standingDrain, double movingDrain)` with `void Catch(double extra)`, `void Tick(double deltaSeconds, double distanceMoved)`, `bool IsBurning`, `double Meter`, `void Extinguish()`.

- [ ] **Step 1: Write the failing tests** (state `new BurnState(1, 0.125, 0.125)`):

```csharp
[Test] public void NotBurning_ByDefault()                    // IsBurning false, Meter 0
[Test] public void Standing_BurnsForEightSeconds()            // Catch(0); Tick(7.9, 0) -> burning; Tick(0.2, 0) -> not burning, Meter 0
[Test] public void Running_PutsItOutFaster()                  // Catch(0); 1.5 s at 3.2 u/s in 0.1 s ticks -> still burning; 2.5 s -> not burning
[Test] public void Extra_LengthensBurn()                      // Catch(1); Tick(15.9, 0) -> burning
[Test] public void Catch_WhileBurning_RefillsNotStacks()      // Catch(0); Tick(4,0); Catch(0) -> Meter == 1 (not 1.5); Catch(0) again -> still 1
[Test] public void Tick_WhenNotBurning_DoesNothing()          // Meter stays 0, no negative
```

- [ ] **Step 2: Run, expect FAIL (type missing).**
- [ ] **Step 3: Implement.** `Catch(extra)`: `Meter = Math.Max(Meter, catchAmount + Math.Max(0, extra))`. `Tick`: `Meter -= standingDrain * dt + movingDrain * distance`, clamp at 0.
- [ ] **Step 4: Run, expect PASS.**
- [ ] **Step 5: Checkpoint** — `BurnState.cs`, `BurnStateTests.cs`.

### Task 3: `FootLoad.Clear` and print removal in `TrackLog`

**Files:**
- Modify: `Assets/Scripts/Rules/FootLoad.cs` (add `Clear`)
- Modify: `Assets/Scripts/Rules/TrackLog.cs` (add removal reporting)
- Test: `Assets/Scripts/Tests/EditMode/Rules/FootLoadTests.cs`, `Assets/Scripts/Tests/EditMode/Rules/TrackLogTests.cs`

**Interfaces:**
- Produces:
  - `FootLoad.Clear()` — `HasLoad = false`; `TryTakeStep` then returns false.
  - `TrackLog.Add(TrackRecord record, List<TrackRecord> dropped)` — overload; appends the record dropped for capacity, if any. The existing `Add(record)` calls it with `null`.
  - `TrackLog.Expire(double now, List<TrackRecord> removed)` — overload; appends the expired records. Existing `Expire(now)` keeps its signature.
  - `int TrackLog.RemoveWhere(Predicate<TrackRecord> match, List<TrackRecord> removed)` — `removed` may be null.

- [ ] **Step 1: Write failing tests:** `Clear_RemovesLoad` (soak, clear → `HasLoad` false, `TryTakeStep` false); `Add_BeyondCapacity_ReportsDropped` (capacity 2, add 3 → dropped list holds the first); `Expire_ReportsRemoved`; `RemoveWhere_RemovesAndReports` (remove all `Oil` prints from a mixed log; count and list match).
- [ ] **Step 2: Run, expect FAIL.**
- [ ] **Step 3: Implement** the four members.
- [ ] **Step 4: Run all rules fixtures, expect PASS** (existing `FootLoadTests`/`TrackLogTests` unchanged and green).
- [ ] **Step 5: Checkpoint.**

### Task 4: `FireProfile`, `FireField`, fire art and sounds

**Files:**
- Create: `Assets/Scripts/Runtime/Profiles/FireProfile.cs`
- Create: `Assets/Scripts/Runtime/FireField.cs`
- Modify: `Assets/Scripts/Runtime/TrackField.cs` (optional `fire` reference, report oil prints)
- Modify: `Assets/Scripts/Runtime/SubstancePatch.cs` (add `void BurnOut()` — disables the component, its collider and its sprite; the scorch sprites mark the spot)
- Create: `Assets/OSRPrototype/Fire/Flame_0.png` … `Flame_3.png`, `Scorch.png` (+ import settings)
- Create: `Assets/OSRPrototype/Audio/Fire_Ignite_01.wav`, `Fire_Ignite_02.wav`, `Fire_Loop.wav`, `Delver_OnFire_01.wav`
- Create: `Assets/OSRPrototype/Profiles/Fire_Default.asset`

**Interfaces:**
- Consumes: `FireGrid`, `FireSettings`, `FireCellChange` (Task 1); `TrackLog.Add(record, dropped)`, `Expire(now, removed)`, `RemoveWhere` (Task 3).
- Produces:
  - `FireProfile` (`[CreateAssetMenu(menuName = "OSR/Profiles/Fire", fileName = "Fire_")]`) properties: `SpreadDelay`, `BurnRate`, `FuelPerPatchCell`, `FuelPerPrint`, `CatchAmount`, `ExtraPerFootOil`, `StandingDrain`, `MovingDrain`, `FlameFrames` (`Sprite[]`), `FlameFps` (8), `Scorch` (`Sprite`), `FlameMaterial` (`Material`, Sprite-Unlit so flames show in the dark), `LightColor` (1, 0.6, 0.25), `LightIntensity` (1.2), `LightRadius` (2.5), `IgniteSounds` (`AudioClip[]`), `BurningLoop` (`AudioClip`), `LoopFullAtCells` (12), `DelverOnFireSounds` (`AudioClip[]`), `MixerGroup` (`AudioMixerGroup`); `FireSettings Settings => new FireSettings(spreadDelay, burnRate)`.
  - `FireField : MonoBehaviour` serialized: `profile` (`FireProfile`), `oilPatches` (`SubstancePatch[]`), `litMaterial` (`Material`, for scorch), `sortingOrder` (int, default 0: above prints at −1, below characters).
    - `static GridPoint CellOf(Vector2 world)`; `static Vector2 CentreOf(GridPoint cell)`
    - `bool TryIgnite(Vector2 world)`; `bool IsBurningAt(Vector2 world)`; `bool HasFuelAt(Vector2 world)`
    - `void AddPrintFuel(in TrackRecord print)`; `void RemovePrintFuel(in TrackRecord print)`
    - `static double PrintFuel(FireProfile profile, float strength)` = `Math.Max(FuelPerPrint * strength, SpreadDelay * BurnRate)`

- [ ] **Step 1: `FireProfile`** with the Global Constraints defaults as field initializers, tooltips on each number, the missing-profile pattern used by other profiles. Create `Fire_Default.asset` (`ScriptableObject.CreateInstance<FireProfile>()` + `AssetDatabase.CreateAsset` through a one-off Unity MCP command; no editor menu needed), add `"Fire_Default"` to `GymSceneMenu.RequiredProfiles`.

- [ ] **Step 2: Art.** A Python (PIL) script in the scratchpad draws four 16×24 px flame frames (white-hot core → yellow → orange → transparent red tips, each frame a different flicker) and one 16×16 px irregular soot blob (near-black, soft alpha edge). Save into `Assets/OSRPrototype/Fire/`. Import like the track sprites: Sprite (single), 32 PPU, point filter, no compression, pivot bottom-centre for flames, centre for scorch. Assign to `Fire_Default` along with a Sprite-Unlit-Default material for flames.

- [ ] **Step 3: `FireField`.**
  - `Awake`: missing profile → log error, disable. Create `FireGrid(profile.Settings)`. For each active oil patch (`patch.Definition.Kind == SubstanceKind.Oil`), every cell whose centre lies inside the patch collider (`Collider2D.OverlapPoint(CentreOf(cell))`, cells iterated over `collider.bounds`) gets `FuelPerPatchCell`; remember cell → patch(es).
  - `AddPrintFuel`/`RemovePrintFuel` use `PrintFuel(profile, print.Strength)`.
  - `Update`: `grid.Advance(Time.timeAsDouble)`, drain changes into a reused list. `Burning` → show a flame; first ignition in a frame plays one `IgniteSounds` clip via `SoundEffects.PlayRandom`. `Burnt` → hide flame, show scorch (persists, also under a re-lit cell), `track.Log.RemoveWhere(r => r.Substance == Oil && CellOf(r) == cell, null)` (via a `TrackField` reference), and when every cell of a patch is `Burnt` call `patch.BurnOut()`. `None` → hide.
  - Rendering pools (children of the field): flames `SpriteRenderer` with `FlameMaterial`, frame = `(int)(time * FlameFps + cellHash) % frames`, small per-cell scale/x jitter seeded by the cell; scorch `SpriteRenderer` with `litMaterial` at `sortingOrder - 1`, scaled to one cell with ±15° random rotation.
  - Lights: one pooled `Light2D` (Point, `LightColor`, `LightIntensity`, outer radius `LightRadius`) per 2×2 block of cells (`block = floor(cell / 2)`) that has at least one burning cell, positioned at the mean of its burning cells, intensity flickering ±10 % with Perlin noise.
  - Loop sound: one looping `AudioSource` on the field with `BurningLoop`, positioned at the mean of burning cells, volume `min(1, burningCount / LoopFullAtCells)`, stopped at 0 cells.

- [ ] **Step 4: `TrackField` hook.** Add `[SerializeField] private FireField fire;` (optional). `Add` uses `Log.Add(record, dropped)` and, for an `Oil` record, calls `fire?.AddPrintFuel(record)`; dropped/expired `Oil` records call `fire.RemovePrintFuel`. Null `fire` = old behaviour exactly.

- [ ] **Step 5: Sounds** with the `synth-sound` skill: `Fire_Ignite_01/02.wav` (a short soft whoomp of air, 0.6 s), `Fire_Loop.wav` (a seamless 4 s low crackle with random pops), `Delver_OnFire_01.wav` (flare on catching, 0.5 s). Import as other WAVs; assign in `Fire_Default`.

- [ ] **Step 6: Verify compile.** Unity console (`Unity_GetConsoleLogs`) shows no errors; rules fixtures still PASS.

- [ ] **Step 7: Checkpoint.**

### Task 5: `DelverBurning`

**Files:**
- Create: `Assets/Scripts/Controllers/DelverBurning.cs`
- Modify: `Assets/Scripts/Controllers/DelverHands.cs` (hint priority)
- Modify: `Assets/Scripts/Controllers/TrackMaker.cs` (expose foot oil)

**Interfaces:**
- Consumes: `BurnState` (Task 2), `FireField.IsBurningAt`, `TryIgnite` (Task 4), `FootLoad.Clear` (Task 3).
- Produces:
  - `DelverBurning : MonoBehaviour` serialized `field` (`FireField`), `fireProfile` (`FireProfile`), `flame` (`SpriteRenderer`, child of the delver, hidden when not burning); `bool IsBurning`; `event Action<float> BurnTicked` (seconds burned this frame — the future HP hook).
  - `TrackMaker.FootOil(double now)` → `float`: the load's `Strength(now)` when it is `Oil`, else 0; `TrackMaker.ClearFeet()` → `load.Clear()`.
  - `DelverHands.SetUrgentHint(string hint)` — when non-empty it overrides feedback and `GetHint()` in `Update`'s `hud.Show`; also shown while `hold`/`fall` busy.

- [ ] **Step 1: Implement `DelverBurning.Update`**: no `field` or not active → return. If `field.IsBurningAt(body.position)`: `state.Catch(maker.FootOil(now) * ExtraPerFootOil)`, `maker.ClearFeet()`; play `DelverOnFireSounds` on the transition to burning. While burning: distance = `(position - lastPosition).magnitude`, `state.Tick(Time.deltaTime, distance)`, `field.TryIgnite(position)` (a burning delver lights oil underfoot), raise `BurnTicked(Time.deltaTime)`, animate `flame` with the profile frames, `hands.SetUrgentHint("You are on fire! Keep moving!")`. On going out: hide flame, `SetUrgentHint(string.Empty)`. Never touches movement, `DelverHold` or the hands.
- [ ] **Step 2: Verify compile** (console clean).
- [ ] **Step 3: Checkpoint.**

### Task 6: Throwing the lantern and lantern ignition

**Files:**
- Modify: `Assets/InputSystem_Actions.inputactions` (new `Player/Throw`)
- Modify: `Assets/Scripts/Runtime/Profiles/DelverProfile.cs` (`throwRange` 4, `throwFlightTime` 0.35, `throwArcHeight` 0.5, `LanternThrowSounds` `AudioClip[]` defaulting to empty → falls back to set-down sounds on landing)
- Modify: `Assets/Scripts/Controllers/DelverHands.cs`

**Interfaces:**
- Consumes: `FireField.TryIgnite`, `HasFuelAt` (Task 4).
- Produces: `DelverHands` serialized `fire` (`FireField`, optional); `bool LanternInFlight`.

- [ ] **Step 1: Input.** Add action `Throw` (Button) to the `Player` map with bindings `<Mouse>/rightButton` (group `Keyboard&Mouse`) and `<Gamepad>/leftShoulder` (group `Gamepad`). Edit the JSON with a new GUID per entry; keep everything else byte-identical.

- [ ] **Step 2: `DelverHands` throw.** Clone/enable/disable/dispose `throwAction` like `probeAction`. In `Update`, after the lantern toggle: if `throwAction.WasPressedThisFrame()` and `HoldsLantern` and not `LanternInFlight` (mouse ignored while `!aim.Captured`, same rule as probe): target = pointer for mouse, `body.position + aim facing × throwRange` for gamepad; `hit = aim.GetPoleContact(target, throwRange)`; landing = `hit.HitSolid ? hit.Point - dir × 0.2f : hit.Point`. Unparent the lantern into `dungeon`, `HoldsLantern = false`, start a coroutine that moves it over `throwFlightTime` (linear in x/y, `+ sin(πt) × throwArcHeight` on y for the arc look), then sets `LanternInFlight = false`, plays the landing sound and calls `fire?.TryIgnite(landing)`. Lantern pick-up (`ToggleLantern` pick-up branch, pointer offer) is refused while `LanternInFlight`.
  - **Probe with the mouse while the lantern is held:** in the existing probe branch, skip when `HoldsLantern && probeAction.activeControl?.device is Mouse` (the right button is the throw then). `F` still probes.
  - **Reticle:** while `HoldsLantern`, offer `"<RMB>  Throw the lantern"` at `PriorityAmbient` instead of the RMB probe line; the probe line then reads `"<F>  Probe with the pole"` (read the keyboard binding of `probeAction` without the mouse one).
- [ ] **Step 3: Lantern ignition on the floor.** `ToggleLantern` set-down branch calls `fire?.TryIgnite(lantern.position)`. In `Update`, while `!HoldsLantern && !LanternInFlight && fire != null`, call `fire.TryIgnite(lantern.position)` each frame (cheap: one dictionary lookup) so oil that later reaches the lantern's cell lights.
- [ ] **Step 4: Verify compile and input.** Console clean; `Player/Throw` appears in the Input Actions editor.
- [ ] **Step 5: Checkpoint.**

### Task 7: Gym fire station and play check

**Files:**
- Modify: `Assets/Scripts/Editor/GymSceneMenu.cs`
- Create: `Assets/Scripts/Runtime/OilTrailSeed.cs`

**Interfaces:**
- Consumes: everything above.
- Produces: `OilTrailSeed : MonoBehaviour` serialized `field` (`TrackField`), `oil` (`SubstanceDefinition`), `points` (`Vector2[]`, world); in `Start` adds one footprint per point (alternating sides, facing the next point, strength 1, `MadeAt = Time.timeAsDouble`, lifetime from `oil.Profile`).

- [ ] **Step 1: `BuildSubstancePatch` size.** Add an optional `Vector2? size` parameter (default keeps 0.9 × 0.68); the collider takes the size and the sprite's local scale is `2.4 × size / (0.9, 0.68)` per axis.
- [ ] **Step 2: `BuildFireStation(Context context, HashSet<Vector2Int> floor, GameObject player, TrackField tracks)`** called after `BuildZooStation`. Tiles: `AddRect(floor, 162, 14, 190, 23)`, then remove floor tiles `x 176–177, y 19–23` (a wall stub from the north wall). Label `"FIRE\nRMB: throw the lantern\nRun to put yourself out"` at `Tiles(166, 22.6f)`. Oil pool A centred at `Tiles(167.5f, 17.5f)` size 2 × 2 world units; pool B at `Tiles(183.5f, 17.5f)` size 2 × 2; pool C behind the wall stub at `Tiles(179.5f, 21f)` size 1.5 × 1 (throw over the stub, or hit it). An `OilTrailSeed` with points every 0.36 u from the east edge of A to the west edge of B along y = `Tiles(…, 17.25f)`, with a gentle diagonal kink mid-way (proves diagonal spread). Open floor south (`y 14–16`) for the player's own trails. `BuildTracksStation` must return its `TrackField` (change its signature) to pass it here.
- [ ] **Step 3: Wiring.** `FireField` child `"Fire Field"` with `profile = Fire_Default`, `oilPatches` = the three pools **plus** the Zoo's `"Spilled Oil"` patch (find it under the Zoo station), `litMaterial = context.LitMaterial`, track reference. `TrackField.fire` = it. `DelverHands.fire` = it. `DelverBurning` on the player (add if missing) with `field`, `fireProfile`, and a child `"On Fire"` `SpriteRenderer` (unlit flame material, above the delver's sorting order, disabled).
- [ ] **Step 4: Rebuild** via **OSR → Rebuild Gym Stations** (Unity MCP), console clean, save the scene.
- [ ] **Step 5: Run the EditMode tests in Unity** (Test Runner via MCP): all rules fixtures PASS.
- [ ] **Step 6: Play check in Gym** (Play Mode via MCP; `runInBackground` must be on) — walk to the fire bay and confirm, with screenshots:
  1. Throw at pool A: it lights; fire creeps through the pool in ~1 s and runs along the seeded fuse (incl. the kink) to pool B, which lights. Pools burn ~8 s, leave scorch, stop soaking feet.
  2. Throw at the wall stub from up close: the lantern lands on the near side.
  3. Walk through pool B (before lighting it), walk out onto open floor, set the lantern down (Q) at the end of the trail: the trail lights back toward the pool; the delver standing on oil catches fire.
  4. On fire: standing ≈ 8 s, running ≈ 2 s; HUD shows the urgent hint; movement unchanged.
  5. With the lantern held, RMB never probes; `F` probes. After the lantern is down, RMB probes again.
  6. Rest of the Gym (tracks, tripwire, doors) behaves as before; OSRPrototype scene plays with no errors (no `FireField` there).
- [ ] **Step 7: Update `CLAUDE.md`** "Current Prototype" with a short **Fire** bullet (FireGrid/BurnState rules, FireField, DelverBurning, lantern throw on RMB, `Fire_Default`, the Gym fire bay) and mention `Player/Throw` in the Input line.
- [ ] **Step 8: Checkpoint** — list all files touched in the whole plan for the owner; do not commit.
