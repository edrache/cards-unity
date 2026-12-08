using System;
using System.Collections.Generic;
using OsrDungeon.Generation;

namespace OsrDungeon
{
    public enum FireCellState
    {
        /// <summary>No fuel: nothing to burn.</summary>
        None,
        /// <summary>Fuel lies here, not burning yet.</summary>
        Fresh,
        Burning,
        /// <summary>Burned out; fresh fuel makes it <see cref="Fresh"/> again.</summary>
        Burnt
    }

    /// <summary>How fast fire moves and eats fuel. Times are world seconds.</summary>
    public readonly struct FireSettings
    {
        public FireSettings(double spreadDelay, double burnRate)
        {
            SpreadDelay = Math.Max(0.001, spreadDelay);
            BurnRate = Math.Max(0.001, burnRate);
        }

        /// <summary>Seconds a cell burns before it lights its neighbours.</summary>
        public double SpreadDelay { get; }

        /// <summary>Fuel a burning cell consumes per second.</summary>
        public double BurnRate { get; }
    }

    /// <summary>One cell entering a new state, in the order it happened.</summary>
    public readonly struct FireCellChange
    {
        public FireCellChange(GridPoint cell, FireCellState state)
        {
            Cell = cell;
            State = state;
        }

        public GridPoint Cell { get; }
        public FireCellState State { get; }
    }

    /// <summary>
    /// Fuel and fire on a grid of cells. A burning cell lights its eight neighbours that hold fuel once it has
    /// burned for <see cref="FireSettings.SpreadDelay"/> (if it is still burning then), and burns out when its
    /// fuel is used up. Ignitions happen at the time their cause happened, not at the time of the next
    /// <see cref="Advance"/>, so the result does not depend on how often it is called.
    /// </summary>
    public sealed class FireGrid
    {
        private const double Epsilon = 1e-9;

        private sealed class Cell
        {
            public FireCellState State;
            public double Fuel;
            public double IgnitedAt;
            public double BurnoutAt;
        }

        private enum EventKind
        {
            // Spread sorts before burnout at the same time: a cell that burns exactly as long as the delay passes
            // the fire on.
            Spread = 0,
            Burnout = 1
        }

        private readonly struct Event : IComparable<Event>
        {
            public Event(double time, EventKind kind, GridPoint cell, long sequence)
            {
                Time = time;
                Kind = kind;
                Cell = cell;
                Sequence = sequence;
            }

            public double Time { get; }
            public EventKind Kind { get; }
            public GridPoint Cell { get; }
            public long Sequence { get; }

            public int CompareTo(Event other)
            {
                int byTime = Time.CompareTo(other.Time);
                if (byTime != 0)
                    return byTime;
                int byKind = Kind.CompareTo(other.Kind);
                return byKind != 0 ? byKind : Sequence.CompareTo(other.Sequence);
            }
        }

        private static readonly GridPoint[] Neighbours =
        {
            new GridPoint(-1, -1), new GridPoint(0, -1), new GridPoint(1, -1),
            new GridPoint(-1, 0), new GridPoint(1, 0),
            new GridPoint(-1, 1), new GridPoint(0, 1), new GridPoint(1, 1)
        };

        private readonly FireSettings settings;
        private readonly Dictionary<GridPoint, Cell> cells = new Dictionary<GridPoint, Cell>();
        private readonly HashSet<GridPoint> burning = new HashSet<GridPoint>();
        private readonly SortedSet<Event> events = new SortedSet<Event>();
        private readonly List<FireCellChange> changes = new List<FireCellChange>();
        private long sequence;
        private double lastAdvance;

        public FireGrid(FireSettings settings)
        {
            this.settings = settings;
        }

        public IEnumerable<GridPoint> BurningCells => burning;

        public FireCellState StateOf(GridPoint cell) =>
            cells.TryGetValue(cell, out Cell found) ? found.State : FireCellState.None;

        public bool IsBurning(GridPoint cell) => StateOf(cell) == FireCellState.Burning;

        /// <summary>Fuel left; for a burning cell, as of the last <see cref="Advance"/>.</summary>
        public double FuelAt(GridPoint cell)
        {
            if (!cells.TryGetValue(cell, out Cell found))
                return 0;
            if (found.State == FireCellState.Burning)
                return Math.Max(0, (found.BurnoutAt - lastAdvance) * settings.BurnRate);
            return found.Fuel;
        }

        /// <summary>
        /// Seconds until a burning cell burns out at <paramref name="now"/> (fuel added later extends it);
        /// 0 for a cell that is not burning.
        /// </summary>
        public double SecondsLeft(GridPoint cell, double now)
        {
            if (!cells.TryGetValue(cell, out Cell found) || found.State != FireCellState.Burning)
                return 0;
            return Math.Max(0, found.BurnoutAt - now);
        }

