using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OsrDungeon.Generation
{
    public enum CellType : byte
    {
        Empty,
        Floor,
        Wall,
        Door,
        Corridor
    }

    public enum ConnectionType
    {
        /// <summary>A doorway in a wall shared by two rooms.</summary>
        Door,

        /// <summary>A one-cell-wide passage between doors in the walls of two rooms.</summary>
        Corridor
    }

    /// <summary>A placed room: a stable ID and its interior cells in dungeon grid coordinates.</summary>
    public sealed class RoomInstance
    {
        private readonly HashSet<GridPoint> cellSet;

        public RoomInstance(int id, string key, ShapeKind shape, IEnumerable<GridPoint> cells, int sectorId = 0)
        {
            Id = id;
            Key = key;
            Shape = shape;
            SectorId = sectorId;
            List<GridPoint> sorted = cells.Distinct().ToList();
            sorted.Sort();
            Cells = sorted;
            cellSet = new HashSet<GridPoint>(sorted);
            if (sorted.Count > 0)
            {
                Min = new GridPoint(sorted.Min(cell => cell.X), sorted.Min(cell => cell.Y));
                Max = new GridPoint(sorted.Max(cell => cell.X), sorted.Max(cell => cell.Y));
            }

            Sockets = DoorSocket.FindSockets(sorted, cellSet.Contains);
        }

        public int Id { get; }
        public string Key { get; }
        public ShapeKind Shape { get; }

        /// <summary>Megadungeon sector the room belongs to (0 for single-sector layouts).</summary>
        public int SectorId { get; }
        public IReadOnlyList<GridPoint> Cells { get; }
        public IReadOnlyList<DoorSocket> Sockets { get; }

        /// <summary>Inclusive bounding box of the interior.</summary>
        public GridPoint Min { get; }
        public GridPoint Max { get; }

        public int Area => Cells.Count;

        public bool Contains(GridPoint cell) => cellSet.Contains(cell);

        /// <summary>Interior cell closest to the mask centroid; a stable anchor for labels and links.</summary>
        public GridPoint Center
        {
            get
            {
                double x = Cells.Average(cell => cell.X);
                double y = Cells.Average(cell => cell.Y);
                return Cells.OrderBy(cell => (cell.X - x) * (cell.X - x) + (cell.Y - y) * (cell.Y - y))
                    .ThenBy(cell => cell).First();
            }
        }
    }

    /// <summary>
    /// A realized traversable link between two rooms: either one shared-wall door, or a corridor that
    /// leaves room A through <see cref="DoorCell"/> and enters room B through <see cref="EndDoorCell"/>.
    /// </summary>
    public sealed class Connection
    {
        private static readonly GridPoint[] NoPath = new GridPoint[0];

        /// <summary>Creates a shared-wall door connection.</summary>
        public Connection(int id, int roomA, int roomB, ConnectionType type, GridPoint doorCell, GridPoint direction)
            : this(id, roomA, roomB, type, doorCell, direction, doorCell, -direction, NoPath)
        {
        }

        private Connection(int id, int roomA, int roomB, ConnectionType type, GridPoint doorCell, GridPoint direction,
            GridPoint endDoorCell, GridPoint endDirection, IReadOnlyList<GridPoint> path)
        {
            Id = id;
            RoomA = roomA;
            RoomB = roomB;
            Type = type;
            DoorCell = doorCell;
            Direction = direction;
            EndDoorCell = endDoorCell;
            EndDirection = endDirection;
            Path = path;
        }

        /// <summary>
        /// Creates a corridor. <paramref name="path"/> lists the corridor floor cells from the cell outside
        /// room A's door to the cell outside room B's door; both directions point out of their rooms.
        /// </summary>
        public static Connection CreateCorridor(int id, int roomA, int roomB, DoorSocket doorA, DoorSocket doorB,
            IReadOnlyList<GridPoint> path)
        {
            return new Connection(id, roomA, roomB, ConnectionType.Corridor, doorA.Cell, doorA.Direction,
                doorB.Cell, doorB.Direction, path);
        }

        public int Id { get; }
        public int RoomA { get; }
        public int RoomB { get; }
        public ConnectionType Type { get; }

        /// <summary>The door in room A's wall.</summary>
        public GridPoint DoorCell { get; }

        /// <summary>Points from room A's interior out through <see cref="DoorCell"/>.</summary>
        public GridPoint Direction { get; }

        /// <summary>The door in room B's wall (equal to <see cref="DoorCell"/> for a shared-wall door).</summary>
        public GridPoint EndDoorCell { get; }

        /// <summary>Points from room B's interior out through <see cref="EndDoorCell"/>.</summary>
        public GridPoint EndDirection { get; }

        /// <summary>Corridor floor cells in order from A to B; empty for a shared-wall door.</summary>
        public IReadOnlyList<GridPoint> Path { get; }

        public bool Joins(int room, int other) => (RoomA == room && RoomB == other) || (RoomA == other && RoomB == room);

        public int Other(int room) => room == RoomA ? RoomB : RoomA;
    }

    /// <summary>
    /// Generated layout data, independent of Unity. Walls are derived: every empty cell that touches a
    /// room or corridor floor cell (including diagonally) is a wall, so rooms that share a wall are
    /// separated by exactly one wall cell. Doors replace wall cells.
    /// </summary>
    public sealed class DungeonLayout
    {
        private readonly CellType[] cells;
        private readonly int[] roomIds;

        public DungeonLayout(int seed, int generatorVersion, int width, int height, IReadOnlyList<RoomInstance> rooms,
            IReadOnlyList<Connection> connections, int entranceRoomId)
        {
            if (width <= 0 || height <= 0)
                throw new ArgumentOutOfRangeException(nameof(width));

            Seed = seed;
            GeneratorVersion = generatorVersion;
            Width = width;
            Height = height;
            Rooms = rooms;
            Connections = connections;
            EntranceRoomId = entranceRoomId;
            cells = new CellType[width * height];
            roomIds = Enumerable.Repeat(-1, width * height).ToArray();
            BuildGrid();
        }

        public int Seed { get; }
        public int GeneratorVersion { get; }
        public int Width { get; }
        public int Height { get; }
        public IReadOnlyList<RoomInstance> Rooms { get; }
        public IReadOnlyList<Connection> Connections { get; }
        public int EntranceRoomId { get; }

        public bool InBounds(GridPoint cell) => cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;

        public CellType GetCell(GridPoint cell) => InBounds(cell) ? cells[cell.Y * Width + cell.X] : CellType.Empty;

        /// <summary>Room whose interior contains the cell, or -1.</summary>
        public int GetRoomId(GridPoint cell) => InBounds(cell) ? roomIds[cell.Y * Width + cell.X] : -1;

        public RoomInstance GetRoom(int id) => Rooms.FirstOrDefault(room => room.Id == id);

        public IEnumerable<Connection> GetConnections(int roomId) =>
            Connections.Where(connection => connection.RoomA == roomId || connection.RoomB == roomId);

        /// <summary>Text dump for logs and regression tests: '#' wall, '.' room, ',' corridor, '+' door, top row first.</summary>
        public string ToAscii()
        {
            var builder = new StringBuilder((Width + 1) * Height);
            for (int y = Height - 1; y >= 0; y--)
            {
                for (int x = 0; x < Width; x++)
                {
                    switch (cells[y * Width + x])
                    {
                        case CellType.Floor: builder.Append('.'); break;
                        case CellType.Wall: builder.Append('#'); break;
                        case CellType.Door: builder.Append('+'); break;
                        case CellType.Corridor: builder.Append(','); break;
                        default: builder.Append(' '); break;
                    }
                }

                builder.Append('\n');
            }

            return builder.ToString();
        }

        private void BuildGrid()
        {
            foreach (RoomInstance room in Rooms)
            {
                foreach (GridPoint cell in room.Cells)
                {
                    if (!InBounds(cell))
                        continue;

                    int index = cell.Y * Width + cell.X;
                    cells[index] = CellType.Floor;
                    if (roomIds[index] < 0)
                        roomIds[index] = room.Id;
                }
            }

            foreach (Connection connection in Connections)
            {
                foreach (GridPoint cell in connection.Path)
                {
                    if (InBounds(cell) && cells[cell.Y * Width + cell.X] == CellType.Empty)
                        cells[cell.Y * Width + cell.X] = CellType.Corridor;
                }
            }

            foreach (RoomInstance room in Rooms)
            {
                foreach (GridPoint cell in room.Cells)
                    SurroundWithWalls(cell);
            }

            foreach (Connection connection in Connections)
            {
                foreach (GridPoint cell in connection.Path)
                    SurroundWithWalls(cell);
            }

            foreach (Connection connection in Connections)
            {
                MarkDoor(connection.DoorCell);
                MarkDoor(connection.EndDoorCell);
            }
        }

        private void SurroundWithWalls(GridPoint cell)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var neighbour = new GridPoint(cell.X + dx, cell.Y + dy);
                    if (InBounds(neighbour) && cells[neighbour.Y * Width + neighbour.X] == CellType.Empty)
                        cells[neighbour.Y * Width + neighbour.X] = CellType.Wall;
                }
            }
        }

        private void MarkDoor(GridPoint door)
        {
            if (InBounds(door) && cells[door.Y * Width + door.X] == CellType.Wall)
                cells[door.Y * Width + door.X] = CellType.Door;
        }
    }
}
