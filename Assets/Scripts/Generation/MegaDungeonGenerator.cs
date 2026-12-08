using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OsrDungeon.Generation
{
    /// <summary>A sector's place in the megadungeon.</summary>
    public sealed class SectorInfo
    {
        public SectorInfo(int id, GridPoint offset, GridPoint min, GridPoint max, IReadOnlyList<int> roomIds, int entranceRoomId)
        {
            Id = id;
            Offset = offset;
            Min = min;
            Max = max;
            RoomIds = roomIds;
            EntranceRoomId = entranceRoomId;
        }

        public int Id { get; }

        /// <summary>Translation applied to the sector's own (locally generated) layout.</summary>
        public GridPoint Offset { get; }

        /// <summary>Inclusive bounds of the sector's room interiors in dungeon coordinates.</summary>
        public GridPoint Min { get; }
        public GridPoint Max { get; }

        public GridPoint Center => new GridPoint((Min.X + Max.X) / 2, (Min.Y + Max.Y) / 2);
        public IReadOnlyList<int> RoomIds { get; }

        /// <summary>The sector's own entrance room (its request's EntranceIndex), as a global room ID.</summary>
        public int EntranceRoomId { get; }
    }

    public sealed class MegaDungeonReport
    {
        public int Seed;
        public int GeneratorVersion;
        public bool Success;
        public string FailureReason;
        public int SectorCount;
        public int SectorAttempts;
        public int RoutingAttempts;
        public int PackingAttempts;
        public readonly List<string> SectorFailures = new List<string>();
        public readonly List<string> CorridorFailures = new List<string>();
        public readonly List<string> ValidationErrors = new List<string>();
        public int SectorDoorCount;
        public int CorridorCount;
        public int CorridorCells;
        public LayoutMetrics Metrics;

        public override string ToString()
        {
            var builder = new StringBuilder();
            builder.Append($"Megadungeon seed {Seed} (generator v{GeneratorVersion}): {(Success ? "OK" : "FAILED")}");
            builder.Append($", sectors {SectorCount}, sector attempts {SectorAttempts}, packings {PackingAttempts}, routing attempts {RoutingAttempts}, sector doors {SectorDoorCount}, corridors {CorridorCount} ({CorridorCells} cells)");
            if (!string.IsNullOrEmpty(FailureReason))
                builder.Append($"{Environment.NewLine}Failure: {FailureReason}");
            foreach (string failure in SectorFailures)
                builder.Append($"{Environment.NewLine}  sector: {failure}");
            foreach (string failure in CorridorFailures)
                builder.Append($"{Environment.NewLine}  corridor: {failure}");
            foreach (string error in ValidationErrors)
                builder.Append($"{Environment.NewLine}  invalid: {error}");
            if (Metrics != null)
                builder.Append($"{Environment.NewLine}{Metrics}");
            return builder.ToString();
        }
    }

    public sealed class MegaDungeonResult
    {
        public MegaDungeonResult(DungeonLayout layout, IReadOnlyList<SectorInfo> sectors, MegaDungeonReport report)
        {
            Layout = layout;
            Sectors = sectors;
            Report = report;
        }

        /// <summary>The layout, or null when generation failed before producing one.</summary>
        public DungeonLayout Layout { get; }
        public IReadOnlyList<SectorInfo> Sectors { get; }
        public MegaDungeonReport Report { get; }
        public bool Success => Report.Success;
    }

    /// <summary>
    /// Hierarchical megadungeon generator: generates each sector's rooms with <see cref="DungeonGenerator"/>,
    /// packs the sectors as rigid groups as close together as <see cref="MegaDungeonSettings.SectorSpacing"/>
    /// allows, then joins linked sectors through a shared-wall door when two of their rooms touch, or
    /// otherwise an A*-routed corridor (<see cref="CorridorRouter"/>). A failing sector is retried alone.
    /// </summary>
    public sealed class MegaDungeonGenerator
    {
        /// <summary>Bump whenever a change alters the output for an existing seed.</summary>
        public const int Version = 1;

        private readonly MegaDungeonSettings settings;

        public MegaDungeonGenerator(MegaDungeonSettings settings)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>Generates a megadungeon from a random request built from the settings.</summary>
        public MegaDungeonResult Generate(int seed)
        {
            List<string> errors = settings.Validate();
            if (errors.Count > 0)
            {
                var report = new MegaDungeonReport { Seed = seed, GeneratorVersion = Version };
                report.FailureReason = "Invalid settings: " + string.Join(" ", errors);
                return new MegaDungeonResult(null, new SectorInfo[0], report);
            }

            return Generate(MegaDungeonRequest.CreateRandom(settings, seed), seed);
        }

        public MegaDungeonResult Generate(MegaDungeonRequest request, int seed)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            var report = new MegaDungeonReport { Seed = seed, GeneratorVersion = Version, SectorCount = request.Sectors.Count };
            List<string> inputErrors = settings.Validate().Concat(request.Validate()).ToList();
            if (inputErrors.Count > 0)
            {
                report.FailureReason = "Invalid input: " + string.Join(" ", inputErrors);
                return new MegaDungeonResult(null, new SectorInfo[0], report);
            }

            var random = new SeededRandom(seed);
            var localLayouts = new DungeonLayout[request.Sectors.Count];
            for (int sector = 0; sector < request.Sectors.Count; sector++)
            {
                localLayouts[sector] = GenerateSector(request.Sectors[sector], sector, seed, report);
                if (localLayouts[sector] == null)
                {
                    report.FailureReason = $"Sector {sector} could not be generated within {settings.MaxSectorAttempts} attempts.";
                    return new MegaDungeonResult(null, new SectorInfo[0], report);
                }
            }

            // Packing is cheap compared to sector generation, so a packing whose links cannot be realized
            // is retried with another seed before the whole megadungeon fails.
            List<SectorInfo> sectors = null;
            for (int packing = 0; packing < settings.MaxPackingAttempts; packing++)
            {
                report.PackingAttempts++;
                var packingRandom = packing == 0 ? random : new SeededRandom(SeededRandom.Derive(seed, 500 + packing));
                DungeonLayout layout = TryAssemble(request, localLayouts, packingRandom, seed, report, out sectors);
                if (layout == null)
                    continue;

                report.FailureReason = null;
                report.Metrics = LayoutMetrics.Compute(layout);
                report.Success = report.ValidationErrors.Count == 0;
                if (!report.Success)
                    report.FailureReason = "Generated megadungeon violates hard constraints (generator defect).";

                return new MegaDungeonResult(layout, sectors, report);
            }

            return new MegaDungeonResult(null, sectors ?? new List<SectorInfo>(), report);
        }

        private DungeonLayout TryAssemble(MegaDungeonRequest request, DungeonLayout[] localLayouts, SeededRandom random,
            int seed, MegaDungeonReport report, out List<SectorInfo> sectors)
        {
            GridPoint[] offsets = PackSectors(request, localLayouts, random);

            // Normalize so the outermost rooms keep a margin for outer walls and corridors running around.
            const int margin = 4;
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            for (int sector = 0; sector < localLayouts.Length; sector++)
            {
                foreach (RoomInstance room in localLayouts[sector].Rooms)
                {
                    minX = Math.Min(minX, room.Min.X + offsets[sector].X);
                    minY = Math.Min(minY, room.Min.Y + offsets[sector].Y);
                    maxX = Math.Max(maxX, room.Max.X + offsets[sector].X);
                    maxY = Math.Max(maxY, room.Max.Y + offsets[sector].Y);
                }
            }

            var shift = new GridPoint(margin - minX, margin - minY);
            int width = maxX - minX + 1 + margin * 2;
            int height = maxY - minY + 1 + margin * 2;

            var rooms = new List<RoomInstance>();
            var connections = new List<Connection>();
            sectors = new List<SectorInfo>();
            var flatRequest = new LayoutRequest();
            for (int sector = 0; sector < localLayouts.Length; sector++)
            {
                sectors.Add(AppendSector(localLayouts[sector], sector, offsets[sector] + shift, request.Sectors[sector],
                    rooms, connections, flatRequest));
            }

            List<ConnectionRequest> sectorLinks = request.SectorConnections.ToList();
            AddNearbyLoops(request, sectors, sectorLinks, random);

            // Corridors may not cross, so an early corridor can cut off a later link. When a required link
            // fails, routing restarts with the failed link moved to the front of the order.
            int requiredCount = request.SectorConnections.Count;
            List<int> routingOrder = Enumerable.Range(0, sectorLinks.Count).ToList();
            List<Connection> corridors = null;
            for (int attempt = 0; attempt < settings.MaxRoutingAttempts && corridors == null; attempt++)
            {
                report.RoutingAttempts++;
                corridors = RouteAll(rooms, sectors, sectorLinks, routingOrder, requiredCount, connections,
                    width, height, report, out int failedLink);
                if (corridors == null)
                {
                    routingOrder.Remove(failedLink);
                    routingOrder.Insert(0, failedLink);
                }
            }

            if (corridors == null)
            {
                report.FailureReason = $"Required sector links could not be realized within {settings.MaxRoutingAttempts} " +
                                       $"routing attempts on each of {report.PackingAttempts} packings.";
                return null;
            }

            report.SectorDoorCount = 0;
            report.CorridorCount = 0;
            report.CorridorCells = 0;
            foreach (Connection link in corridors)
            {
                connections.Add(link);
                flatRequest.Connect(link.RoomA, link.RoomB);
                if (link.Type == ConnectionType.Door)
                {
                    report.SectorDoorCount++;
                }
                else
                {
                    report.CorridorCount++;
                    report.CorridorCells += link.Path.Count;
                }
            }

            flatRequest.EntranceIndex = sectors[request.EntranceSector].EntranceRoomId;
            var layout = new DungeonLayout(seed, Version, width, height, rooms, connections, flatRequest.EntranceIndex);
            report.ValidationErrors.AddRange(LayoutValidator.Validate(layout, flatRequest));
            report.ValidationErrors.AddRange(ValidateSectorLinks(layout, request));
            return layout;
        }

        private List<Connection> RouteAll(List<RoomInstance> rooms, List<SectorInfo> sectors,
            List<ConnectionRequest> links, List<int> order, int requiredCount, List<Connection> doors,
            int width, int height, MegaDungeonReport report, out int failedLink)
        {
            var router = new CorridorRouter(width, height) { TurnCost = settings.CorridorTurnCost };
            foreach (RoomInstance room in rooms)
            {
                foreach (GridPoint cell in room.Cells)
                    router.BlockAround(cell);
            }

            var usedDoors = new HashSet<GridPoint>(doors.Select(connection => connection.DoorCell));
            var roomAt = new Dictionary<GridPoint, int>();
            foreach (RoomInstance room in rooms)
            {
                foreach (GridPoint cell in room.Cells)
                    roomAt[cell] = room.Id;
            }

            var corridors = new List<Connection>();

            // Required links first (in the given order), optional loops afterwards. A link prefers a door
            // in a wall shared by rooms of both sectors and falls back to a corridor.
            foreach (int index in order.Where(index => index < requiredCount).Concat(order.Where(index => index >= requiredCount)))
            {
                ConnectionRequest link = links[index];
                bool required = index < requiredCount;
                int id = doors.Count + corridors.Count;
                string routingNote = null;
                Connection corridor = FindSharedWallDoor(rooms, roomAt, sectors[link.A], sectors[link.B], usedDoors, id);
                if (corridor == null)
                {
                    corridor = RouteCorridor(router, rooms, sectors[link.A], sectors[link.B], usedDoors, id,
                        required ? int.MaxValue : settings.MaxLoopCorridorLength, out routingNote);
                }
                if (corridor != null)
                {
                    corridors.Add(corridor);
                    continue;
                }

                report.CorridorFailures.Add($"attempt {report.RoutingAttempts}, sectors {link.A}-{link.B}: {routingNote}" +
                                            (required ? string.Empty : " (optional loop skipped)"));
                if (required)
                {
                    failedLink = index;
                    return null;
                }
            }

            failedLink = -1;
            return corridors;
        }

        // Packs sectors as rigid groups, breadth-first from the entrance sector. Each sector is moved next
        // to its already placed parent: candidate offsets are scored for compactness (growth of the overall
        // bounding box, distance to the mass centre) and contact, then the best offset whose rooms keep
        // SectorSpacing free cells from every other sector's rooms wins.
        private GridPoint[] PackSectors(MegaDungeonRequest request, DungeonLayout[] layouts, SeededRandom random)
        {
            int count = layouts.Length;
            int clearance = settings.SectorSpacing;
            var offsets = new GridPoint[count];
            var placed = new bool[count];
            var blocked = new HashSet<GridPoint>();
            var owner = new Dictionary<GridPoint, int>();
            var socketsAt = new Dictionary<GridPoint, GridPoint>();
            var sectorSockets = new List<DoorSocket>[count];
            Bounds all = Bounds.Empty;
            long sumX = 0, sumY = 0, cellCount = 0;

            void Place(int sector, GridPoint offset)
            {
                offsets[sector] = offset;
                placed[sector] = true;
                foreach (RoomInstance room in layouts[sector].Rooms)
                {
                    foreach (GridPoint local in room.Cells)
                    {
                        GridPoint cell = local + offset;
                        owner[cell] = sector;
                        all = all.Include(cell);
                        sumX += cell.X;
                        sumY += cell.Y;
                        cellCount++;
                        for (int dy = -clearance; dy <= clearance; dy++)
                        {
                            for (int dx = -clearance; dx <= clearance; dx++)
                                blocked.Add(new GridPoint(cell.X + dx, cell.Y + dy));
                        }
                    }

                    foreach (DoorSocket socket in room.Sockets)
                        socketsAt[socket.Cell + offset] = socket.Direction;
                }

                sectorSockets[sector] = layouts[sector].Rooms.SelectMany(room => room.Sockets)
                    .Select(socket => socket.Offset(offset)).ToList();
            }

            List<int> order = SectorOrder(request);
            Bounds first = LocalBounds(layouts[order[0]]);
            Place(order[0], new GridPoint(-(first.MinX + first.MaxX) / 2, -(first.MinY + first.MaxY) / 2));

            foreach (int sector in order.Skip(1))
            {
                int parent = order.First(other => placed[other] && request.HasSectorConnection(other, sector));
                Bounds parentBounds = SectorBounds(layouts[parent], offsets[parent]);
                Bounds local = LocalBounds(layouts[sector]);
                var centre = new GridPoint((int)(sumX / cellCount), (int)(sumY / cellCount));
                GridPoint? aligned = settings.SectorSpacing <= 1
                    ? FindDoorAlignedOffset(layouts[sector], sectorSockets[parent], all, centre, blocked, owner, parent, random)
                    : null;
                GridPoint offset = aligned ?? FindPackedOffset(layouts[sector], local, parentBounds, all, centre, blocked,
                    owner, socketsAt, parent, random);
                Place(sector, offset);
            }

            return offsets;
        }

        // Spacing 1 only: placements where one of the sector's door sockets meets a free socket of the
        // parent sector across a shared wall, so the link can be a direct door. Null if none is valid.
        private GridPoint? FindDoorAlignedOffset(DungeonLayout layout, List<DoorSocket> parentSockets, Bounds all,
            GridPoint centre, HashSet<GridPoint> blocked, Dictionary<GridPoint, int> owner, int parentSector,
            SeededRandom random)
        {
            List<GridPoint> cells = layout.Rooms.SelectMany(room => room.Cells).ToList();
            Bounds local = LocalBounds(layout);
            var tried = new HashSet<GridPoint>();
            GridPoint? best = null;
            double bestScore = double.MaxValue;
            foreach (DoorSocket parentSocket in parentSockets)
            {
                if (owner.ContainsKey(parentSocket.Outside))
                    continue;

                foreach (RoomInstance room in layout.Rooms)
                {
                    foreach (DoorSocket socket in room.Sockets)
                    {
                        if (socket.Direction != -parentSocket.Direction)
                            continue;

                        GridPoint offset = parentSocket.Cell - socket.Cell;
                        if (!tried.Add(offset) || !cells.All(cell => !blocked.Contains(cell + offset)))
                            continue;

                        Bounds grown = all.Include(new GridPoint(local.MinX + offset.X, local.MinY + offset.Y))
                            .Include(new GridPoint(local.MaxX + offset.X, local.MaxY + offset.Y));
                        double dx = (local.MinX + local.MaxX) * 0.5 + offset.X - centre.X;
                        double dy = (local.MinY + local.MaxY) * 0.5 + offset.Y - centre.Y;
                        double score = (grown.Area - all.Area) * settings.PackingCompactness
                                       + Math.Sqrt(dx * dx + dy * dy)
                                       - Contact(layout, offset, owner, parentSector) * settings.PackingContact
                                       + random.NextDouble() * settings.PackingVariation;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            best = offset;
                        }
                    }
                }
            }

            return best;
        }

        private GridPoint FindPackedOffset(DungeonLayout layout, Bounds local, Bounds parent, Bounds all, GridPoint centre,
            HashSet<GridPoint> blocked, Dictionary<GridPoint, int> owner, Dictionary<GridPoint, GridPoint> socketsAt,
            int parentSector, SeededRandom random)
        {
            List<GridPoint> cells = layout.Rooms.SelectMany(room => room.Cells).ToList();
            int localWidth = local.MaxX - local.MinX + 1;
            int localHeight = local.MaxY - local.MinY + 1;

            for (int reach = settings.SectorSpacing + 2; ; reach *= 2)
            {
                // Offsets that put the sector's bounds within `reach` cells of the parent's bounds.
                var candidates = new List<(double Score, int Order, GridPoint Offset)>();
                for (int x = parent.MinX - localWidth - reach; x <= parent.MaxX + reach; x++)
                {
                    for (int y = parent.MinY - localHeight - reach; y <= parent.MaxY + reach; y++)
                    {
                        var offset = new GridPoint(x - local.MinX, y - local.MinY);
                        Bounds grown = all.Include(new GridPoint(x, y)).Include(new GridPoint(x + localWidth - 1, y + localHeight - 1));
                        double dx = x + localWidth * 0.5 - centre.X;
                        double dy = y + localHeight * 0.5 - centre.Y;
                        double score = (grown.Area - all.Area) * settings.PackingCompactness
                                       + Math.Sqrt(dx * dx + dy * dy)
                                       + random.NextDouble() * settings.PackingVariation;
                        candidates.Add((score, candidates.Count, offset));
                    }
                }

                candidates.Sort((a, b) => a.Score != b.Score ? a.Score.CompareTo(b.Score) : a.Order.CompareTo(b.Order));

                // Among the first valid placements, prefer touching the parent and, when sectors may share
                // walls, aligning door sockets so a direct door is possible.
                GridPoint best = default;
                double bestScore = double.MaxValue;
                int valid = 0;
                foreach (var candidate in candidates)
                {
                    double score = candidate.Score;
                    GridPoint offset = candidate.Offset;
                    if (!cells.All(cell => !blocked.Contains(cell + offset)))
                        continue;

                    double adjusted = score - Contact(layout, offset, owner, parentSector) * settings.PackingContact;
                    if (settings.SectorSpacing <= 1 && HasAlignedDoor(layout, offset, owner, socketsAt, parentSector))
                        adjusted -= settings.PackingDoorBonus;

                    if (adjusted < bestScore)
                    {
                        bestScore = adjusted;
                        best = offset;
                    }

                    if (++valid >= settings.PackingCandidates)
                        break;
                }

                if (valid > 0)
                    return best;
            }
        }

        // Interior cells facing the parent sector across exactly SectorSpacing free cells.
        private int Contact(DungeonLayout layout, GridPoint offset, Dictionary<GridPoint, int> owner, int parentSector)
        {
            int distance = settings.SectorSpacing + 1;
            int contact = 0;
            foreach (RoomInstance room in layout.Rooms)
            {
                foreach (GridPoint local in room.Cells)
                {
                    GridPoint cell = local + offset;
                    foreach (GridPoint direction in GridPoint.Cardinals)
                    {
                        var target = new GridPoint(cell.X + direction.X * distance, cell.Y + direction.Y * distance);
                        if (owner.TryGetValue(target, out int sector) && sector == parentSector)
                            contact++;
                    }
                }
            }

            return contact;
        }

        private static bool HasAlignedDoor(DungeonLayout layout, GridPoint offset, Dictionary<GridPoint, int> owner,
            Dictionary<GridPoint, GridPoint> socketsAt, int parentSector)
        {
            foreach (RoomInstance room in layout.Rooms)
            {
                foreach (DoorSocket socket in room.Sockets)
                {
                    GridPoint cell = socket.Cell + offset;
                    if (socketsAt.TryGetValue(cell, out GridPoint direction) && direction == -socket.Direction
                        && owner.TryGetValue(cell + socket.Direction, out int sector) && sector == parentSector)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static List<int> SectorOrder(MegaDungeonRequest request)
        {
            var order = new List<int> { request.EntranceSector };
            var seen = new HashSet<int> { request.EntranceSector };
            for (int index = 0; index < order.Count; index++)
            {
                IEnumerable<int> children = request.SectorConnections
                    .Where(link => link.A == order[index] || link.B == order[index])
                    .Select(link => link.A == order[index] ? link.B : link.A)
                    .OrderBy(child => child);
                foreach (int child in children)
                {
                    if (seen.Add(child))
                        order.Add(child);
                }
            }

            return order;
        }

        private static Bounds LocalBounds(DungeonLayout layout) => SectorBounds(layout, GridPoint.Zero);

        private static Bounds SectorBounds(DungeonLayout layout, GridPoint offset)
        {
            Bounds bounds = Bounds.Empty;
            foreach (RoomInstance room in layout.Rooms)
            {
                bounds = bounds.Include(room.Min + offset);
                bounds = bounds.Include(room.Max + offset);
            }

            return bounds;
        }

        // Loops are only offered between sectors whose rooms are close, so the extra link stays short.
        private void AddNearbyLoops(MegaDungeonRequest request, List<SectorInfo> sectors, List<ConnectionRequest> links,
            SeededRandom random)
        {
            int near = settings.SectorSpacing + 4;
            var candidates = new List<ConnectionRequest>();
            for (int a = 0; a < sectors.Count; a++)
            {
                for (int b = a + 1; b < sectors.Count; b++)
                {
                    int gapX = Math.Max(sectors[a].Min.X - sectors[b].Max.X, sectors[b].Min.X - sectors[a].Max.X);
                    int gapY = Math.Max(sectors[a].Min.Y - sectors[b].Max.Y, sectors[b].Min.Y - sectors[a].Max.Y);
                    if (Math.Max(gapX, gapY) <= near && !request.HasSectorConnection(a, b))
                        candidates.Add(new ConnectionRequest(a, b));
                }
            }

            for (int added = 0; added < settings.ExtraSectorConnections && candidates.Count > 0; added++)
            {
                int pick = random.Next(candidates.Count);
                links.Add(candidates[pick]);
                candidates.RemoveAt(pick);
            }
        }

        private struct Bounds
        {
            public static readonly Bounds Empty = new Bounds { IsEmpty = true };

            public bool IsEmpty;
            public int MinX, MinY, MaxX, MaxY;

            public long Area => IsEmpty ? 0 : (long)(MaxX - MinX + 1) * (MaxY - MinY + 1);

            public Bounds Include(GridPoint cell)
            {
                if (IsEmpty)
                    return new Bounds { MinX = cell.X, MinY = cell.Y, MaxX = cell.X, MaxY = cell.Y };

                return new Bounds
                {
                    MinX = Math.Min(MinX, cell.X), MinY = Math.Min(MinY, cell.Y),
                    MaxX = Math.Max(MaxX, cell.X), MaxY = Math.Max(MaxY, cell.Y)
                };
            }
        }

        private DungeonLayout GenerateSector(LayoutRequest sectorRequest, int sector, int seed, MegaDungeonReport report)
        {
            DungeonGenerationSettings sectorSettings = settings.Rooms.Clone();
            sectorSettings.Width = settings.SectorSize;
            sectorSettings.Height = settings.SectorSize;
            var generator = new DungeonGenerator(sectorSettings);
            for (int attempt = 0; attempt < settings.MaxSectorAttempts; attempt++)
            {
                report.SectorAttempts++;
                int sectorSeed = SeededRandom.Derive(seed, 1000 + sector * 16 + attempt);
                GenerationResult result = generator.Generate(sectorRequest, sectorSeed);
                if (result.Success)
                    return result.Layout;

                report.SectorFailures.Add($"sector {sector} seed {sectorSeed}: {result.Report.FailureReason}");
            }

            return null;
        }

        private static SectorInfo AppendSector(DungeonLayout sectorLayout, int sector, GridPoint offset,
            LayoutRequest sectorRequest, List<RoomInstance> rooms, List<Connection> connections, LayoutRequest flatRequest)
        {
            int firstId = rooms.Count;
            var roomIds = new List<int>();
            var min = new GridPoint(int.MaxValue, int.MaxValue);
            var max = new GridPoint(int.MinValue, int.MinValue);
            foreach (RoomInstance room in sectorLayout.Rooms)
            {
                int id = firstId + room.Id;
                roomIds.Add(id);
                var placed = new RoomInstance(id, $"S{sector}.{room.Key}", room.Shape, room.Cells.Select(cell => cell + offset), sector);
                rooms.Add(placed);
                flatRequest.AddRoom(placed.Key);
                min = new GridPoint(Math.Min(min.X, placed.Min.X), Math.Min(min.Y, placed.Min.Y));
                max = new GridPoint(Math.Max(max.X, placed.Max.X), Math.Max(max.Y, placed.Max.Y));
            }

            foreach (Connection connection in sectorLayout.Connections)
            {
                connections.Add(new Connection(connections.Count, firstId + connection.RoomA, firstId + connection.RoomB,
                    ConnectionType.Door, connection.DoorCell + offset, connection.Direction));
                flatRequest.Connect(firstId + connection.RoomA, firstId + connection.RoomB);
            }

            return new SectorInfo(sector, offset, min, max, roomIds, firstId + sectorRequest.EntranceIndex);
        }

        // A door in a wall shared by a room of each sector, closest to the middle between the sectors.
        private static Connection FindSharedWallDoor(List<RoomInstance> rooms, Dictionary<GridPoint, int> roomAt,
            SectorInfo from, SectorInfo to, HashSet<GridPoint> usedDoors, int connectionId)
        {
            var middle = new GridPoint((from.Center.X + to.Center.X) / 2, (from.Center.Y + to.Center.Y) / 2);
            Connection best = null;
            int bestDistance = int.MaxValue;
            foreach (int roomId in from.RoomIds)
            {
                foreach (DoorSocket socket in rooms[roomId].Sockets)
                {
                    if (!roomAt.TryGetValue(socket.Outside, out int otherId) || rooms[otherId].SectorId != to.Id
                        || !rooms[otherId].Sockets.Contains(new DoorSocket(socket.Cell, -socket.Direction))
                        || usedDoors.Contains(socket.Cell))
                    {
                        continue;
                    }

                    int distance = Math.Abs(socket.Cell.X - middle.X) + Math.Abs(socket.Cell.Y - middle.Y);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = new Connection(connectionId, roomId, otherId, ConnectionType.Door, socket.Cell, socket.Direction);
                    }
                }
            }

            if (best != null)
                usedDoors.Add(best.DoorCell);

            return best;
        }

        // Tries the closest pairs of free door sockets facing each other's sector, shortest first.
        private Connection RouteCorridor(CorridorRouter router, List<RoomInstance> rooms, SectorInfo from, SectorInfo to,
            HashSet<GridPoint> usedDoors, int connectionId, int maxLength, out string note)
        {
            List<(RoomInstance Room, DoorSocket Socket)> fromSockets = FacingSockets(router, rooms, from, to, usedDoors);
            List<(RoomInstance Room, DoorSocket Socket)> toSockets = FacingSockets(router, rooms, to, from, usedDoors);
            var pairs = new List<(int Distance, int Order, int From, int To)>();
            for (int a = 0; a < fromSockets.Count; a++)
            {
                for (int b = 0; b < toSockets.Count; b++)
                {
                    GridPoint start = fromSockets[a].Socket.Outside;
                    GridPoint end = toSockets[b].Socket.Outside;
                    pairs.Add((Math.Abs(start.X - end.X) + Math.Abs(start.Y - end.Y), pairs.Count, a, b));
                }
            }

            pairs.Sort((x, y) => x.Distance != y.Distance ? x.Distance.CompareTo(y.Distance) : x.Order.CompareTo(y.Order));
            foreach (var pair in pairs.Take(settings.CorridorCandidatePairs))
            {
                (RoomInstance roomA, DoorSocket socketA) = fromSockets[pair.From];
                (RoomInstance roomB, DoorSocket socketB) = toSockets[pair.To];
                List<GridPoint> path = router.FindPath(socketA.Outside, socketA.Direction, socketB.Outside);
                if (path == null || path.Count > maxLength)
                    continue;

                foreach (GridPoint cell in path)
                    router.BlockAround(cell);

                usedDoors.Add(socketA.Cell);
                usedDoors.Add(socketB.Cell);
                note = null;
                return Connection.CreateCorridor(connectionId, roomA.Id, roomB.Id, socketA, socketB, path);
            }

            note = $"no route between {Math.Min(pairs.Count, settings.CorridorCandidatePairs)} closest door pairs " +
                   $"({fromSockets.Count} and {toSockets.Count} free facing sockets)";
            return null;
        }

        private static List<(RoomInstance Room, DoorSocket Socket)> FacingSockets(CorridorRouter router,
            List<RoomInstance> rooms, SectorInfo sector, SectorInfo other, HashSet<GridPoint> usedDoors)
        {
            int towardX = Math.Sign(other.Center.X - sector.Center.X);
            int towardY = Math.Sign(other.Center.Y - sector.Center.Y);
            var result = new List<(RoomInstance, DoorSocket)>();
            foreach (int roomId in sector.RoomIds)
            {
                RoomInstance room = rooms[roomId];
                foreach (DoorSocket socket in room.Sockets)
                {
                    bool facing = socket.Direction.X * towardX + socket.Direction.Y * towardY > 0;
                    if (facing && !usedDoors.Contains(socket.Cell) && router.IsFree(socket.Outside)
                        && !usedDoors.Contains(socket.Cell + socket.Direction.Perpendicular)
                        && !usedDoors.Contains(socket.Cell - socket.Direction.Perpendicular))
                    {
                        result.Add((room, socket));
                    }
                }
            }

            return result;
        }

        private static List<string> ValidateSectorLinks(DungeonLayout layout, MegaDungeonRequest request)
        {
            var errors = new List<string>();
            foreach (ConnectionRequest link in request.SectorConnections)
            {
                bool realized = layout.Connections.Any(connection =>
                {
                    int sectorA = layout.Rooms[connection.RoomA].SectorId;
                    int sectorB = layout.Rooms[connection.RoomB].SectorId;
                    return (sectorA == link.A && sectorB == link.B) || (sectorA == link.B && sectorB == link.A);
                });

                if (!realized)
                    errors.Add($"Required sector connection {link.A}-{link.B} has no door or corridor.");
            }

            return errors;
        }
    }
}
