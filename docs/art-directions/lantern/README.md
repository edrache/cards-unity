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

[Walking and recovery](unity/delver.mp4) · [Standing](unity/standing.png) · [Prone](unity/prone.png)

These are Play mode camera captures from `OSRPrototype` at a closer zoom, without the screen-space HUD. A test driver supplies motion, aim and the knockdown trigger. The game animates the delver in the XY plane with an orthographic camera looking straight down. The collision body stays upright while the visual joints bend.

The painted sprites live in `Assets/OSRPrototype/Painted`. Materials use the secondary texture named `_NormalMap` and the lantern uses Accurate normal mapping. A colour cookie shifts the light from gold to violet. The floor samples an 11 × 11 section of continuous rock across the existing collision grid. Wall pieces rotate to expose their carved edges on both sides. Floor details use a local sprite pool and the dungeon seed. They have no colliders or gameplay effects.
