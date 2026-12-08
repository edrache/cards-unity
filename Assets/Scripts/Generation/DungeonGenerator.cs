using System;
using System.Collections.Generic;
using System.Linq;

namespace OsrDungeon.Generation
{
    /// <summary>
    /// Iteration 1 room-growth generator (docs/DUNGEON_GENERATION.md §3.3): places requested rooms one by
    /// one, each attached to an already placed neighbour through a shared-wall door, with bounded
    /// backtracking and deterministic restarts. Pure C#; identical seed, request, settings and
    /// <see cref="Version"/> give identical layout data.
    /// </summary>
    public sealed class DungeonGenerator
    {
        /// <summary>Bump whenever a change alters the output for an existing seed.</summary>
        public const int Version = 1;

        private const int DoorSpacing = 4;

        private readonly DungeonGenerationSettings settings;

        public DungeonGenerator(DungeonGenerationSettings settings)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public GenerationResult Generate(LayoutRequest request, int seed)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            var report = new GenerationReport { Seed = seed, GeneratorVersion = Version };
            List<string> inputErrors = settings.Validate().Concat(request.Validate()).ToList();
            if (inputErrors.Count > 0)
            {
                report.FailureReason = "Invalid input: " + string.Join(" ", inputErrors);
                return new GenerationResult(null, report);
            }

            for (int restart = 0; restart <= settings.MaxRestarts; restart++)
            {
                int attemptSeed = restart == 0 ? seed : SeededRandom.Derive(seed, restart);
                var attempt = new Attempt(settings, request, attemptSeed);
                bool placed = attempt.Run(out string failure);
                report.Restarts = restart;
                report.PlacementTrials += attempt.Trials;
                report.Backtracks += attempt.Backtracks;
                if (!placed)
                {
                    report.AttemptFailures.Add($"seed {attemptSeed}: {failure}");
                    continue;
                }

                DungeonLayout layout = attempt.BuildLayout(seed);
                report.ValidationErrors.AddRange(LayoutValidator.Validate(layout, request));
                report.Metrics = LayoutMetrics.Compute(layout);
                report.Success = report.ValidationErrors.Count == 0;
                if (!report.Success)
                    report.FailureReason = "Generated layout violates hard constraints (generator defect).";

                return new GenerationResult(layout, report);
            }

            report.FailureReason = $"No valid layout within {settings.MaxRestarts + 1} attempts.";
            return new GenerationResult(null, report);
        }

        private sealed class Placement
        {
            public RoomShape Shape;
            public List<GridPoint> Cells;
            public List<DoorSocket> Sockets;
            public HashSet<DoorSocket> SocketSet;
            public List<PendingDoor> Doors;
            public Bounds PreviousBounds;
            public GridPoint Min;
            public GridPoint Max;
        }

        private sealed class Candidate
        {
            public RoomShape Shape;
            public GridPoint Offset;
            public List<PendingDoor> Doors;
            public double Score;
            public int Order;
        }

        /// <summary>A door from the room being placed into an already placed room.</summary>
        private readonly struct PendingDoor
        {
            public readonly int OtherRoom;
            public readonly GridPoint Cell;
            public readonly GridPoint Direction;

            public PendingDoor(int otherRoom, GridPoint cell, GridPoint direction)
            {
                OtherRoom = otherRoom;
                Cell = cell;
                Direction = direction;
            }
        }

        private struct Bounds
        {
            public bool Empty;
            public int MinX, MinY, MaxX, MaxY;

            public int Area => Empty ? 0 : (MaxX - MinX + 1) * (MaxY - MinY + 1);

            public Bounds Include(GridPoint cell)
            {
                if (Empty)
                    return new Bounds { MinX = cell.X, MinY = cell.Y, MaxX = cell.X, MaxY = cell.Y };

                return new Bounds
                {
                    MinX = Math.Min(MinX, cell.X), MinY = Math.Min(MinY, cell.Y),
                    MaxX = Math.Max(MaxX, cell.X), MaxY = Math.Max(MaxY, cell.Y)
                };
            }
        }

