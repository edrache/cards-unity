using System.Collections.Generic;
using System.Linq;

namespace OsrDungeon.Generation
{
    /// <summary>
    /// Checks the hard constraints from docs/DUNGEON_GENERATION.md §6 on a finished layout. It re-derives
    /// everything from the layout data and does not trust generator internals.
    /// </summary>
    public static class LayoutValidator
    {
        public static List<string> Validate(DungeonLayout layout, LayoutRequest request = null)
        {
            var errors = new List<string>();
            Dictionary<GridPoint, int> owners = CheckRooms(layout, errors);
            CheckSeparation(layout, owners, errors);
            CheckConnections(layout, owners, errors);
            CheckReachability(layout, errors);
            if (request != null)
                CheckRequest(layout, request, errors);

            return errors;
        }

        private static Dictionary<GridPoint, int> CheckRooms(DungeonLayout layout, List<string> errors)
        {
            var owners = new Dictionary<GridPoint, int>();
            var ids = new HashSet<int>();
            foreach (RoomInstance room in layout.Rooms)
            {
                if (!ids.Add(room.Id))
                    errors.Add($"Room ID {room.Id} is used more than once.");

                if (room.Cells.Count == 0)
                {
                    errors.Add($"Room {room.Id} has no interior cells.");
                    continue;
                }

                if (!GridUtility.IsConnected(new HashSet<GridPoint>(room.Cells)))
                    errors.Add($"Room {room.Id} interior is not connected.");

                foreach (GridPoint cell in room.Cells)
                {
                    if (cell.X < 1 || cell.Y < 1 || cell.X > layout.Width - 2 || cell.Y > layout.Height - 2)
                        errors.Add($"Room {room.Id} cell {cell} leaves no room for the outer wall.");

                    if (owners.TryGetValue(cell, out int other))
                        errors.Add($"Rooms {other} and {room.Id} overlap at {cell}.");
                    else
                        owners.Add(cell, room.Id);
                }
            }

            return owners;
        }

