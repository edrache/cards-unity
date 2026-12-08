# Substance Tracks — Design

Status: approved by the owner (2026-12-08). Numbers are playtest hypotheses.

## Intent

Patches of substances (blood, water, chalk, oil, mud) lie on dungeon floors. Any creature that walks through one carries it on its feet for a while and leaves prints behind it, and those prints stay on the floor for a while. Each substance has its own two durations: how long it stays on the feet and how long its prints last.

The point is **information that works in both directions**:

- the player tracks monsters by their prints;
- monsters (later) track the player the same way;
- an object dragged across a patch leaves a smear, so the player can sometimes work out what happened in a room.

This follows the game's "read the environment" pillar (GAME_DESIGN.md). Substance effects (slippery oil and so on) come later and are out of scope.

## Goals (this increment)

- The delver leaves prints after stepping in any of five substances in the Gym.
- A print tells the reader three things: **direction** (the print points where the maker **faces**, not where it moves, so walking backwards or sideways leaves a misleading trail that can fool pursuers; owner's decision 2026-12-08; creatures without a facing transform use the direction of travel), **who** (foot kind decides the shape; only the delver's boot exists now), and **how long ago** (prints fade with age).
- Prints are only visible in light: they are lit sprites, so they are black outside the lantern's `Light2D`, like the floor.
- The carried substance wears off with each step, so prints get fainter until they stop. That lets the reader guess where the creature stepped in.
- Prints are **world records**, not just pictures. The pure rule code is the single source of truth, and future monster AI queries it ("the freshest delver print near here").
- The data model already supports any maker (not only the player) and a drag smear shape.

## Non-goals

- Monsters, AI tracking and pushable objects. Smears get an emitter when a pushable object exists, in a separate increment.
- Substance effects: slipping, a burning oil trail, scent.
- Placing patches in generated dungeons (MegadungeonPlay). Patches are hand-placed in the Gym only.
- Patches running out, spreading, or washing one another away.
- Saving or persisting prints.

## Anti-goals

- Prints readable in the dark. That would remove the light cost of tracking.
- Prints that do not say direction or age. Tracking would become guessing.
- A separate visual-only store of prints that AI cannot query.

## Approaches considered

1. **One pooled sprite per print** over a pure C# record log. **Picked.** It is the simplest. The record is the single truth for both rendering and future AI, and lighting comes free from the lit sprite material. Its limit is roughly 1000 live prints, which is plenty for the prototype.
2. Prints painted into a floor overlay texture. It scales to tens of thousands of prints, but fading each print at its own rate needs a custom shader, and the AI record must be kept separately anyway. Swappable for (1)'s rendering later without touching the rules.
3. One particle system per substance. It has built-in fading, but needs a parallel AI record and handles minutes-long lifetimes and selective removal poorly.

## Substances (hypotheses)

| Substance | Colour | Steps on feet | Max time on feet | Print lifetime |
| --- | --- | --- | --- | --- |
| Water | dark wet grey-blue, low alpha | 6 | 20 s | 45 s (dries) |
| Blood | dark red | 14 | 120 s | 900 s |
| Chalk | off-white | 10 | 300 s | 600 s |
| Oil | near-black, glossy | 20 | 300 s | 1200 s |
| Mud | brown | 12 | 180 s | 900 s |

- **Steps on feet:** the number of prints a full load produces. Each print uses one step.
- **Max time on feet:** the substance dries or wears off even when standing still.
- **Print strength** = the lower of the remaining step share and the remaining time share. Either way the trail fades out instead of stopping abruptly; a delver who waits before walking on leaves fainter prints. (Assistant's call.)
- **Print lifetime:** world seconds until the print is gone. Opacity falls linearly with age from its initial strength to zero, so an older print looks fainter.
- Mud is added as the fifth substance; the owner listed "and others". (Assistant's call.)

## Rules (pure C#, `OsrDungeon.Rules`, `noEngineReferences`)

- `SubstanceKind` enum and a plain `SubstanceProfile` (steps on feet, max time on feet, print lifetime). The rules receive profiles; they do not know where the numbers come from.
- `FootLoad`: what one maker carries. `Soak(kind, now)` fills a full load and **replaces** any other substance (the latest patch wins). `TakeStep(now)` returns the strength for the next print, or none when empty or dried, and uses one step. Calling `Soak` every step while standing in the patch keeps it full, so prints made inside a patch are full strength.
- `TrackLog`: the records. A record holds position (x, y as floats), direction angle, substance, maker id (int), foot kind (enum: `Boot` now; `Claw` and others later), shape (`Footprint`, `Smear`), side (left/right, for footprints), time made, and initial strength.
  - `Add(record)`; `Opacity(record, now)`; `Expire(now)` removes prints whose lifetime is over.
  - A cap of 1000 records; when full, the oldest is dropped.
  - `Near(x, y, radius, now)` returns the live records in range, newest first. This is the query future AI uses. It is not used by gameplay yet, but it is tested.
- Time is world time in seconds as `double` (`Time.timeAsDouble` at runtime).
- Tests in `Assets/Scripts/Tests/EditMode/Rules/` cover load depletion by steps and by time, replacement by a new substance, print fading and expiry, the cap, and `Near` ordering and range.

## Runtime (Assembly-CSharp)

- `SubstanceDefinition` (ScriptableObject, one asset per substance in `Assets/OSRPrototype/Substances/`): kind, colour, steps on feet, max time on feet, print lifetime, with the table's values as defaults. It builds the pure `SubstanceProfile`. The owner tunes values in the Inspector without code changes. (Assistant's call.) The Gym rebuild creates the five assets if missing and never overwrites existing values.

- `SubstancePatch` (MonoBehaviour on a patch with a trigger `Collider2D` and a lit `SpriteRenderer`): references its `SubstanceDefinition` and tints itself with its colour. Patches are permanent.
- `TrackMaker` (MonoBehaviour on any creature; the delver now). It has a foot kind, a stride length (default 0.36 world units, matching `DelverGait.stepLength`) and a side offset for left/right feet.
  - It measures distance travelled itself, so it does not depend on `DelverGait` (monsters will not have it).
  - Every stride it asks its `FootLoad` for a step, alternates the foot side, and adds a record facing the movement direction.
  - While it overlaps a patch it soaks every stride (it finds patches through trigger enter/exit, tracking a set of overlapped patches).
- `TrackField` (one per scene, wired by serialized reference): owns the `TrackLog`, expires old prints, and syncs a pool of lit `SpriteRenderer`s. Each frame it sets each sprite's position, rotation, side-mirrored sprite, substance colour and alpha = opacity. `TrackMaker`s reference it through a serialized field, with no singleton.
- Sorting: patches just above the floor tiles, prints above patches, characters above both.

## Art

- One white pixel-art boot print (left; the right one is mirrored), one smear sprite for later, and one irregular patch blob. They are tinted per substance at runtime.
- 32-pixel style, point filtering, drawn by a small script (free). Paid generation is not needed for sprites this simple.

## Gym station

- It uses the free bay at the east end of the aisle (tiles 63–76 × 14–21; the tripwire took the old bay), widened east for walking room: five patches in a row, one per substance, each with a label showing the name and its numbers. There is open floor beyond them for walking trails.
- `BuildTracksStation` in `GymSceneMenu` creates the patches, a `TrackField` and a `TrackMaker` on the delver, and wires them; then the Gym is rebuilt. The "NEXT ELEMENT" bay moves further east.

## Left to the builder

- Exact sprite shapes and colours, the pool's growth strategy, and how `Expire` is scheduled (every frame or less often).
- Whether `TrackField` hides sprites below a minimum alpha.