        /// <summary>
        /// How big the flame in a cell looks at <paramref name="now"/>, 0..1 (0 when not burning). It shrinks over
        /// the last <paramref name="dyingSeconds"/> of its fuel, but over at most the second half of its burn, so a
        /// short-lived fire (a faint print) still flares up before it dies.
        /// </summary>
        public float FlameStrengthAt(GridPoint cell, double now, double dyingSeconds)
        {
            if (!cells.TryGetValue(cell, out Cell found) || found.State != FireCellState.Burning)
                return 0f;
            double window = Math.Min(dyingSeconds, (found.BurnoutAt - found.IgnitedAt) * 0.5);
            return FlameStrength(found.BurnoutAt - now, window);
        }

        /// <summary>
        /// How big a flame looks, 0..1: full until the last <paramref name="dyingSeconds"/> of its fuel, then
        /// shrinking linearly to 0 at burnout, so a dying fire is visibly small.
        /// </summary>
        public static float FlameStrength(double secondsLeft, double dyingSeconds)
        {
            if (dyingSeconds <= 0)
                return secondsLeft > 0 ? 1f : 0f;
            return (float)Math.Min(1, Math.Max(0, secondsLeft / dyingSeconds));
        }

        public void AddFuel(GridPoint cell, double amount)
        {
            if (amount <= 0)
                return;

            if (!cells.TryGetValue(cell, out Cell found))
            {
                cells[cell] = new Cell { State = FireCellState.Fresh, Fuel = amount };
                Report(cell, FireCellState.Fresh);
                CatchFromNeighbours(cell);
                return;
            }

            switch (found.State)
            {
                case FireCellState.Fresh:
                    found.Fuel += amount;
                    break;
                case FireCellState.Burning:
                    found.BurnoutAt += amount / settings.BurnRate;
                    Push(found.BurnoutAt, EventKind.Burnout, cell);
                    break;
                default:
                    found.State = FireCellState.Fresh;
                    found.Fuel = amount;
                    Report(cell, FireCellState.Fresh);
                    CatchFromNeighbours(cell);
                    break;
            }
        }

        /// <summary>Takes fuel back from a cell that is not burning yet; an emptied cell holds nothing.</summary>
        public void RemoveFuel(GridPoint cell, double amount)
        {
            if (!cells.TryGetValue(cell, out Cell found) || found.State != FireCellState.Fresh)
                return;

            found.Fuel -= amount;
            if (found.Fuel > Epsilon)
                return;

            cells.Remove(cell);
            Report(cell, FireCellState.None);
        }

        public bool Ignite(GridPoint cell, double time)
        {
            if (!cells.TryGetValue(cell, out Cell found) || found.State != FireCellState.Fresh || found.Fuel <= Epsilon)
                return false;

            double spreadAt = time + settings.SpreadDelay;
            found.State = FireCellState.Burning;
            found.IgnitedAt = time;
            found.BurnoutAt = time + found.Fuel / settings.BurnRate;
            // Fuel meant to burn exactly one spread delay can land a rounding error short of it (float tuning
            // values); it still passes the fire on.
            if (found.BurnoutAt < spreadAt && spreadAt - found.BurnoutAt <= settings.SpreadDelay * 1e-5)
                found.BurnoutAt = spreadAt;
            found.Fuel = 0;
            burning.Add(cell);
            Report(cell, FireCellState.Burning);
            Push(spreadAt, EventKind.Spread, cell);
            Push(found.BurnoutAt, EventKind.Burnout, cell);
            return true;
        }

        /// <summary>
        /// Fuel that arrives next to a cell which has already passed its fire on would never be reached by a spread
        /// event: it catches now (as of the last <see cref="Advance"/>).
        /// </summary>
        private void CatchFromNeighbours(GridPoint cell)
        {
            foreach (GridPoint offset in Neighbours)
            {
                if (cells.TryGetValue(cell + offset, out Cell neighbour) && neighbour.State == FireCellState.Burning
                    && neighbour.IgnitedAt + settings.SpreadDelay <= lastAdvance)
                {
                    Ignite(cell, lastAdvance);
                    return;
                }
            }
        }

        public void Advance(double now)
        {
            while (events.Count > 0)
            {
                Event next = events.Min;
                if (next.Time > now)
                    break;

                events.Remove(next);
                if (!cells.TryGetValue(next.Cell, out Cell cell) || cell.State != FireCellState.Burning)
                    continue;

                if (next.Kind == EventKind.Spread)
                {
                    foreach (GridPoint offset in Neighbours)
                        Ignite(next.Cell + offset, next.Time);
                }
                else if (Math.Abs(cell.BurnoutAt - next.Time) < Epsilon)
                {
                    // A burnout event left behind by fuel added later is stale; the newer one ends the fire.
                    cell.State = FireCellState.Burnt;
                    burning.Remove(next.Cell);
                    Report(next.Cell, FireCellState.Burnt);
                }
            }

            lastAdvance = Math.Max(lastAdvance, now);
        }

        /// <summary>Appends every state change since the last call, oldest first, and forgets them.</summary>
        public void DrainChanges(List<FireCellChange> into)
        {
            into.AddRange(changes);
            changes.Clear();
        }

        private void Push(double time, EventKind kind, GridPoint cell)
        {
            events.Add(new Event(time, kind, cell, sequence++));
        }

        private void Report(GridPoint cell, FireCellState state)
        {
            changes.Add(new FireCellChange(cell, state));
        }
    }
}
