using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OsrDungeon.Generation
{
    public enum ShapeKind
    {
        Rectangle,
        LShape,
        TShape,
        Chamfered,
        Irregular
    }

    /// <summary>
    /// A candidate doorway position on a room boundary. <see cref="Cell"/> is the wall cell that would
    /// become the door; <see cref="Direction"/> points from the room interior through the wall.
    /// </summary>
    public readonly struct DoorSocket : IEquatable<DoorSocket>
    {
        public readonly GridPoint Cell;
        public readonly GridPoint Direction;

        public DoorSocket(GridPoint cell, GridPoint direction)
        {
            Cell = cell;
            Direction = direction;
        }

        /// <summary>The interior floor cell directly behind the door.</summary>
        public GridPoint Interior => Cell - Direction;

        /// <summary>The cell on the far side of the wall, where a neighbour's interior must be.</summary>
        public GridPoint Outside => Cell + Direction;

        public DoorSocket Offset(GridPoint offset) => new DoorSocket(Cell + offset, Direction);

        public bool Equals(DoorSocket other) => Cell == other.Cell && Direction == other.Direction;
        public override bool Equals(object obj) => obj is DoorSocket other && Equals(other);
        public override int GetHashCode() => unchecked(Cell.GetHashCode() * 397 ^ Direction.GetHashCode());
        public override string ToString() => $"{Cell} -> {Direction}";

        /// <summary>
        /// Finds every valid socket of a room mask. A socket sits in a straight wall segment: the interior
        /// cell behind it is flanked by interior cells along the wall, and the wall cells beside the door
        /// are not interior. This keeps doors out of corners and notches.
        /// </summary>
        public static List<DoorSocket> FindSockets(ICollection<GridPoint> sortedCells, Func<GridPoint, bool> isInterior)
        {
            var sockets = new List<DoorSocket>();
            foreach (GridPoint interior in sortedCells)
            {
                foreach (GridPoint direction in GridPoint.Cardinals)
                {
                    GridPoint wall = interior + direction;
                    GridPoint side = direction.Perpendicular;
                    if (isInterior(wall)
                        || !isInterior(interior + side) || !isInterior(interior - side)
                        || isInterior(wall + side) || isInterior(wall - side))
                    {
                        continue;
                    }

                    sockets.Add(new DoorSocket(wall, direction));
                }
            }

            return sockets;
        }
    }

    /// <summary>
    /// Immutable, internally connected room mask in local coordinates (minimum X and Y are zero).
    /// </summary>
    public sealed class RoomShape
    {
        private readonly HashSet<GridPoint> cellSet;

        private RoomShape(ShapeKind kind, List<GridPoint> normalizedSortedCells)
        {
            Kind = kind;
            Cells = normalizedSortedCells;
            cellSet = new HashSet<GridPoint>(normalizedSortedCells);
            Width = normalizedSortedCells.Max(cell => cell.X) + 1;
            Height = normalizedSortedCells.Max(cell => cell.Y) + 1;
            Sockets = DoorSocket.FindSockets(normalizedSortedCells, cellSet.Contains);
            Signature = BuildSignature();
        }

        public ShapeKind Kind { get; }
        public IReadOnlyList<GridPoint> Cells { get; }
        public IReadOnlyList<DoorSocket> Sockets { get; }
        public int Width { get; }
        public int Height { get; }
        public int Area => Cells.Count;

        /// <summary>Text form of the mask; equal signatures mean identical masks.</summary>
        public string Signature { get; }

        public bool Contains(GridPoint cell) => cellSet.Contains(cell);

        /// <summary>
        /// Creates a shape from arbitrary cells. Cells are normalized to the origin.
        /// Throws if the mask is empty or not 4-connected.
        /// </summary>
        public static RoomShape FromCells(ShapeKind kind, IEnumerable<GridPoint> cells)
        {
            var distinct = new HashSet<GridPoint>(cells);
            if (distinct.Count == 0)
                throw new ArgumentException("A room shape needs at least one cell.", nameof(cells));

            if (!GridUtility.IsConnected(distinct))
                throw new ArgumentException("A room shape must be internally connected.", nameof(cells));

            int minX = distinct.Min(cell => cell.X);
            int minY = distinct.Min(cell => cell.Y);
            var offset = new GridPoint(minX, minY);
            List<GridPoint> normalized = distinct.Select(cell => cell - offset).ToList();
            normalized.Sort();
            return new RoomShape(kind, normalized);
        }

        /// <summary>
        /// Returns the shape rotated by <paramref name="quarterTurns"/> × 90° counter-clockwise,
        /// optionally mirrored on the X axis first.
        /// </summary>
        public RoomShape Transform(int quarterTurns, bool mirror)
        {
            int turns = ((quarterTurns % 4) + 4) % 4;
            return FromCells(Kind, Cells.Select(cell =>
            {
                int x = mirror ? -cell.X : cell.X;
                int y = cell.Y;
                for (int turn = 0; turn < turns; turn++)
                {
                    int previousX = x;
                    x = -y;
                    y = previousX;
                }

                return new GridPoint(x, y);
            }));
        }

        /// <summary>All distinct rotations and reflections, in a deterministic order.</summary>
        public List<RoomShape> GetOrientations()
        {
            var orientations = new List<RoomShape>();
            var seen = new HashSet<string>();
            for (int mirror = 0; mirror < 2; mirror++)
            {
                for (int turns = 0; turns < 4; turns++)
                {
                    RoomShape candidate = Transform(turns, mirror == 1);
                    if (seen.Add(candidate.Signature))
                        orientations.Add(candidate);
                }
            }

            return orientations;
        }

        private string BuildSignature()
        {
            var builder = new StringBuilder(Width * Height + Height);
            for (int y = Height - 1; y >= 0; y--)
            {
                for (int x = 0; x < Width; x++)
                    builder.Append(cellSet.Contains(new GridPoint(x, y)) ? '.' : ' ');

                if (y > 0)
                    builder.Append('\n');
            }

            return builder.ToString();
        }

        public override string ToString() => $"{Kind} {Width}x{Height} ({Area} cells)";
    }
}