        // Interiors of different rooms must be separated by at least one wall cell, also diagonally;
        // otherwise floors would touch and create an unintended opening.
        private static void CheckSeparation(DungeonLayout layout, Dictionary<GridPoint, int> owners, List<string> errors)
        {
            var reported = new HashSet<(int, int)>();
            foreach (RoomInstance room in layout.Rooms)
            {
                foreach (GridPoint cell in room.Cells)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (owners.TryGetValue(new GridPoint(cell.X + dx, cell.Y + dy), out int other)
                                && other != room.Id
                                && reported.Add((System.Math.Min(room.Id, other), System.Math.Max(room.Id, other))))
                            {
                                errors.Add($"Rooms {room.Id} and {other} touch without a separating wall near {cell}.");
                            }
                        }
                    }
                }
            }
        }

        private static void CheckConnections(DungeonLayout layout, Dictionary<GridPoint, int> owners, List<string> errors)
        {
            var doorCells = new HashSet<GridPoint>();
            var corridorOwners = new Dictionary<GridPoint, int>();
            foreach (Connection connection in layout.Connections)
            {
                RoomInstance a = layout.GetRoom(connection.RoomA);
                RoomInstance b = layout.GetRoom(connection.RoomB);
                if (a == null || b == null || a == b)
                {
                    errors.Add($"Connection {connection.Id} references invalid rooms {connection.RoomA}-{connection.RoomB}.");
                    continue;
                }

                if (!IsCardinal(connection.Direction) || !IsCardinal(connection.EndDirection))
                {
                    errors.Add($"Connection {connection.Id} has a non-cardinal direction.");
                    continue;
                }

                if (connection.Type == ConnectionType.Door)
                {
                    if (connection.Path.Count != 0 || connection.EndDoorCell != connection.DoorCell)
                        errors.Add($"Door connection {connection.Id} must not have a corridor path.");

                    CheckDoor(layout, owners, errors, connection, a, connection.DoorCell, connection.Direction, doorCells);
                    if (!b.Contains(connection.DoorCell + connection.Direction))
                        errors.Add($"Connection {connection.Id} door {connection.DoorCell} does not join the interiors of rooms {a.Id} and {b.Id}.");
                    if (!b.Sockets.Contains(new DoorSocket(connection.DoorCell, -connection.Direction)))
                        errors.Add($"Connection {connection.Id} door {connection.DoorCell} is not on a straight wall of both rooms.");
                }
                else
                {
                    CheckDoor(layout, owners, errors, connection, a, connection.DoorCell, connection.Direction, doorCells);
                    CheckDoor(layout, owners, errors, connection, b, connection.EndDoorCell, connection.EndDirection, doorCells);
                    CheckCorridor(layout, owners, corridorOwners, errors, connection);
                }
            }

            CheckCorridorSeparation(corridorOwners, errors);
        }

        // The door sits in a straight wall of the room, opens onto the room interior on one side and onto
        // something walkable on the other, and has wall (no floor) on both sides along the wall.
        private static void CheckDoor(DungeonLayout layout, Dictionary<GridPoint, int> owners, List<string> errors,
            Connection connection, RoomInstance room, GridPoint door, GridPoint outward, HashSet<GridPoint> doorCells)
        {
            if (!doorCells.Add(door))
                errors.Add($"Door cell {door} is used by more than one connection.");

            if (owners.ContainsKey(door))
                errors.Add($"Connection {connection.Id} door {door} lies inside a room interior.");

            if (!room.Contains(door - outward))
                errors.Add($"Connection {connection.Id} door {door} does not join the interiors of rooms {connection.RoomA} and {connection.RoomB}.");

            if (!room.Sockets.Contains(new DoorSocket(door, outward)))
                errors.Add($"Connection {connection.Id} door {door} is not on a straight wall of both rooms.");

            GridPoint side = outward.Perpendicular;
            if (IsWalkable(layout, owners, door + side) || IsWalkable(layout, owners, door - side))
                errors.Add($"Connection {connection.Id} door {door} is not enclosed by wall on both sides.");

            if (layout.GetCell(door) != CellType.Door)
                errors.Add($"Connection {connection.Id} door {door} is not marked as a door on the grid.");
        }

        private static void CheckCorridor(DungeonLayout layout, Dictionary<GridPoint, int> owners,
            Dictionary<GridPoint, int> corridorOwners, List<string> errors, Connection connection)
        {
            IReadOnlyList<GridPoint> path = connection.Path;
            if (path.Count == 0)
            {
                errors.Add($"Corridor {connection.Id} has no floor cells.");
                return;
            }

            if (path[0] != connection.DoorCell + connection.Direction
                || path[path.Count - 1] != connection.EndDoorCell + connection.EndDirection)
            {
                errors.Add($"Corridor {connection.Id} does not start and end outside its doors.");
            }

            for (int index = 0; index < path.Count; index++)
            {
                GridPoint cell = path[index];
                if (index > 0 && System.Math.Abs(cell.X - path[index - 1].X) + System.Math.Abs(cell.Y - path[index - 1].Y) != 1)
                    errors.Add($"Corridor {connection.Id} is not continuous at {cell}.");

                if (cell.X < 1 || cell.Y < 1 || cell.X > layout.Width - 2 || cell.Y > layout.Height - 2)
                    errors.Add($"Corridor {connection.Id} cell {cell} leaves no room for the outer wall.");

                if (corridorOwners.TryGetValue(cell, out int other))
                {
                    errors.Add(other == connection.Id
                        ? $"Corridor {connection.Id} visits {cell} twice."
                        : $"Corridors {other} and {connection.Id} intersect at {cell}.");
                }
                else
                {
                    corridorOwners.Add(cell, connection.Id);
                }

                if (layout.GetCell(cell) != CellType.Corridor)
                    errors.Add($"Corridor {connection.Id} cell {cell} is not marked as corridor on the grid.");

                // A corridor must not touch any room interior, or it would open into it without a door.
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (owners.TryGetValue(new GridPoint(cell.X + dx, cell.Y + dy), out int room))
                            errors.Add($"Corridor {connection.Id} touches room {room} at {cell} without a door.");
                    }
                }
            }
        }

        // Different corridors must be separated by wall.
        private static void CheckCorridorSeparation(Dictionary<GridPoint, int> corridorOwners, List<string> errors)
        {
            var reported = new HashSet<(int, int)>();
            foreach (KeyValuePair<GridPoint, int> entry in corridorOwners)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (corridorOwners.TryGetValue(new GridPoint(entry.Key.X + dx, entry.Key.Y + dy), out int other)
                            && other != entry.Value
                            && reported.Add((System.Math.Min(other, entry.Value), System.Math.Max(other, entry.Value))))
                        {
                            errors.Add($"Corridors {entry.Value} and {other} touch near {entry.Key}.");
                        }
                    }
                }
            }
        }

        private static bool IsWalkable(DungeonLayout layout, Dictionary<GridPoint, int> owners, GridPoint cell)
        {
            return owners.ContainsKey(cell) || layout.GetCell(cell) == CellType.Corridor;
        }

        private static bool IsCardinal(GridPoint direction)
        {
            return System.Math.Abs(direction.X) + System.Math.Abs(direction.Y) == 1;
        }

        private static void CheckReachability(DungeonLayout layout, List<string> errors)
        {
            if (layout.GetRoom(layout.EntranceRoomId) == null)
            {
                errors.Add($"Entrance room {layout.EntranceRoomId} does not exist.");
                return;
            }

            HashSet<int> reached = RoomGraph.Reachable(layout, layout.EntranceRoomId);
            foreach (RoomInstance room in layout.Rooms.Where(room => !reached.Contains(room.Id)))
                errors.Add($"Room {room.Id} is not reachable from the entrance.");
        }

        private static void CheckRequest(DungeonLayout layout, LayoutRequest request, List<string> errors)
        {
            if (layout.Rooms.Count != request.Rooms.Count)
                errors.Add($"Layout has {layout.Rooms.Count} rooms; the request has {request.Rooms.Count}.");

            foreach (ConnectionRequest required in request.Connections)
            {
                if (!layout.Connections.Any(connection => connection.Joins(required.A, required.B)))
                    errors.Add($"Required connection {required.A}-{required.B} has no physical doorway.");
            }

            foreach (Connection connection in layout.Connections)
            {
                if (!request.HasConnection(connection.RoomA, connection.RoomB))
                    errors.Add($"Connection {connection.RoomA}-{connection.RoomB} was not requested.");
            }

            if (layout.EntranceRoomId != request.EntranceIndex)
                errors.Add($"Entrance room {layout.EntranceRoomId} differs from the requested {request.EntranceIndex}.");
        }
    }
}
