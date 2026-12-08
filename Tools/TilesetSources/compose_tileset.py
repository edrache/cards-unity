"""Build the 256x448 tileset from an AI-painted wall strip (gen_strip.png) and floor slabs (gen1.png).

The strip is 4 segments of 64 tile-px; in every segment both stone rows have mortar joints at
local x = 0, 12, 52, 64, so the parts [0,12), [12,52), [52,64) are made of whole stones.
Wall art faces north: End connects N; Straight N+S; Corner N+E; Junction N+E+W; Cross all.

Usage (from the repository root):
    python3 Tools/TilesetSources/compose_tileset.py [output.png] [preview_dir]
Defaults: Assets/OSRPrototype/Tiles/OSRDungeonTileset.png, no previews.
Requires Pillow and numpy.
"""
import os
import random
import sys

import numpy as np
from PIL import Image

S = os.path.dirname(os.path.abspath(__file__)) + "/"
OUT = sys.argv[1] if len(sys.argv) > 1 else "Assets/OSRPrototype/Tiles/OSRDungeonTileset.png"
PREVIEW = sys.argv[2].rstrip("/") + "/" if len(sys.argv) > 2 else None
T = 64

strip = Image.open(S + "gen_strip.png").convert("RGB").resize((256, 64), Image.LANCZOS)
# The painted strip is much lighter than the reference walls; pull stones down to ~(100,94,110).
strip = Image.fromarray(np.clip(np.asarray(strip).astype(float) * np.array([100 / 147, 94 / 140, 110 / 155]), 0, 255).astype(np.uint8))
bands = [strip.crop((s * T, 12, s * T + T, 52)) for s in range(4)]  # 64x40 each, E-W


def vertical(band):
    """40x64 N-S band."""
    return band.rotate(90, expand=True)


def make(shape, v):
    h = bands[v % 4]
    vb = vertical(bands[(v + 1) % 4])
    c = Image.new("RGB", (T, T), (255, 0, 255))
    if shape == "Masonry":
        c.paste(h.crop((12, 0, 52, 40)), (12, 12))
    elif shape == "End":
        c.paste(vb.crop((0, 0, 40, 52)), (12, 0))
    elif shape == "Straight":
        c.paste(vb, (12, 0))
    elif shape == "Corner":
        c.paste(h.crop((12, 0, 64, 40)), (12, 12))
        c.paste(vb.crop((0, 0, 40, 12)), (12, 0))
    elif shape == "Junction":
        c.paste(h, (0, 12))
        c.paste(vb.crop((0, 0, 40, 12)), (12, 0))
    elif shape == "Cross":
        c.paste(h, (0, 12))
        c.paste(vb.crop((0, 0, 40, 12)), (12, 0))
        c.paste(vb.crop((0, 52, 40, 64)), (12, 52))
    return on_floor(c, v)


def on_floor(c, v):
    """Seat the wall on a floor slab with a soft, rotation-neutral contact shadow."""
    from PIL import ImageFilter
    a = np.asarray(c).astype(float)
    mask = ~((a[..., 0] == 255) & (a[..., 1] == 0) & (a[..., 2] == 255))
    shadow = np.asarray(Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3))).astype(float) / 255
    fl = np.asarray(FLOORS[v % 4]).astype(float) * (1 - 0.6 * shadow[..., None])
    out = np.where(mask[..., None], a, fl)
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))


def floor_tiles():
    src = Image.open(S + "gen1.png").convert("RGB")
    cols = [(0, 372), (387, 761), (775, 1149), (1163, 1536)]
    out = []
    for x0, x1 in cols:
        a = np.asarray(src.crop((x0, 2376, x1, 2748)).resize((T, T), Image.LANCZOS)).astype(float)
        a = (a - a.mean()) * 1.25 + a.mean()
        out.append(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)))
    return out


FLOORS = floor_tiles()
ROWS = ["Cross", "Junction", "Corner", "Straight", "End", "Masonry"]
tiles = {name: [make(name, v + r) for v in range(4)] for r, name in enumerate(ROWS)}
tiles["Flagstone"] = FLOORS

sheet = Image.new("RGB", (4 * T, 7 * T))
for r, name in enumerate(ROWS + ["Flagstone"]):
    for c, t in enumerate(tiles[name]):
        sheet.paste(t, (c * T, r * T))
sheet.save(OUT)
if PREVIEW is None:
    sys.exit(0)
sheet.resize((512, 896), Image.NEAREST).save(PREVIEW + "tileset_x2.png")

N, E, SO, W = 1, 2, 4, 8
FORMS = [("Masonry", 0), ("End", 0), ("End", 1), ("Corner", 0), ("End", 2), ("Straight", 0), ("Corner", 1), ("Junction", 1),
         ("End", 3), ("Corner", 3), ("Straight", 1), ("Junction", 0), ("Corner", 2), ("Junction", 3), ("Junction", 2), ("Cross", 0)]
# Walls as the generator derives them: every empty cell 8-adjacent to floor.
ROOMS = [
    "................",
    ".#####.#######..",
    ".#####.#######..",
    ".#####.#######..",
    ".#####+#######..",
    ".#####.#######..",
    "...+.......+....",
    ".#############..",
    ".#############..",
    "................",
]
H, Wd = len(ROOMS), len(ROOMS[0])
floor = {(x, y) for y in range(H) for x in range(Wd) if ROOMS[y][x] in "#+"}
wall = {(x + dx, y + dy) for (x, y) in floor for dx in (-1, 0, 1) for dy in (-1, 0, 1)} - floor
prev = Image.new("RGB", (Wd * T, H * T), (8, 8, 12))
rng = random.Random(7)
for y in range(H):
    for x in range(Wd):
        if (x, y) in floor:
            prev.paste(rng.choice(tiles["Flagstone"]), (x * T, y * T))
        elif (x, y) in wall:
            m = 0
            for bit, (dx, dy) in ((N, (0, -1)), (E, (1, 0)), (SO, (0, 1)), (W, (-1, 0))):
                if (x + dx, y + dy) in wall:
                    m |= bit
            shape, turns = FORMS[m]
            prev.paste(rng.choice(tiles[shape]).rotate(-90 * turns), (x * T, y * T))
prev.save(PREVIEW + "preview_map.png")
