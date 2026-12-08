using System;
using System.Collections.Generic;
using OsrDungeon.Generation;

namespace OsrDungeon
{
    /// <summary>A doorway in a generated layout: the door cell and the direction pointing out of its room.</summary>
    public readonly struct DoorSite
    {
        public DoorSite(GridPoint cell, GridPoint direction, int connectionId)
        {
            Cell = cell;
            Direction = direction;
            ConnectionId = connectionId;
        }

        public GridPoint Cell { get; }
        public GridPoint Direction { get; }
        public int ConnectionId { get; }

        /// <summary>True when the door sits in a wall running north-south (the passage runs east-west).</summary>
        public bool VerticalWall => Direction.X != 0;
    }

    /// <summary>
    /// Chooses what fills each doorway and where keys lie. Pure and seeded: the same layout, seed and
    /// weights always give the same doors and keys. Uses its own salts so it never shifts the layout.
    /// </summary>
    public static class DoorPlanner
    {
        private const int DoorSalt = 0x0D00;
        private const int KeySalt = 0x0CE7;

        public static IReadOnlyList<DoorSite> FindSites(DungeonLayout layout)
        {
            var sites = new List<DoorSite>();
            foreach (Connection connection in layout.Connections)
            {
                sites.Add(new DoorSite(connection.DoorCell, connection.Direction, connection.Id));
                if (connection.Type == ConnectionType.Corridor)
                    sites.Add(new DoorSite(connection.EndDoorCell, connection.EndDirection, connection.Id));
            }

            return sites;
        }

        /// <summary>Picks an index into <paramref name="weights"/> for each site.</summary>
        public static int[] PickVariants(int siteCount, IReadOnlyList<int> weights, int seed)
        {
            int total = 0;
            foreach (int weight in weights)
            {
                if (weight < 0)
                    throw new ArgumentException("Door weights must not be negative.", nameof(weights));
                total += weight;
            }

            if (total == 0)
                throw new ArgumentException("At least one door weight must be positive.", nameof(weights));

            var random = new SeededRandom(SeededRandom.Derive(seed, DoorSalt));
            var picks = new int[siteCount];
            for (int site = 0; site < siteCount; site++)
            {
                int roll = random.Next(total);
                int index = 0;
                while (roll >= weights[index])
                {
                    roll -= weights[index];
                    index++;
                }

                picks[site] = index;
            }

            return picks;
        }

        /// <summary>One key cell (the room's centre) in each of up to <paramref name="count"/> distinct non-entrance rooms.</summary>
        public static IReadOnlyList<GridPoint> PickKeyCells(DungeonLayout layout, int count, int seed)
        {
            var rooms = new List<RoomInstance>();
            foreach (RoomInstance room in layout.Rooms)
            {
                if (room.Id != layout.EntranceRoomId)
                    rooms.Add(room);
            }

            var random = new SeededRandom(SeededRandom.Derive(seed, KeySalt));
            int picked = Math.Min(Math.Max(count, 0), rooms.Count);
            var cells = new List<GridPoint>(picked);
            for (int i = 0; i < picked; i++)
            {
                int swap = i + random.Next(rooms.Count - i);
                (rooms[i], rooms[swap]) = (rooms[swap], rooms[i]);
                cells.Add(rooms[i].Center);
            }

            return cells;
        }
    }
}
