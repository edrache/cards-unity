using System;
using System.Collections.Generic;

namespace OsrDungeon
{
    /// <summary>Index fixed footprints once. A long wall can cross many sectors but is returned only once.</summary>
    public sealed class SightSectors<T>
    {
        private const float Pitch = 5f;
        private readonly Dictionary<(int, int), List<T>> sectors = new();
        private readonly HashSet<T> seen = new();
        private readonly List<T> selected = new();
        private (int, int, int, int)? previous;

        public IReadOnlyList<T> Selected => selected;

        private static int Sector(float coordinate) => (int)Math.Floor(coordinate / Pitch);

        public void Add(T item, float left, float bottom, float right, float top)
        {
            previous = null;
            for (int y = Sector(bottom); y <= Sector(top); y++)
            for (int x = Sector(left); x <= Sector(right); x++)
            {
                if (!sectors.TryGetValue((x, y), out var bucket))
                    sectors.Add((x, y), bucket = new List<T>());
                bucket.Add(item);
            }
        }

        public bool Select(float left, float bottom, float right, float top)
        {
            int x0 = Sector(left), x1 = Sector(right), y0 = Sector(bottom), y1 = Sector(top);
            if (previous == (x0, y0, x1, y1)) return false;
            previous = (x0, y0, x1, y1);
            selected.Clear();
            seen.Clear();
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (!sectors.TryGetValue((x, y), out var bucket)) continue;
                foreach (T item in bucket)
                    if (seen.Add(item)) selected.Add(item);
            }
            return true;
        }
    }
}
