# The lantern at the bend

Three static directions for the same overhead encounter. The single light reveals a chain, a pressure plate, worn bedrock and a few coins through a gap. The diagonal shadow at the corner conceals most of the chest. Keep the floor continuous across tile boundaries. The four-point plate should stand out by its regular cut and recessed mark.

[Ink engraving](01-ink.png) · [Limited-palette pixel art](02-pixel.png) · [Painted colour](03-painted.png)

These are concept illustrations based on a visibility blockout. Their shadows and highlights are illustrative. None of the images is a screenshot of a running Unity shader.

## Material studies

| Object | Base colour with alpha | Tangent normal (+Y) | Static comparison |
| --- | --- | --- | --- |
| Stone pressure plate | [Albedo](plate-albedo.png) | [Normal](plate-normal.png) | [Lighting](plate-light.png) |
| Iron wall ring | [Albedo](iron-albedo.png) | [Normal](iron-normal.png) | [Lighting](iron-light.png) |

Each 384 × 384 pair shares a footprint and centre. The preview columns move a point light from left to right. The upper row maps shading to ink hatching, the lower row to stepped colours. These offline samples use the same surface normals for both styles. They demonstrate local relief only.

## Painted delver in Unity

Open `OSRPrototype`, `Gym` or `MegadungeonPlay` and enter Play mode. Scroll to inspect the stitched hood and the separate arm and leg segments. Pick up the pole to see the right hand reach towards the probe point. Use **OSR → Preview Knockdown** to run a full knockdown and recovery in place. This uses the same timed movement and interaction lock as a hit in the Gym. The preview does not save scene changes.

[Lantern chamber](unity/chamber.png) · [Outer arcade](unity/arcade.png) · [Walking and recovery](unity/delver.mp4) · [Standing](unity/standing.png) · [Prone](unity/prone.png)

These are Play mode camera captures from `OSRPrototype` at a closer zoom, without the screen-space HUD. A test driver supplies motion, aim and the knockdown trigger. The game animates the delver in the XY plane with an orthographic camera looking straight down. The collision body stays upright while the visual joints bend.

The painted sprites live in `Assets/OSRPrototype/Painted`. Materials use the secondary texture named `_NormalMap` and the lantern uses Accurate normal mapping. A colour cookie shifts the light from gold to violet. The floor samples an 11 × 11 section of continuous rock across the existing collision grid. The lantern flickers subtly while the existing shadow casters determine which surfaces receive light.

## Wall art and collision

The wall tile selects the painted face from the adjacent floor cells. Narrow partitions have two carved sides. The northern outer rim carries the taller arcade, and the other outer edges use weathered coping stones. Corners and intersections use square pier caps. Rings, chains, cobwebs, rubble and contact shadows come from a local pool of lit sprites. They have no colliders.

Keep the rectangular physics outlines on the `Face` and `Course` sprites in `Arcade.png`. Each strip is shorter than it is wide and is scaled to fill one square cell. The sprite outline scales with the artwork. A grid collider on those strips would project into the corridor. Check both wall orientations, a corner and a partition after re-slicing the atlas. The expected distance from a cell centre to its edge is 0.25 world units, allowing for the composite collider's extrusion.

## Lantern lighting comparison

[Previous chamber](unity/before-light.png) · [Current chamber](unity/chamber.png) · [Painted reference](03-painted.png)

The two chamber captures share the same camera position and zoom. Compare the lower coping, the cutouts in the partition and the shadows under the chain and bones. The reference illustrates the target palette and depth. Its layout differs from the playable room.

`LanternStone.mat` uses the normal map and the direction to the lantern to pick out warm facets. Adjust **Warm edge response** to tune the highlights. Both the base colour and the highlights depend on URP lighting and the visibility tint on the wall. With no light reaching a surface, it stays black. `LanternFloor.mat` uses the continuous floor variant of that shader to separate warm brush strokes from cooler cracks. The small shadows under loose objects are offset silhouettes driven by the lantern position. The walls and doors use shadow casters.

[Chapel and crypt](unity/crypt.png) · [Burning oil](unity/fire.png)

These two Play mode captures show test stations in `Gym`. The labels are part of the test scene. The `Heirlooms` and `Mechanisms` atlases cover furniture, door details and interactive objects. `Embers` contains twelve flame frames and the floor decals. Keep the secondary normal maps aligned when changing sprite rectangles. Flame frames have their pivots at the base of the fire.
