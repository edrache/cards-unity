# Tileset sources

Sources for `Assets/OSRPrototype/Tiles/OSRDungeonTileset.png` (256x448, 4 columns x 7 rows of
64 px tiles, imported at 128 pixels per unit). This folder is outside `Assets/` so Unity does not
import it.

## Files

- `gen_strip.png`: AI-painted horizontal stone wall strip (fal.ai `fal-ai/nano-banana-pro/edit`,
  aspect 4:1, 2K). Painted over `tmpl_strip.png` with the dungeon concept art as style reference.
  The template puts vertical mortar joints at local x = 0, 12, 52, 64 in every 64 px segment, so the
  script can cut wall parts without splitting stones.
- `tmpl_strip.png`: stone layout blueprint used as input for `gen_strip.png`.
- `gen1.png`: earlier fal.ai tileset attempt; only its bottom row (floor slabs) is used.
- `compose_tileset.py`: builds the tileset from the two generated images.

## Rebuilding

Requires Python 3 with Pillow and numpy. From the repository root:

```bash
python3 Tools/TilesetSources/compose_tileset.py
```

Optional arguments: output path, then a folder for previews (`tileset_x2.png` and
`preview_map.png`, a test map laid out with the same neighbour and rotation rules as
`DungeonTerrainTile`).

Tunable values in the script: the wall colour scale applied to the strip, the floor contrast
(`1.25`), the contact shadow strength (`0.6`) and blur radius (`3`).

## Sheet layout

Rows from the top: Cross, Junction, Corner, Straight, End, Masonry (isolated block), Flagstone.
Wall art faces north (End connects N, Straight N+S, Corner N+E, Junction N+E+W); `DungeonTerrainTile`
rotates it for the other orientations. Slices live in the texture's `.meta`; keep the sheet size
and grid unchanged so sprite IDs and tile references stay valid.

## Prompt used for `gen_strip.png`

Image 1 (style reference) was the concept screen, image 2 was `tmpl_strip.png`:

> Image 1 is the style reference: a top-down 2D dungeon game with grey-lavender stone block walls,
> soft painterly pixel-art look, matte (not glossy) stone, subtle bevel highlight on the top edge of
> each stone, darker lower edge, dark mortar, a few hairline cracks and small moss tufts in the
> mortar. Image 2 is a precise layout blueprint of a long horizontal stone wall seen strictly from
> above: the light grey rounded rectangles are individual stones, the darker grey lines between them
> are mortar, the near-black bands above and below are empty. Repaint image 2 in the style of image 1
> keeping EXACTLY the same stones: same count, same positions, same sizes, same mortar lines. Do not
> add, merge or subdivide stones, and keep every vertical mortar joint exactly where it is. Give each
> stone matte texture, chipped edges, slight colour variation; add a few cracks and small moss tufts
> in the mortar. Keep the empty bands a flat uniform very dark navy #181822 with no texture.
> Orthographic top-down, no perspective, no floor, no characters, no text, no frame, even neutral
> lighting.
