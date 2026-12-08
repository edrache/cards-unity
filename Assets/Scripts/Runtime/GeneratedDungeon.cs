using OsrDungeon.Generation;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    /// <summary>
    /// Generates a megadungeon when the scene starts, paints it onto the floor and wall tilemaps
    /// and moves the player (and an optional starting item) into the entrance room.
    /// Runs before other scripts so the player's own Awake/Start already see the final position.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GeneratedDungeon : MonoBehaviour
    {
        [SerializeField] private int seed = 1;
        [Tooltip("Pick a new seed every time the scene starts (the seed is written to the console).")]
        [SerializeField] private bool randomSeedOnPlay = true;
        [SerializeField] private MegaDungeonSettings settings = new MegaDungeonSettings();
        [SerializeField] private Tilemap floors;
        [SerializeField] private Tilemap walls;
        [SerializeField] private TileBase floorTile;
        [SerializeField] private TileBase wallTile;
        [Tooltip("Tiles per generator cell along each axis. 2 makes rooms and corridors twice as large; walls stay one tile thick.")]
        [SerializeField, Range(1, 4)] private int tilesPerCell = 2;
        [SerializeField] private Transform player;
        [Tooltip("Optional item placed on the floor next to the player at the start (e.g. the ten-foot pole).")]
        [SerializeField] private Transform startItem;

        public MegaDungeonResult Result { get; private set; }
        public int Seed => seed;

        private void Awake()
        {
            if (randomSeedOnPlay)
                seed = Random.Range(1, int.MaxValue);

            Result = new MegaDungeonGenerator(settings).Generate(seed);
            if (!Result.Success)
            {
                Debug.LogError($"Megadungeon generation failed for seed {seed}: {Result.Report.FailureReason}", this);
                return;
            }

            Debug.Log($"Megadungeon seed {seed}: {Result.Layout.Rooms.Count} rooms.", this);
            Paint(Result.Layout);
            PlaceAtEntrance(Result.Layout);
        }

        private void Paint(DungeonLayout layout)
        {
            floors.ClearAllTiles();
            walls.ClearAllTiles();

            // Upscale walkable cells into blocks of tiles, then derive walls at tile resolution
            // (every empty tile 8-adjacent to floor), so walls stay one tile thick at any scale.
            int scale = tilesPerCell;
            int width = layout.Width * scale + 2;
            int height = layout.Height * scale + 2;
            var walkable = new bool[width * height];
            for (int y = 0; y < layout.Height; y++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    CellType cell = layout.GetCell(new GridPoint(x, y));
                    if (cell != CellType.Floor && cell != CellType.Corridor && cell != CellType.Door)
                        continue;

                    for (int dy = 0; dy < scale; dy++)
                    for (int dx = 0; dx < scale; dx++)
                        walkable[(y * scale + dy + 1) * width + x * scale + dx + 1] = true;
                }
            }

            var floorTiles = new TileBase[walkable.Length];
            var wallTiles = new TileBase[walkable.Length];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    if (walkable[index])
                        floorTiles[index] = floorTile;
                    else if (TouchesWalkable(walkable, width, height, x, y))
                        wallTiles[index] = wallTile;
                }
            }

            // The extra one-tile border sits at -1 so tile (cell * scale) is the cell's first tile.
            var bounds = new BoundsInt(-1, -1, 0, width, height, 1);
            floors.SetTilesBlock(bounds, floorTiles);
            walls.SetTilesBlock(bounds, wallTiles);

            // Build wall colliders now so the player cannot slip through on the first physics step.
            if (walls.TryGetComponent(out TilemapCollider2D tilemapCollider))
                tilemapCollider.ProcessTilemapChanges();
            if (walls.TryGetComponent(out CompositeCollider2D composite))
                composite.GenerateGeometry();
        }

        private static bool TouchesWalkable(bool[] walkable, int width, int height, int x, int y)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx;
                    int ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < width && ny < height && walkable[ny * width + nx])
                        return true;
                }
            }

            return false;
        }

        private void PlaceAtEntrance(DungeonLayout layout)
        {
            RoomInstance entrance = layout.GetRoom(layout.EntranceRoomId);
            GridPoint start = entrance.Center;
            MoveTo(player, start);

            if (startItem == null)
                return;

            // Nearest room cell two steps away from the start, so the item is visible but not underfoot.
            GridPoint itemCell = start;
            int best = int.MaxValue;
            foreach (GridPoint cell in entrance.Cells)
            {
                int distance = GridPoint.ChebyshevDistance(cell, start);
                int score = Mathf.Abs(distance - 2) * 1000 + cell.Y * layout.Width + cell.X;
                if (distance > 0 && score < best)
                {
                    best = score;
                    itemCell = cell;
                }
            }

            MoveTo(startItem, itemCell);
        }

        private void MoveTo(Transform target, GridPoint cell)
        {
            if (target == null)
                return;

            // Centre of the cell's tile block.
            Vector3 first = floors.GetCellCenterWorld(new Vector3Int(cell.X * tilesPerCell, cell.Y * tilesPerCell, 0));
            Vector3 last = floors.GetCellCenterWorld(new Vector3Int((cell.X + 1) * tilesPerCell - 1, (cell.Y + 1) * tilesPerCell - 1, 0));
            Vector3 world = (first + last) * 0.5f;
            world.z = target.position.z;
            target.position = world;
            if (target.TryGetComponent(out Rigidbody2D body))
                body.position = world;
        }
    }
}
