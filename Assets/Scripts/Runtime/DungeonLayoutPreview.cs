using System.Collections.Generic;
using OsrDungeon.Generation;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace OsrDungeon
{
    /// <summary>
    /// Debug view for the dungeon generators. Generates a single-sector layout (Iteration 1) or a
    /// sector-based megadungeon from a random request and draws it with gizmos: room floors and outlines,
    /// IDs and shapes, walls, doors, corridors, sector blocks, unused door sockets and the actual links.
    /// Visible in the Scene view (and in the Game view with Gizmos enabled); optional tile art.
    /// </summary>
    [ExecuteAlways]
    public sealed class DungeonLayoutPreview : MonoBehaviour
    {
        public enum PreviewMode
        {
            SingleSector,
            Megadungeon
        }

        [Header("Request")]
        [SerializeField] private PreviewMode mode = PreviewMode.SingleSector;
        [SerializeField] private int seed = 1;
        [SerializeField, Min(1)] private int roomCount = 8;
        [SerializeField, Min(0), Tooltip("Extra loop edges between random rooms. Direct doors only; may fail.")]
        private int extraConnections;

        [Header("Generation")]
        [SerializeField] private DungeonGenerationSettings settings = new DungeonGenerationSettings();

        [Header("Megadungeon (room count: Mega Settings > Total Rooms)")]
        [SerializeField] private MegaDungeonSettings megaSettings = new MegaDungeonSettings();

        [Header("Behaviour")]
        [SerializeField] private bool regenerateOnChange = true;
        [SerializeField] private bool logReport = true;

        [Header("Display")]
        [SerializeField, Min(0.1f)] private float cellSize = 1f;
        [SerializeField] private bool showTileArt = true;
        [SerializeField] private TileBase floorTile;
        [SerializeField] private TileBase wallTile;
        [SerializeField] private Material previewMaterial;
        [SerializeField] private Camera previewCamera;
        [SerializeField] private bool showWalls = true;
        [SerializeField] private bool showSockets = true;
        [SerializeField] private bool showLinks = true;
        [SerializeField] private bool showLabels = true;
        [SerializeField] private bool showSectors = true;

        private static readonly Color CorridorColor = new Color(0.69f, 0.63f, 0.52f, 0.9f);
        private static readonly Color SectorColor = new Color(1f, 1f, 1f, 0.35f);
        private static readonly Color WallColor = new Color(0.25f, 0.23f, 0.22f, 0.9f);
        private static readonly Color DoorColor = new Color(1f, 0.78f, 0.2f, 1f);
        private static readonly Color SocketColor = new Color(0.3f, 0.9f, 1f, 0.8f);
        private static readonly Color LinkColor = new Color(1f, 0.35f, 0.25f, 1f);

        private DungeonLayout layout;
        private IReadOnlyList<SectorInfo> sectors = new SectorInfo[0];
        private DungeonLayoutTiles paintedPreview;
        private bool dirty;

        public DungeonLayout Layout => layout;
        public IReadOnlyList<SectorInfo> Sectors => sectors;

        /// <summary>Report of the last single-sector generation (null in megadungeon mode).</summary>
        public GenerationReport LastReport { get; private set; }

        /// <summary>Report of the last megadungeon generation (null in single-sector mode).</summary>
        public MegaDungeonReport LastMegaReport { get; private set; }

        [ContextMenu("Generate")]
        public void Generate()
        {
            if (mode == PreviewMode.Megadungeon)
            {
                MegaDungeonResult mega = new MegaDungeonGenerator(megaSettings).Generate(seed);
                layout = mega.Layout;
                sectors = mega.Sectors;
                LastMegaReport = mega.Report;
                LastReport = null;
                RenderTileArt();
                if (logReport)
                {
                    if (mega.Success)
                        Debug.Log(mega.Report, this);
                    else
                        Debug.LogWarning(mega.Report, this);
                }

                return;
            }

            LayoutRequest request = LayoutRequest.CreateRandom(roomCount, extraConnections, seed);
            GenerationResult result = new DungeonGenerator(settings).Generate(request, seed);
            layout = result.Layout;
            sectors = new SectorInfo[0];
            LastReport = result.Report;
            LastMegaReport = null;
            RenderTileArt();
            if (!logReport)
                return;

            if (result.Success)
                Debug.Log(result.Report + "\n" + layout.ToAscii(), this);
            else
                Debug.LogWarning(result.Report, this);
        }

        [ContextMenu("Next Seed")]
        public void NextSeed()
        {
            seed++;
            Generate();
        }

        [ContextMenu("Previous Seed")]
        public void PreviousSeed()
        {
            seed--;
            Generate();
        }

        private void OnEnable()
        {
            Generate();
        }

        private void OnDisable()
        {
            paintedPreview?.Destroy();
            paintedPreview = null;
        }

        private void RenderTileArt()
        {
            if (!showTileArt || floorTile == null || wallTile == null || previewMaterial == null)
            {
                paintedPreview?.Destroy();
                paintedPreview = null;
                return;
            }

            paintedPreview ??= new DungeonLayoutTiles(transform, previewMaterial);
            Bounds bounds = paintedPreview.Render(layout, floorTile, wallTile, cellSize, showWalls);
            if (layout == null || previewCamera == null)
                return;

            var center = bounds.center;
            previewCamera.transform.position = new Vector3(center.x, center.y, previewCamera.transform.position.z);
            previewCamera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x / previewCamera.aspect) + cellSize;
        }

        private void OnValidate()
        {
            // Generation is deferred: OnValidate runs during serialization, where logging is noisy.
            if (regenerateOnChange)
                dirty = true;
        }

        private void Update()
        {
            if (!dirty)
                return;

            dirty = false;
            Generate();
        }

        private Vector3 ToWorld(GridPoint cell)
        {
            return transform.position + new Vector3((cell.X + 0.5f) * cellSize, (cell.Y + 0.5f) * cellSize, 0f);
        }

        private void OnDrawGizmos()
        {
            if (dirty && regenerateOnChange)
            {
                dirty = false;
                Generate();
            }

            if (layout == null)
                return;

            Vector3 tile = new Vector3(cellSize, cellSize, 0.01f) * 0.92f;
            DrawCells(tile);
            foreach (RoomInstance room in layout.Rooms)
                DrawOutline(room);

            if (showSectors)
                DrawSectors();

            if (showSockets)
                DrawSockets();

            if (showLinks)
                DrawLinks();

#if UNITY_EDITOR
            if (showLabels)
                DrawLabels();
#endif
        }

        private void DrawCells(Vector3 tile)
        {
            for (int y = 0; y < layout.Height; y++)
            {
                for (int x = 0; x < layout.Width; x++)
                {
                    var cell = new GridPoint(x, y);
                    switch (layout.GetCell(cell))
                    {
                        case CellType.Floor when paintedPreview == null:
                            Gizmos.color = RoomColor(layout.GetRoomId(cell), 0.55f);
                            break;
                        case CellType.Wall when showWalls && paintedPreview == null:
                            Gizmos.color = WallColor;
                            break;
                        case CellType.Corridor when paintedPreview == null:
                            Gizmos.color = CorridorColor;
                            break;
                        case CellType.Door:
                            Gizmos.color = DoorColor;
                            break;
                        default:
                            continue;
                    }

                    Gizmos.DrawCube(ToWorld(cell), tile);
                }
            }
        }

        private void DrawOutline(RoomInstance room)
        {
            Gizmos.color = RoomColor(room.Id, 1f);
            float half = cellSize * 0.5f;
            foreach (GridPoint cell in room.Cells)
            {
                Vector3 center = ToWorld(cell);
                foreach (GridPoint direction in GridPoint.Cardinals)
                {
                    if (room.Contains(cell + direction))
                        continue;

                    var normal = new Vector3(direction.X, direction.Y, 0f) * half;
                    var along = new Vector3(direction.Y, direction.X, 0f) * half;
                    Gizmos.DrawLine(center + normal - along, center + normal + along);
                }
            }
        }

        private void DrawSockets()
        {
            var doors = new HashSet<GridPoint>();
            foreach (Connection connection in layout.Connections)
            {
                doors.Add(connection.DoorCell);
                doors.Add(connection.EndDoorCell);
            }

            Gizmos.color = SocketColor;
            foreach (RoomInstance room in layout.Rooms)
            {
                foreach (DoorSocket socket in room.Sockets)
                {
                    if (doors.Contains(socket.Cell))
                        continue;

                    Vector3 wall = ToWorld(socket.Cell);
                    Vector3 inward = new Vector3(-socket.Direction.X, -socket.Direction.Y, 0f) * (cellSize * 0.3f);
                    Gizmos.DrawLine(wall, wall + inward);
                }
            }
        }

        private void DrawLinks()
        {
            Gizmos.color = LinkColor;
            foreach (Connection connection in layout.Connections)
            {
                Vector3 door = ToWorld(connection.DoorCell);
                Vector3 endDoor = ToWorld(connection.EndDoorCell);
                Gizmos.DrawLine(ToWorld(layout.GetRoom(connection.RoomA).Center), door);
                Gizmos.DrawLine(endDoor, ToWorld(layout.GetRoom(connection.RoomB).Center));
                Gizmos.DrawWireSphere(door, cellSize * 0.3f);
                if (connection.Type != ConnectionType.Corridor)
                    continue;

                // Corridor: follow the routed path between the two doors.
                Vector3 previous = door;
                foreach (GridPoint cell in connection.Path)
                {
                    Vector3 next = ToWorld(cell);
                    Gizmos.DrawLine(previous, next);
                    previous = next;
                }

                Gizmos.DrawLine(previous, endDoor);
                Gizmos.DrawWireSphere(endDoor, cellSize * 0.3f);
            }
        }

        private void DrawSectors()
        {
            Gizmos.color = SectorColor;
            foreach (SectorInfo sector in sectors)
            {
                // Bounds cover room floors; pad by one cell so the frame encloses the derived walls.
                var size = new Vector3((sector.Max.X - sector.Min.X + 3) * cellSize, (sector.Max.Y - sector.Min.Y + 3) * cellSize, 0f);
                Vector3 corner = transform.position + new Vector3((sector.Min.X - 1) * cellSize, (sector.Min.Y - 1) * cellSize, 0f);
                Gizmos.DrawWireCube(corner + size * 0.5f, size);
            }
        }

#if UNITY_EDITOR
        private void DrawLabels()
        {
            var style = new GUIStyle(UnityEditor.EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            foreach (RoomInstance room in layout.Rooms)
            {
                string entrance = room.Id == layout.EntranceRoomId ? "\nENTRANCE" : string.Empty;
                string text = mode == PreviewMode.Megadungeon ? room.Key : $"{room.Key}\n{room.Shape}";
                UnityEditor.Handles.Label(ToWorld(room.Center), text + entrance, style);
            }

            if (!showSectors)
                return;

            var sectorStyle = new GUIStyle(style) { fontSize = 16 };
            foreach (SectorInfo sector in sectors)
            {
                var top = new GridPoint((sector.Min.X + sector.Max.X) / 2, sector.Max.Y + 2);
                UnityEditor.Handles.Label(ToWorld(top), $"Sector {sector.Id} ({sector.RoomIds.Count} rooms)", sectorStyle);
            }
        }
#endif

        private static Color RoomColor(int roomId, float alpha)
        {
            Color color = Color.HSVToRGB(Mathf.Repeat(roomId * 0.618034f, 1f), 0.55f, 0.95f);
            color.a = alpha;
            return color;
        }
    }
}
