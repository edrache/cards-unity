using System.Collections.Generic;
using System.Linq;

namespace OsrDungeon.Generation
{
    internal static class GridUtility
    {
        /// <summary>True when every cell can reach every other cell through orthogonal steps.</summary>
        public static bool IsConnected(ICollection<GridPoint> cells)
        {
            if (cells.Count == 0)
                return false;

            var set = cells as HashSet<GridPoint> ?? new HashSet<GridPoint>(cells);
            return FloodFill(set, cells.First()).Count == set.Count;
        }

        public static HashSet<GridPoint> FloodFill(HashSet<GridPoint> cells, GridPoint start)
        {
            var visited = new HashSet<GridPoint> { start };
            var open = new Queue<GridPoint>();
            open.Enqueue(start);
            while (open.Count > 0)
            {
                GridPoint current = open.Dequeue();
                foreach (GridPoint direction in GridPoint.Cardinals)
                {
                    GridPoint next = current + direction;
                    if (cells.Contains(next) && visited.Add(next))
                        open.Enqueue(next);
                }
            }

            return visited;
        }
    }
}
