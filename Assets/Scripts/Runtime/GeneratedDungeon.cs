using System;
using System.Collections.Generic;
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
        /// <summary>One entry of the doorway table; an empty prefab leaves the doorway open.</summary>
        [Serializable]
        public sealed class DoorVariant
        {
            public Door prefab;
            [Min(0)] public int weight = 1;
        }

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
        [Header("Doors and keys")]
        [Tooltip("What fills each doorway, picked by weight from the dungeon seed. Leave Prefab empty for a bare doorway.")]
        [SerializeField] private DoorVariant[] doorVariants = new DoorVariant[0];
        [Tooltip("Each key takes the lock type of the locked doors placed, in turn, so every lock type gets a key.")]
        [SerializeField] private KeyPickup keyPrefab;
        [SerializeField, Min(0)] private int keyCount = 8;
        [Tooltip("Parent for spawned doors and keys.")]
        [SerializeField] private Transform contentRoot;

        public MegaDungeonResult Result { get; private set; }
        public int Seed => seed;

        private void Awake()
        {
            if (randomSeedOnPlay)
                seed = UnityEngine.Random.Range(1, int.MaxValue);

            Result = new MegaDungeonGenerator(settings).Generate(seed);
            if (!Result.Success)
            {
                Debug.LogError($"Megadungeon generation failed for seed {seed}: {Result.Report.FailureReason}", this);
                return;
            }

            Debug.Log($"Megadungeon seed {seed}: {Result.Layout.Rooms.Count} rooms.", this);
            Paint(Result.Layout);
            PlaceDoors(Result.Layout);
            PlaceKeys(Result.Layout);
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

        private readonly List<LockProfile> placedLockTypes = new List<LockProfile>();

        private void PlaceDoors(DungeonLayout layout)
        {
            if (doorVariants.Length == 0)
                return;

            var weights = new int[doorVariants.Length];
            for (int i = 0; i < weights.Length; i++)
                weights[i] = doorVariants[i].weight;

            var sites = DoorPlanner.FindSites(layout);
            int[] picks;
            try
            {
                picks = DoorPlanner.PickVariants(sites.Count, weights, seed);
            }
            catch (ArgumentException exception)
            {
                Debug.LogError($"Doors not placed: {exception.Message}", this);
                return;
            }

            for (int i = 0; i < sites.Count; i++)
            {
                Door prefab = doorVariants[picks[i]].prefab;
                if (prefab == null)
                    continue;

                DoorSite site = sites[i];
                Quaternion rotation = site.VerticalWall ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;
                Door door = Instantiate(prefab, CellCenter(site.Cell, prefab.transform.position.z), rotation, contentRoot);
                door.SetWidth(tilesPerCell);
                if (door.State == DoorState.Locked && !placedLockTypes.Contains(door.Lock))
                    placedLockTypes.Add(door.Lock);
            }
        }

        private void PlaceKeys(DungeonLayout layout)
        {
            if (keyPrefab == null || placedLockTypes.Count == 0)
                return;

            // Doors are placed in site order, so the list order (and the key types) follow the seed.
            int index = 0;
            foreach (GridPoint cell in DoorPlanner.PickKeyCells(layout, keyCount, seed))
            {
                KeyPickup key = Instantiate(keyPrefab, CellCenter(cell, keyPrefab.transform.position.z), Quaternion.identity, contentRoot);
                key.Configure(placedLockTypes[index % placedLockTypes.Count]);
                index++;
            }
        }

        /// <summary>World centre of a generator cell's tile block.</summary>
        private Vector3 CellCenter(GridPoint cell, float z)
        {
            Vector3 first = floors.GetCellCenterWorld(new Vector3Int(cell.X * tilesPerCell, cell.Y * tilesPerCell, 0));
            Vector3 last = floors.GetCellCenterWorld(new Vector3Int((cell.X + 1) * tilesPerCell - 1, (cell.Y + 1) * tilesPerCell - 1, 0));
            Vector3 world = (first + last) * 0.5f;
            world.z = z;
            return world;
        }

        private void MoveTo(Transform target, GridPoint cell)
        {
            if (target == null)
                return;

            Vector3 world = CellCenter(cell, target.position.z);
            target.position = world;
            if (target.TryGetComponent(out Rigidbody2D body))
                body.position = world;
        }
    }
}