        private sealed class Attempt
        {
            private readonly DungeonGenerationSettings settings;
            private readonly LayoutRequest request;
            private readonly SeededRandom random;
            private readonly int width;
            private readonly int height;
            private readonly int[] roomAt;
            private readonly int[] blocked;
            private readonly Placement[] placements;
            private readonly List<RoomShape>[] orientations;
            private readonly int[] placementOrder;
            private readonly int[] orderIndex;
            private readonly List<int>[] neighbours;
            private Bounds bounds = new Bounds { Empty = true };

            public Attempt(DungeonGenerationSettings settings, LayoutRequest request, int seed)
            {
                this.settings = settings;
                this.request = request;
                random = new SeededRandom(seed);
                width = settings.Width;
                height = settings.Height;
                roomAt = Enumerable.Repeat(-1, width * height).ToArray();
                blocked = new int[width * height];
                int count = request.Rooms.Count;
                placements = new Placement[count];
                neighbours = BuildNeighbours();
                placementOrder = BuildPlacementOrder();
                orderIndex = new int[count];
                for (int index = 0; index < count; index++)
                    orderIndex[placementOrder[index]] = index;

                orientations = new List<RoomShape>[count];
                for (int room = 0; room < count; room++)
                    orientations[room] = CreateOrientations(room);
            }

            public int Trials { get; private set; }
            public int Backtracks { get; private set; }

            public bool Run(out string failure)
            {
                int count = request.Rooms.Count;
                var frames = new List<Candidate>[count];
                var next = new int[count];
                int depth = 0;
                while (depth < count)
                {
                    int room = placementOrder[depth];
                    if (frames[depth] == null)
                    {
                        frames[depth] = BuildCandidates(room);
                        next[depth] = 0;
                    }

                    if (next[depth] >= frames[depth].Count)
                    {
                        // A room with no candidates at all is blocked by its surroundings: jump back to
                        // the latest room that could have caused it. Otherwise step back chronologically.
                        int target = next[depth] == 0 ? FindBackjumpDepth(room, depth) : depth - 1;
                        frames[depth] = null;
                        if (target < 0)
                        {
                            failure = $"no valid placement for room {room} ({request.Rooms[room].Key}) after exhausting alternatives";
                            return false;
                        }

                        for (int undo = depth - 1; undo >= target; undo--)
                        {
                            Remove(placementOrder[undo]);
                            if (undo > target)
                                frames[undo] = null;
                            Backtracks++;
                        }

                        depth = target;
                        continue;
                    }

                    if (++Trials > settings.MaxPlacementTrials)
                    {
                        failure = $"placement budget of {settings.MaxPlacementTrials} trials exhausted at room {room} ({request.Rooms[room].Key})";
                        return false;
                    }

                    Apply(room, frames[depth][next[depth]++]);
                    depth++;
                }

                failure = null;
                return true;
            }

            public DungeonLayout BuildLayout(int seed)
            {
                var rooms = new List<RoomInstance>();
                for (int room = 0; room < placements.Length; room++)
                    rooms.Add(new RoomInstance(room, request.Rooms[room].Key, placements[room].Shape.Kind, placements[room].Cells));

                var connections = new List<Connection>();
                foreach (int room in placementOrder)
                {
                    foreach (PendingDoor door in placements[room].Doors)
                    {
                        connections.Add(new Connection(connections.Count, door.OtherRoom, room, ConnectionType.Door,
                            door.Cell, -door.Direction));
                    }
                }

                return new DungeonLayout(seed, Version, width, height, rooms, connections, request.EntranceIndex);
            }

            // The deepest placed room that is a neighbour of the blocked room or lies close enough to
            // one to occupy space the blocked room could have used.
            private int FindBackjumpDepth(int room, int depth)
            {
                RoomRequest roomRequest = request.Rooms[room];
                int reach = (roomRequest.MaxSize > 0 ? roomRequest.MaxSize : settings.MaxRoomSize) + 2;
                int target = -1;
                foreach (int neighbour in neighbours[room])
                {
                    Placement anchor = placements[neighbour];
                    if (anchor == null)
                        continue;

                    for (int index = 0; index < depth; index++)
                    {
                        Placement other = placements[placementOrder[index]];
                        if (other != null && index > target
                            && other.Min.X <= anchor.Max.X + reach && other.Max.X >= anchor.Min.X - reach
                            && other.Min.Y <= anchor.Max.Y + reach && other.Max.Y >= anchor.Min.Y - reach)
                        {
                            target = index;
                        }
                    }
                }

                return target >= 0 ? target : depth - 1;
            }

