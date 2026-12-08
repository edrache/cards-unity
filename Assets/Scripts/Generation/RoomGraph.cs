using System;
using System.Collections.Generic;
using System.Linq;

namespace OsrDungeon.Generation
{
    /// <summary>Graph queries over the realized connections of a layout (rooms are nodes).</summary>
    public static class RoomGraph
    {
        public static HashSet<int> Reachable(DungeonLayout layout, int start)
        {
            return new HashSet<int>(Distances(layout, start).Keys);
        }

        /// <summary>Breadth-first distance in doorways from <paramref name="start"/> to every reachable room.</summary>
        public static Dictionary<int, int> Distances(DungeonLayout layout, int start)
        {
            var distances = new Dictionary<int, int> { [start] = 0 };
            var open = new Queue<int>();
            open.Enqueue(start);
            while (open.Count > 0)
            {
                int room = open.Dequeue();
                foreach (Connection connection in layout.GetConnections(room))
                {
                    int other = connection.Other(room);
                    if (!distances.ContainsKey(other))
                    {
                        distances[other] = distances[room] + 1;
                        open.Enqueue(other);
                    }
                }
            }

            return distances;
        }

        /// <summary>Cycle rank E - V + C: the number of independent loops.</summary>
        public static int CycleRank(DungeonLayout layout)
        {
            var unvisited = new HashSet<int>(layout.Rooms.Select(room => room.Id));
            int components = 0;
            while (unvisited.Count > 0)
            {
                components++;
                int start = unvisited.Min();
                unvisited.ExceptWith(Reachable(layout, start));
            }

            return layout.Connections.Count - layout.Rooms.Count + components;
        }

        /// <summary>Rooms whose removal disconnects the room graph (Tarjan).</summary>
        public static List<int> ArticulationPoints(DungeonLayout layout)
        {
            var discovery = new Dictionary<int, int>();
            var low = new Dictionary<int, int>();
            var result = new SortedSet<int>();
            int time = 0;

            void Visit(int room, int parentConnection)
            {
                discovery[room] = low[room] = time++;
                int children = 0;
                foreach (Connection connection in layout.GetConnections(room))
                {
                    if (connection.Id == parentConnection)
                        continue;

                    int other = connection.Other(room);
                    if (discovery.TryGetValue(other, out int seen))
                    {
                        low[room] = Math.Min(low[room], seen);
                        continue;
                    }

                    children++;
                    Visit(other, connection.Id);
                    low[room] = Math.Min(low[room], low[other]);
                    if (parentConnection >= 0 && low[other] >= discovery[room])
                        result.Add(room);
                }

                if (parentConnection < 0 && children > 1)
                    result.Add(room);
            }

            foreach (RoomInstance room in layout.Rooms.OrderBy(room => room.Id))
            {
                if (!discovery.ContainsKey(room.Id))
                    Visit(room.Id, -1);
            }

            return result.ToList();
        }
    }
}
