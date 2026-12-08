using System;

namespace OsrDungeon.Generation
{
    /// <summary>
    /// Integer cell coordinate on the dungeon grid. X grows east, Y grows north (matches Unity world axes).
    /// </summary>
    public readonly struct GridPoint : IEquatable<GridPoint>, IComparable<GridPoint>
    {
        public static readonly GridPoint Zero = new GridPoint(0, 0);
        public static readonly GridPoint North = new GridPoint(0, 1);
        public static readonly GridPoint East = new GridPoint(1, 0);
        public static readonly GridPoint South = new GridPoint(0, -1);
        public static readonly GridPoint West = new GridPoint(-1, 0);

        /// <summary>The four cardinal directions in a fixed order (N, E, S, W).</summary>
        public static readonly GridPoint[] Cardinals = { North, East, South, West };

        public readonly int X;
        public readonly int Y;

        public GridPoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>For an axis-aligned direction, returns the axis perpendicular to it.</summary>
        public GridPoint Perpendicular => new GridPoint(Y, X);

        public static GridPoint operator +(GridPoint a, GridPoint b) => new GridPoint(a.X + b.X, a.Y + b.Y);
        public static GridPoint operator -(GridPoint a, GridPoint b) => new GridPoint(a.X - b.X, a.Y - b.Y);
        public static GridPoint operator -(GridPoint a) => new GridPoint(-a.X, -a.Y);
        public static bool operator ==(GridPoint a, GridPoint b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(GridPoint a, GridPoint b) => !(a == b);

        public static int ChebyshevDistance(GridPoint a, GridPoint b)
        {
            return Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
        }

        public bool Equals(GridPoint other) => this == other;
        public override bool Equals(object obj) => obj is GridPoint other && this == other;
        public override int GetHashCode() => unchecked(X * 73856093 ^ Y * 19349663);

        /// <summary>Row-major order (Y, then X). Used wherever a deterministic order is required.</summary>
        public int CompareTo(GridPoint other)
        {
            int byY = Y.CompareTo(other.Y);
            return byY != 0 ? byY : X.CompareTo(other.X);
        }

        public override string ToString() => $"({X}, {Y})";
    }
}