            private List<int>[] BuildNeighbours()
            {
                var result = new List<int>[request.Rooms.Count];
                for (int room = 0; room < result.Length; room++)
                    result[room] = new List<int>();

                foreach (ConnectionRequest connection in request.Connections)
                {
                    if (!result[connection.A].Contains(connection.B))
                        result[connection.A].Add(connection.B);
                    if (!result[connection.B].Contains(connection.A))
                        result[connection.B].Add(connection.A);
                }

                foreach (List<int> list in result)
                    list.Sort();

                return result;
            }

            // Breadth-first from the entrance, so every room after the first has a placed neighbour.
            private int[] BuildPlacementOrder()
            {
                var order = new List<int> { request.EntranceIndex };
                var seen = new HashSet<int> { request.EntranceIndex };
                for (int index = 0; index < order.Count; index++)
                {
                    foreach (int other in neighbours[order[index]])
                    {
                        if (seen.Add(other))
                            order.Add(other);
                    }
                }

                return order.ToArray();
            }

            // Each variant must offer enough well-spaced sockets for all of the room's doors; a hub with
            // many neighbours grows until it does (within its size range).
            private List<RoomShape> CreateOrientations(int roomIndex)
            {
                RoomRequest room = request.Rooms[roomIndex];
                int degree = neighbours[roomIndex].Count;
                ShapeKind[] kinds = room.AllowedShapes != null && room.AllowedShapes.Length > 0
                    ? room.AllowedShapes
                    : (ShapeKind[])Enum.GetValues(typeof(ShapeKind));
                int minSize = room.MinSize > 0 ? room.MinSize : settings.MinRoomSize;
                int maxSize = room.MaxSize > 0 ? room.MaxSize : settings.MaxRoomSize;

                var result = new List<RoomShape>();
                var signatures = new HashSet<string>();
                for (int variant = 0; variant < settings.ShapeVariantsPerRoom; variant++)
                {
                    RoomShape shape = null;
                    for (int growth = 0; growth <= maxSize - minSize; growth++)
                    {
                        shape = ShapeLibrary.Create(PickKind(kinds, room.AllowedShapes != null), minSize + growth, maxSize, random);
                        if (CountSpacedSockets(shape.Sockets, null, degree) >= degree)
                            break;
                    }

                    foreach (RoomShape orientation in shape.GetOrientations())
                    {
                        if (signatures.Add(orientation.Signature))
                            result.Add(orientation);
                    }
                }

                return result;
            }

            private ShapeKind PickKind(ShapeKind[] kinds, bool explicitList)
            {
                double total = kinds.Sum(kind => explicitList ? 1.0 : Math.Max(0f, settings.GetWeight(kind)));
                double roll = random.NextDouble() * total;
                foreach (ShapeKind kind in kinds)
                {
                    roll -= explicitList ? 1.0 : Math.Max(0f, settings.GetWeight(kind));
                    if (roll < 0)
                        return kind;
                }

                return kinds.Last(kind => explicitList || settings.GetWeight(kind) > 0f);
            }

            private List<Candidate> BuildCandidates(int room)
            {
                var candidates = new List<Candidate>();
                List<int> placedNeighbours = neighbours[room]
                    .Where(other => placements[other] != null)
                    .OrderBy(other => orderIndex[other])
                    .ToList();

                if (placedNeighbours.Count == 0)
                    AddAnchorCandidates(room, candidates);
                else
                    AddAttachedCandidates(room, placedNeighbours, candidates);

                candidates.Sort((a, b) =>
                {
                    int byScore = b.Score.CompareTo(a.Score);
                    return byScore != 0 ? byScore : a.Order.CompareTo(b.Order);
                });

                // Forward check in score order: drop placements that leave a room with unplaced
                // neighbours fewer usable door sockets than it still needs.
                var pending = new int[placements.Length];
                for (int other = 0; other < placements.Length; other++)
                    pending[other] = neighbours[other].Count(next => placements[next] == null && next != room);

                var kept = new List<Candidate>(settings.CandidatesPerRoom);
                foreach (Candidate candidate in candidates)
                {
                    if (KeepsRoomsReachable(room, candidate, pending))
                        kept.Add(candidate);
                    if (kept.Count == settings.CandidatesPerRoom)
                        break;
                }

                return kept;
            }

