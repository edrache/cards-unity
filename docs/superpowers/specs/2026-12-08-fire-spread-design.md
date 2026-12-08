# Fire Spread on Oil — Design

Status: approved by the owner (2026-12-08). Numbers are playtest hypotheses.

## Intent

Fire is both a **threat** and a **tool**. The first increment is fire spreading over oil: a pool of oil can be lit with the lantern, flames creep across it, run along a trail of oil prints like a fuse, and set the delver alight if they step in. Later increments add enemies catching fire, health damage, and other fuels (firedamp gas from trap 6, wood, barrels).

It follows the "read the environment" pillar: the player sees the oil (only in light), predicts where fire will go, and uses that — to block a passage, to light a far room, later to burn enemies — or gets caught by it.

## Goals (this increment)

- Oil patches and oil prints hold fuel; fire spreads from burning fuel to neighbouring fuel and burns out.
- The player can throw the lantern (right mouse button) to light oil from a distance or to light a far spot, and can light oil by accident by setting the lantern down on it.
- A trail of oil prints carries fire like a fuse, so the player can lay a fuse by walking out of a pool.
- The delver catches fire when touching a burning cell, keeps full control, and puts the fire out faster by moving. (Owner's decision.)
- Fire lights its surroundings (it is a light source in the dark dungeon).
- Burning raises an event that a future health system hooks into; no damage now. (Owner: HP comes later.)
- A Gym station shows all of the above.

## Non-goals

- Health, damage, death from fire (HP system is a later increment).
- Enemies and enemies catching fire.
- Throwing a torch or anything other than the lantern; the lantern breaking; other fuels (gas, wood, barrels, furniture); smoke; fire spreading over a plain floor.
- Patches in generated dungeons (MegadungeonPlay); the Gym only.
- Saving fire state.

## Anti-goals

- Fire whose path the player cannot predict from what they saw (random spread, invisible fuel). Spread is deterministic from fuel and timing.
- Fire that knocks the delver down or takes control away. (Owner: the delver can run to put it out.)
- A separate visual-only fire that rules and future AI cannot query.

## Approaches considered

1. **Fuel grid on tiles (picked by the owner).** A pure C# `FireGrid` over 0.5-unit cells: each cell has fuel and a state. Patches and prints write fuel into cells; burning cells ignite neighbours after a delay and burn out. Creeping spread and fuses come naturally; later fuels plug in as more fuel sources. Costs more up front.
2. Burning patches as objects: a patch burns as a whole and ignites overlapping flammables. Quick, but a pool lights all at once, prints as a fuse do not fit, every new fuel is a special case.
3. A purely visual effect (particles) with a growing collider. Rejected: no predictable rules.

## Rules (pure C#, `OsrDungeon.Rules`, `noEngineReferences`)

`FireGrid` in `Assets/Scripts/Rules/FireGrid.cs`. Works in cell coordinates (`int x, int y`); converting world positions to cells (cell size 0.5) is the runtime's job. Time is world seconds as `double`.

- **Cell state:** `Fresh` (has fuel, not burning), `Burning`, `Burnt`. Cells with no fuel are not stored (sparse dictionary).
- **Fuel:** a float amount per cell. `AddFuel(cell, amount)` adds to a `Fresh` cell (creating it), adds to a `Burning` cell's remaining fuel, and turns a `Burnt` cell back to `Fresh` with that fuel (fresh oil on a scorched floor burns again). (Assistant's call.)
- **Ignite:** `Ignite(cell, now)` starts burning a `Fresh` cell; returns whether it did. A cell without fuel cannot be ignited.
- **Burning:** a burning cell consumes fuel at a fixed rate (`burnRate` fuel per second). When fuel reaches zero it becomes `Burnt`.
- **Spread:** a cell that has burned for `spreadDelay` seconds ignites its 8-neighbours that are `Fresh`. Diagonal spread is needed because a walked trail of prints (stride 0.36, cells 0.5) often lands in cells that touch only at a corner; orthogonal-only spread would break player-made fuses. (Assistant's call after the builder check.) Spread is checked in `Advance(now)`, which processes ignitions in time order so the result does not depend on frame rate: a fuse of N cells takes about N × `spreadDelay` regardless of how often `Advance` is called.
- **Queries:** `IsBurning(cell)`, `StateOf(cell)`, `FuelAt(cell)`, `BurningCells` (for rendering), and events/lists of cells that changed state since the last call (for the runtime to react: remove patches and prints, update sprites).
- **Settings:** a plain `FireSettings` struct (`spreadDelay`, `burnRate`) passed in; the rules do not know where the numbers come from.
- Tests in `Assets/Scripts/Tests/EditMode/Rules/` (the existing rules tests asmdef): ignition needs fuel; spread along a line takes N × delay and is frame-rate independent (one big `Advance` equals many small ones); diagonal spread works (a diagonal print trail burns end to end); burn-out time = fuel / rate; adding fuel to burning/burnt cells; a gap of one empty cell stops the fire.

## Burning creature (pure C#)

`BurnState` in `Assets/Scripts/Rules/BurnState.cs`:

- `Catch(extra)` sets the creature alight with a burn meter of `catchAmount` (+ `extra`, used for oil on the feet). Catching again while burning refills to at least that amount, it does not stack beyond it.
- `Tick(dt, distanceMoved)` drains the meter by `standingDrain × dt + movingDrain × distanceMoved`. Standing still the fire lasts long; running puts it out in a couple of seconds. (Owner's decision: running puts the fire out.)
- `IsBurning`, `Meter`.
- Tests: drains slower standing than moving; reaches zero and stops; re-catching refills.

## Runtime (Assembly-CSharp)

- **`FireProfile`** (ScriptableObject in `Runtime/Profiles/`, asset `Fire_Default` in `Assets/OSRPrototype/Profiles/`, added to `RequiredProfiles`). Holds every number and the shared art and sounds:
  - spread delay (0.25 s), burn rate (1 fuel/s), fuel per patch cell (8 → a pool cell burns ~8 s), fuel per oil print (0.6 → a fuse cell flickers ~0.6 s, long enough to pass on), cell size (0.5);
  - burning creature: catch amount, extra amount per unit of oil load on the feet, standing drain, moving drain (tuned so standing burns ~8 s and running ~2 s);
  - light: colour, intensity, radius, how many cells share one `Light2D` (see Rendering);
  - flame sprite frames, scorch sprite, ignite sounds, burning loop sound, delver-on-fire sounds, mixer group.
- **`FireField`** (one per scene, like `TrackField`; wired by serialized reference, no singleton). Owns the `FireGrid`, calls `Advance(Time.timeAsDouble)` each frame, and:
  - **Fuel from patches:** on start, every `SubstancePatch` whose definition is `Oil` (patches register themselves with the field through a serialized reference, or the field is given the list by the builder; builder's call) writes `fuelPerPatchCell` into each cell its collider covers.
  - **Fuel from prints:** `TrackField` tells the field when an oil print is added (one call in `TrackField.Add`), and the field adds `fuelPerPrint × strength` to that print's cell, but never less than enough to burn for `spreadDelay` (so a faint print still passes the fire on). When a print expires or is dropped because the log is full, its fuel is removed from its cell if the cell is still `Fresh`, so there is never fuel the player cannot see (anti-goal). The grid therefore needs `RemoveFuel(cell, amount)`. (Assistant's calls after the builder check.)
  - **Burnt-out effects:** when every cell of an oil patch is `Burnt`, the patch is disabled (it stops soaking feet; the scorch stays). (Assistant's call: the oil is used up.) When a cell burns, oil prints in that cell are removed from the `TrackLog` (needs a small `TrackLog.RemoveWhere` / remove-in-cell addition, tested).
  - **Queries for others:** `IsBurningAt(worldPosition)`, `TryIgnite(worldPosition)`, `HasFuelAt(worldPosition)`.
- **Rendering:** pooled lit `SpriteRenderer`s, one animated flame per burning cell (frames from the profile, random start frame), and a scorch sprite on `Burnt` cells (stays for the session). Light: one URP `Light2D` per cluster of burning cells rather than per cell (cost); builder's choice of clustering (e.g. a light per 2×2 block of burning cells, pooled). Sorting: above patches and prints, below characters; flames on a burning creature above the creature.
- **Throwing the lantern (owner's decision: right mouse button):** while the delver holds the lantern, the right mouse button throws it at the pointer, up to `throwRange` (4 world units, in `DelverProfile`). It flies in a short arc (visual only) and stops early at a wall (`Physics2D.Linecast` against the same layers the pole uses). On landing it becomes a lantern on the floor, exactly as if set down there: it keeps burning, keeps lighting, and is picked up the usual way. Throwing without oil is allowed and useful: it lights a far corner. The lantern does not break. (Breaking is a later idea.)
  - **Input:** a new action `Player/Throw` bound to `<Mouse>/rightButton` (and a gamepad button, builder's choice). `Player/Probe` keeps `F` and its right-button binding, but while the lantern is held the right button means throw, so the pole is probed with `F` (or with the right button once the lantern is down). (Owner picked this over "throw only over oil".) The reticle shows "`<Throw>` Throw the lantern" while the lantern is held, and "Probe" hints use the `F` binding then.
  - **Gamepad (no pointer):** the throw goes along the aim direction to full range (or the wall).
  - **Ignition:** a lantern landing on a cell with fuel ignites it.
- **A lantern on the floor:** a lantern set down (Q) on a cell with fuel ignites it at once (the accident; the delver stands on that cell, so they catch fire and must run). Oil that later reaches the cell of a lantern already on the floor (a new print, a refuelled burnt cell) is ignited too, because the lantern is an open flame. Fire reaching the lantern does nothing to the lantern itself in this increment. (Assistant's call.)
- Lighting does not use up lantern burn time. (Assistant's call.)
- **Burning delver (`DelverBurning`, new controller on the delver):** each frame, if the delver's position is on a burning cell, it catches fire (extra from its `TrackMaker` oil load, which is then cleared: the oil on the feet burns off). While burning it ticks `BurnState` with the distance moved, ignites any fuel cell it stands on (a burning delver lights oil it walks through), shows a flame sprite on the delver, plays the burning sound, and raises `BurnTicked(float seconds)` for the future HP system. The HUD shows "You are on fire — keep moving!" via `ExpeditionHud` hints. Movement is unchanged.
- **Sound:** ignite (whoosh), burning loop on `FireField` (volume by number of burning cells, or a few positional sources; builder's call), delver-on-fire cry/flare. Played through `SoundEffects.PlayRandom` where one-shot.

## Art and sound sources

- Start with free assets: a short flame animation (4–6 frames, 32 px, drawn by a small script like the print sprites) and a scorch blob; sounds synthesized with the `synth-sound` skill.
- Optional paid upgrade, only with the owner's consent: ElevenLabs for the fire loop and ignite/flare (about 4 calls), fal.ai for a flame sprite sheet (1–2 calls).

## Gym station

`BuildFireStation` in `GymSceneMenu`, in the "NEXT ELEMENT" bay (which moves further east):

- A pool of oil (several cells), a printed oil trail from it leading to a second pool a few metres away (a ready-made fuse, made of `TrackRecord`s added at start so it does not depend on walking), and open floor for the player to lay their own trail from the first pool.
- A label explaining the controls.
- Creates `FireField`, wires it to `TrackField`, the oil patches, `DelverHands` and `DelverBurning`, assigns `Fire_Default`. A wall section stands between the start and the second pool so throwing over a distance, and a throw stopped by a wall, can both be tried. The delver starts with the lantern as in the rest of the Gym.

Prefilled fuse note: the trail's prints have a 1200 s lifetime like other oil prints, so it stays for a long Gym session.

## Builder-check decisions (assistant's calls)

- **Gym bay:** there is no free "NEXT ELEMENT" bay any more (Tracks x 63–97, Zoo x 98–161). The fire station gets a new bay east of the Zoo (x 162+).
- **Grid alignment:** cell = floor(world / 0.5), origin at world zero, matching Gym tiles. A patch covers a cell when the cell centre lies inside its collider. `BuildSubstancePatch` gets a size parameter so a pool can span several cells. The builder hands `FireField` the list of oil patches.
- **Oil on feet:** add a tested `FootLoad.Clear()`; the extra burn amount uses `Strength(now)`. Standing in a burning pool keeps re-soaking and re-catching, so the meter stays full there; that is intended (get out of the fire).
- **Prints:** add a tested `TrackLog.RemoveWhere(Predicate)`; `TrackField` reports dropped and expired oil prints to `FireField`.
- **HUD:** `DelverBurning` passes its hint through `DelverHands` as a new highest-priority hint; it does not call `hud.Show` itself.
- **Rescorching:** a burnt cell given fresh oil keeps its scorch sprite under the new flame.
- **Optional wiring:** every fire reference is null-safe, so OSRPrototype and MegadungeonPlay run unchanged.
- **Changed cells:** `FireGrid` reports them as a list drained on read, not C# events.
- **Art and sound:** free (sprite script and `synth-sound`) unless the owner approves the paid option.

## Left to the builder

- Patch registration mechanism, `Light2D` clustering, burning loop sound strategy.
- Exact flame frames and colours.
