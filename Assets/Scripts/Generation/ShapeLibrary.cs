using System;
using System.Collections.Generic;
using System.Linq;

namespace OsrDungeon.Generation
{
    /// <summary>
    /// Builds parameterized room masks. Every factory returns a connected mask with at least one door
    /// socket, or falls back to a rectangle when the requested size cannot express the shape.
    /// </summary>
    public static class ShapeLibrary
    {
        private const int IrregularAttempts = 8;

        public static RoomShape Create(ShapeKind kind, int minSize, int maxSize, SeededRandom random)
        {
            minSize = Math.Max(3, minSize);
            maxSize = Math.Max(minSize, maxSize);

            RoomShape shape;
            switch (kind)
            {
                case ShapeKind.LShape: shape = CreateL(minSize, maxSize, random); break;
                case ShapeKind.TShape: shape = CreateT(minSize, maxSize, random); break;
                case ShapeKind.Chamfered: shape = CreateChamfered(minSize, maxSize, random); break;
                case ShapeKind.Irregular: shape = CreateIrregular(minSize, maxSize, random); break;
                default: shape = null; break;
            }

            return shape != null && shape.Sockets.Count > 0 ? shape : CreateRectangle(minSize, maxSize, random);
        }

        public static RoomShape Rectangle(int width, int height)
        {
            return RoomShape.FromCells(ShapeKind.Rectangle, Box(0, 0, width, height));
        }

        private static RoomShape CreateRectangle(int minSize, int maxSize, SeededRandom random)
        {
            return Rectangle(random.Range(minSize, maxSize), random.Range(minSize, maxSize));
        }

        // An L is a box with one corner box removed; both arms stay at least two cells wide.
        private static RoomShape CreateL(int minSize, int maxSize, SeededRandom random)
        {
            int min = Math.Max(minSize, 5);
            if (maxSize < min)
                return null;

            int width = random.Range(min, maxSize);
            int height = random.Range(min, maxSize);
            int cutWidth = random.Range(2, width - 3);
            int cutHeight = random.Range(2, height - 3);
            var cut = new HashSet<GridPoint>(Box(width - cutWidth, height - cutHeight, cutWidth, cutHeight));
            return RoomShape.FromCells(ShapeKind.LShape, Box(0, 0, width, height).Where(cell => !cut.Contains(cell)));
        }

        // A T is a full-width bar on top of a narrower stem.
        private static RoomShape CreateT(int minSize, int maxSize, SeededRandom random)
        {
            int min = Math.Max(minSize, 6);
            if (maxSize < min)
                return null;

            int width = random.Range(min, maxSize);
            int height = random.Range(Math.Max(minSize, 5), maxSize);
            int barHeight = random.Range(2, height - 3);
            int stemWidth = random.Range(3, width - 2);
            int stemOffset = random.Range(1, width - stemWidth - 1);
            IEnumerable<GridPoint> bar = Box(0, height - barHeight, width, barHeight);
            IEnumerable<GridPoint> stem = Box(stemOffset, 0, stemWidth, height - barHeight);
            return RoomShape.FromCells(ShapeKind.TShape, bar.Concat(stem));
        }

        // A box with triangular corner cuts (octagonal when the cuts are large).
        private static RoomShape CreateChamfered(int minSize, int maxSize, SeededRandom random)
        {
            int min = Math.Max(minSize, 5);
            if (maxSize < min)
                return null;

            int width = random.Range(min, maxSize);
            int height = random.Range(min, maxSize);
            int cut = random.Range(1, Math.Max(1, Math.Min(width, height) / 3));
            return RoomShape.FromCells(ShapeKind.Chamfered, Box(0, 0, width, height).Where(cell =>
            {
                int left = cell.X;
                int right = width - 1 - cell.X;
                int bottom = cell.Y;
                int top = height - 1 - cell.Y;
                return left + bottom >= cut && right + bottom >= cut && left + top >= cut && right + top >= cut;
            }));
        }

        // A blob grown from the centre of a box, then smoothed and hole-filled.
        private static RoomShape CreateIrregular(int minSize, int maxSize, SeededRandom random)
        {
            int min = Math.Max(minSize, 5);
            if (maxSize < min)
                return null;

            for (int attempt = 0; attempt < IrregularAttempts; attempt++)
            {
                int width = random.Range(min, maxSize);
                int height = random.Range(min, maxSize);
                HashSet<GridPoint> cells = GrowBlob(width, height, random);
                Smooth(cells, width, height);
                FillHoles(cells, width, height);
                if (cells.Count < minSize * minSize / 2 || !GridUtility.IsConnected(cells))
                    continue;

                RoomShape shape = RoomShape.FromCells(ShapeKind.Irregular, cells);
                if (shape.Sockets.Count >= 2)
                    return shape;
            }

            return null;
        }

        private static HashSet<GridPoint> GrowBlob(int width, int height, SeededRandom random)
        {
            var start = new GridPoint(width / 2, height / 2);
            var cells = new HashSet<GridPoint> { start };
            var frontier = new List<GridPoint> { start };
            int target = Math.Max(4, (int)(width * height * 0.65));

            while (cells.Count < target && frontier.Count > 0)
            {
                GridPoint from = frontier[random.Next(frontier.Count)];
                GridPoint next = from + GridPoint.Cardinals[random.Next(4)];
                if (next.X < 0 || next.Y < 0 || next.X >= width || next.Y >= height || !cells.Add(next))
                    continue;

                frontier.Add(next);
            }

            return cells;
        }

        // Removes spurs and fills notches so the outline reads as architecture, not noise.
        private static void Smooth(HashSet<GridPoint> cells, int width, int height)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (GridPoint cell in Box(0, 0, width, height))
                {
                    int neighbours = GridPoint.Cardinals.Count(direction => cells.Contains(cell + direction));
                    if (cells.Contains(cell) && neighbours <= 1 && cells.Count > 1)
                        cells.Remove(cell);
                    else if (!cells.Contains(cell) && neighbours >= 3)
                        cells.Add(cell);
                }
            }
        }

        private static void FillHoles(HashSet<GridPoint> cells, int width, int height)
        {
            var outside = new HashSet<GridPoint>();
            var open = new Queue<GridPoint>();
            foreach (GridPoint cell in Box(-1, -1, width + 2, height + 2))
            {
                bool border = cell.X == -1 || cell.Y == -1 || cell.X == width || cell.Y == height;
                if (border && outside.Add(cell))
                    open.Enqueue(cell);
            }

            while (open.Count > 0)
            {
                GridPoint current = open.Dequeue();
                foreach (GridPoint direction in GridPoint.Cardinals)
                {
                    GridPoint next = current + direction;
                    if (next.X < -1 || next.Y < -1 || next.X > width || next.Y > height)
                        continue;
                    if (!cells.Contains(next) && outside.Add(next))
                        open.Enqueue(next);
                }
            }

            foreach (GridPoint cell in Box(0, 0, width, height))
            {
                if (!outside.Contains(cell))
                    cells.Add(cell);
            }
        }

        private static IEnumerable<GridPoint> Box(int x, int y, int width, int height)
        {
            for (int row = y; row < y + height; row++)
            {
                for (int column = x; column < x + width; column++)
                    yield return new GridPoint(column, row);
            }
        }
    }
}