            private bool KeepsRoomsReachable(int room, Candidate candidate, int[] pending)
            {
                for (int other = 0; other < placements.Length; other++)
                {
                    Placement placement = placements[other];
                    if (placement != null && pending[other] > 0
                        && CountOpenSockets(placement.Sockets, candidate, pending[other]) < pending[other])
                    {
                        return false;
                    }
                }

                int ownPending = pending[room];
                if (ownPending == 0)
                    return true;

                var ownSockets = candidate.Shape.Sockets.Select(socket => socket.Offset(candidate.Offset));
                return CountOpenSockets(ownSockets, null, ownPending) >= ownPending;
            }

            private int CountOpenSockets(IEnumerable<DoorSocket> sockets, Candidate candidate, int enough)
            {
                return CountSpacedSockets(sockets, socket => IsSocketOpen(socket, candidate), enough);
            }

            // Two neighbours behind one wall need at least three interior cells each plus a wall between
            // them, so only sockets at least DoorSpacing apart can serve different neighbours.
            private static int CountSpacedSockets(IEnumerable<DoorSocket> sockets, Func<DoorSocket, bool> usable, int enough)
            {
                var chosen = new List<GridPoint>();
                foreach (DoorSocket socket in sockets)
                {
                    if (chosen.Count >= enough)
                        break;
                    if (usable != null && !usable(socket))
                        continue;
                    if (chosen.All(cell => GridPoint.ChebyshevDistance(cell, socket.Cell) >= DoorSpacing))
                        chosen.Add(socket.Cell);
                }

                return chosen.Count;
            }

            // A neighbour attached through this socket would need the cell beyond the door and both
            // cells beside it as interior; none of them may be blocked (necessary, not sufficient).
            private bool IsSocketOpen(DoorSocket socket, Candidate candidate)
            {
                GridPoint side = socket.Direction.Perpendicular;
                return IsFreeForInterior(socket.Outside, candidate)
                       && IsFreeForInterior(socket.Outside + side, candidate)
                       && IsFreeForInterior(socket.Outside - side, candidate);
            }

            private bool IsFreeForInterior(GridPoint cell, Candidate candidate)
            {
                if (cell.X < 1 || cell.Y < 1 || cell.X > width - 2 || cell.Y > height - 2)
                    return false;
                if (blocked[cell.Y * width + cell.X] > 0)
                    return false;
                if (candidate == null)
                    return true;

                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (candidate.Shape.Contains(new GridPoint(cell.X + dx, cell.Y + dy) - candidate.Offset))
                            return false;
                    }
                }

