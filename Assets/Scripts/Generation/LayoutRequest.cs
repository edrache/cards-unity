using System;
using System.Collections.Generic;

namespace OsrDungeon.Generation
{
    /// <summary>One room the generator must place. Size and shape fields are optional overrides.</summary>
    public sealed class RoomRequest
    {
        public RoomRequest(string key)
        {
            Key = key;
        }

        /// <summary>Human-readable label (later: the room type identifier).</summary>
        public string Key { get; }

        /// <summary>Shape kinds this room may use. Null or empty means "use the settings weights".</summary>
        public ShapeKind[] AllowedShapes { get; set; }

        /// <summary>Bounding-box size override; zero means "use the settings range".</summary>
        public int MinSize { get; set; }
        public int MaxSize { get; set; }
    }

    /// <summary>A required direct doorway between two requested rooms (indices into Rooms).</summary>
    public readonly struct ConnectionRequest
    {
        public readonly int A;
        public readonly int B;

        public ConnectionRequest(int a, int b)
        {
            A = a;
            B = b;
        }

        public bool Joins(int room, int other) => (A == room && B == other) || (A == other && B == room);
    }

    /// <summary>
    /// The functional graph handed to the generator: nodes are rooms, edges are required doorways.
    /// Iteration 1 realizes every edge as a shared-wall door.
    /// </summary>
    public sealed class LayoutRequest
    {
        public List<RoomRequest> Rooms { get; } = new List<RoomRequest>();
        public List<ConnectionRequest> Connections { get; } = new List<ConnectionRequest>();
        public int EntranceIndex { get; set; }

        public int AddRoom(string key)
        {
            Rooms.Add(new RoomRequest(key));
            return Rooms.Count - 1;
        }

        public void Connect(int a, int b) => Connections.Add(new ConnectionRequest(a, b));

        /// <summary>
        /// Random spanning tree over <paramref name="roomCount"/> rooms plus
        /// <paramref name="extraConnections"/> loop edges. Used by tests and the debug view.
        /// <paramref name="maxTreeDegree"/> (0 = unlimited, otherwise at least 2) caps how many tree
        /// edges one room may have; hubs with many doors are hard to pack.
        /// </summary>
        public static LayoutRequest CreateRandom(int roomCount, int extraConnections, int seed, int maxTreeDegree = 0)
        {
            if (roomCount < 1)
                throw new ArgumentOutOfRangeException(nameof(roomCount));
            if (maxTreeDegree == 1)
                throw new ArgumentOutOfRangeException(nameof(maxTreeDegree));

            var random = new SeededRandom(SeededRandom.Derive(seed, 0x51A7));
            var request = new LayoutRequest();
            for (int index = 0; index < roomCount; index++)
                request.AddRoom($"R{index}");

            var degree = new int[roomCount];
            var eligible = new List<int>();
            for (int index = 1; index < roomCount; index++)
            {
                int parent;
                if (maxTreeDegree <= 0)
                {
                    parent = random.Next(index);
                }
                else
                {
                    eligible.Clear();
                    for (int candidate = 0; candidate < index; candidate++)
                    {
                        if (degree[candidate] < maxTreeDegree)
                            eligible.Add(candidate);
                    }

                    parent = eligible[random.Next(eligible.Count)];
                }

                degree[parent]++;
                degree[index]++;
                request.Connect(parent, index);
            }

            for (int attempt = 0; attempt < extraConnections * 8 && extraConnections > 0; attempt++)
            {
                int a = random.Next(roomCount);
                int b = random.Next(roomCount);
                if (a == b || request.HasConnection(a, b))
                    continue;

                request.Connect(a, b);
                if (--extraConnections == 0)
                    break;
            }

            return request;
        }

        public bool HasConnection(int a, int b)
        {
            foreach (ConnectionRequest connection in Connections)
            {
                if (connection.Joins(a, b))
                    return true;
            }

            return false;
        }

        public List<string> Validate()
        {
            var errors = new List<string>();
            if (Rooms.Count == 0)
                errors.Add("The request contains no rooms.");
            if (EntranceIndex < 0 || EntranceIndex >= Rooms.Count)
                errors.Add($"Entrance index {EntranceIndex} is out of range.");

            foreach (ConnectionRequest connection in Connections)
            {
                if (connection.A < 0 || connection.B < 0 || connection.A >= Rooms.Count || connection.B >= Rooms.Count)
                    errors.Add($"Connection {connection.A}-{connection.B} references a missing room.");
                else if (connection.A == connection.B)
                    errors.Add($"Connection {connection.A}-{connection.B} links a room to itself.");
            }

            if (errors.Count > 0)
                return errors;

            var reached = new HashSet<int> { EntranceIndex };
            var open = new Queue<int>();
            open.Enqueue(EntranceIndex);
            while (open.Count > 0)
            {
                int room = open.Dequeue();
                foreach (ConnectionRequest connection in Connections)
                {
                    int other = connection.A == room ? connection.B : connection.B == room ? connection.A : -1;
                    if (other >= 0 && reached.Add(other))
                        open.Enqueue(other);
                }
            }

            for (int index = 0; index < Rooms.Count; index++)
            {
                if (!reached.Contains(index))
                    errors.Add($"Room {index} ({Rooms[index].Key}) is not connected to the entrance in the request graph.");
            }

            return errors;
        }
    }
}
