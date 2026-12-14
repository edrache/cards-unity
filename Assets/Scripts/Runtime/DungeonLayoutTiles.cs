using OsrDungeon.Generation;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    internal sealed class DungeonLayoutTiles
    {
        private readonly GameObject root;
        private readonly Tilemap floors;
        private readonly Tilemap walls;

        public DungeonLayoutTiles(Transform parent, Material material)
        {
            root = new GameObject("Generated Tile Preview", typeof(Grid));
            root.hideFlags = HideFlags.DontSave;
            root.transform.SetParent(parent, false);
            root.GetComponent<Grid>().cellSize = new Vector3(0.5f, 0.5f, 0f);
            floors = CreateLayer("Floor", material, -3);
            walls = CreateLayer("Walls", material, 1);
        }

        public Bounds Render(DungeonLayout layout, TileBase floorTile, TileBase wallTile, float cellSize, bool showWalls)
        {
            floors.ClearAllTiles();
            walls.ClearAllTiles();
            root.transform.localScale = new Vector3(cellSize * 2f, cellSize * 2f, 1f);
            walls.GetComponent<TilemapRenderer>().enabled = showWalls;
            if (layout == null)
                return default;

            var size = new Vector3Int(layout.Width, layout.Height, 1);
            var bounds = new BoundsInt(Vector3Int.zero, size);
            var floorTiles = new TileBase[size.x * size.y];
            var wallTiles = new TileBase[floorTiles.Length];
            var minimum = new Vector2Int(size.x, size.y);
            var maximum = Vector2Int.zero;
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    int index = y * size.x + x;
                    CellType cell = layout.GetCell(new GridPoint(x, y));
                    if (cell == CellType.Empty)
                        continue;

                    minimum = Vector2Int.Min(minimum, new Vector2Int(x, y));
                    maximum = Vector2Int.Max(maximum, new Vector2Int(x + 1, y + 1));
                    switch (cell)
                    {
                        case CellType.Floor:
                        case CellType.Corridor:
                        case CellType.Door:
                            floorTiles[index] = floorTile;
                            break;
                        case CellType.Wall:
                            wallTiles[index] = wallTile;
                            break;
                    }
                }
            }

            floors.GetComponent<DungeonTileSeed>().Set(layout.Seed);
            walls.GetComponent<DungeonTileSeed>().Set(layout.Seed, floors);
            floors.SetTilesBlock(bounds, floorTiles);
            walls.SetTilesBlock(bounds, wallTiles);
            Vector3 center = root.transform.position + (Vector3)(((Vector2)minimum + maximum) * (cellSize * 0.5f));
            return new Bounds(center, (Vector3)((Vector2)(maximum - minimum) * cellSize));
        }

        public void Destroy()
        {
            if (Application.isPlaying)
                Object.Destroy(root);
            else
                Object.DestroyImmediate(root);
        }

        private Tilemap CreateLayer(string name, Material material, int order)
        {
            var layer = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer), typeof(DungeonTileSeed));
            layer.hideFlags = HideFlags.DontSave;
            layer.transform.SetParent(root.transform, false);
            var renderer = layer.GetComponent<TilemapRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            return layer.GetComponent<Tilemap>();
        }
    }
}