                return true;
            }

            private void AddAnchorCandidates(int room, List<Candidate> candidates)
            {
                foreach (RoomShape shape in orientations[room])
                {
                    var offset = new GridPoint((width - shape.Width) / 2, (height - shape.Height) / 2);
                    if (!Fits(shape, offset))
                        continue;

                    candidates.Add(new Candidate
                    {
                        Shape = shape,
                        Offset = offset,
                        Doors = new List<PendingDoor>(),
                        Score = random.NextDouble() * settings.VariationWeight,
                        Order = candidates.Count
                    });
                }
            }

            private void AddAttachedCandidates(int room, List<int> placedNeighbours, List<Candidate> candidates)
            {
                int parent = placedNeighbours[0];
                Placement parentPlacement = placements[parent];
                foreach (RoomShape shape in orientations[room])
                {
                    foreach (DoorSocket socket in shape.Sockets)
                    {
                        foreach (DoorSocket parentSocket in parentPlacement.Sockets)
                        {
                            if (parentSocket.Direction != -socket.Direction)
                                continue;

                            GridPoint offset = parentSocket.Cell - socket.Cell;
                            if (!Fits(shape, offset))
                                continue;

                            var doors = new List<PendingDoor> { new PendingDoor(parent, parentSocket.Cell, socket.Direction) };
                            if (!TryAddExtraDoors(shape, offset, placedNeighbours, doors))
                                continue;

                            candidates.Add(new Candidate
                            {
                                Shape = shape,
                                Offset = offset,
                                Doors = doors,
                                Score = Score(shape, offset),
                                Order = candidates.Count
                            });
                        }
                    }
                }
            }

            // Every other already placed neighbour also needs a direct door in this placement.
            private bool TryAddExtraDoors(RoomShape shape, GridPoint offset, List<int> placedNeighbours, List<PendingDoor> doors)
            {
                for (int index = 1; index < placedNeighbours.Count; index++)
                {
                    int other = placedNeighbours[index];
                    bool found = false;
                    foreach (DoorSocket local in shape.Sockets)
                    {
                        DoorSocket socket = local.Offset(offset);
                        if (RoomAt(socket.Outside) != other
                            || !placements[other].SocketSet.Contains(new DoorSocket(socket.Cell, -socket.Direction))
                            || doors.Any(door => door.Cell == socket.Cell))
                        {
                            continue;
                        }

                        doors.Add(new PendingDoor(other, socket.Cell, socket.Direction));
                        found = true;
                        break;
                    }

                    if (!found)
                        return false;
                }

                return true;
            }

            private double Score(RoomShape shape, GridPoint offset)
            {
                int contact = 0;
                Bounds grown = bounds;
                foreach (GridPoint local in shape.Cells)
                {
                    GridPoint cell = local + offset;
                    grown = grown.Include(cell);
                    foreach (GridPoint direction in GridPoint.Cardinals)
                    {
                        if (RoomAt(cell + direction + direction) >= 0)
                            contact++;
                    }
                }

                return contact * settings.ContactWeight
                       - (grown.Area - bounds.Area) * settings.CompactnessWeight
                       + random.NextDouble() * settings.VariationWeight;
            }

            // Interior cells must stay inside the outer wall margin and at least two cells (one wall)
            // away from every other room's interior, diagonals included.
            private bool Fits(RoomShape shape, GridPoint offset)
            {
                foreach (GridPoint local in shape.Cells)
                {
                    GridPoint cell = local + offset;
                    if (cell.X < 1 || cell.Y < 1 || cell.X > width - 2 || cell.Y > height - 2)
                        return false;
                    if (blocked[cell.Y * width + cell.X] > 0)
                        return false;
                }

                return true;
            }

            private void Apply(int room, Candidate candidate)
            {
                var cells = candidate.Shape.Cells.Select(cell => cell + candidate.Offset).ToList();
                var sockets = candidate.Shape.Sockets.Select(socket => socket.Offset(candidate.Offset)).ToList();
                placements[room] = new Placement
                {
                    Shape = candidate.Shape,
                    Cells = cells,
                    Sockets = sockets,
                    SocketSet = new HashSet<DoorSocket>(sockets),
                    Doors = candidate.Doors,
                    PreviousBounds = bounds,
                    Min = new GridPoint(cells.Min(cell => cell.X), cells.Min(cell => cell.Y)),
                    Max = new GridPoint(cells.Max(cell => cell.X), cells.Max(cell => cell.Y))
                };

                foreach (GridPoint cell in cells)
                {
                    roomAt[cell.Y * width + cell.X] = room;
                    bounds = bounds.Include(cell);
                    MarkBlocked(cell, 1);
                }
            }

            private void Remove(int room)
            {
                Placement placement = placements[room];
                foreach (GridPoint cell in placement.Cells)
                {
                    roomAt[cell.Y * width + cell.X] = -1;
                    MarkBlocked(cell, -1);
                }

                bounds = placement.PreviousBounds;
                placements[room] = null;
            }

            private void MarkBlocked(GridPoint cell, int delta)
            {
                for (int y = Math.Max(0, cell.Y - 1); y <= Math.Min(height - 1, cell.Y + 1); y++)
                {
                    for (int x = Math.Max(0, cell.X - 1); x <= Math.Min(width - 1, cell.X + 1); x++)
                        blocked[y * width + x] += delta;
                }
            }

            private int RoomAt(GridPoint cell)
            {
                if (cell.X < 0 || cell.Y < 0 || cell.X >= width || cell.Y >= height)
                    return -1;

                return roomAt[cell.Y * width + cell.X];
            }
        }
    }
}
