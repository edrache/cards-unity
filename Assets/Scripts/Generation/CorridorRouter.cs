using System;
using System.Collections.Generic;

namespace OsrDungeon.Generation
{
    /// <summary>
    /// A* routing of one-cell-wide corridors (docs/DUNGEON_GENERATION.md §3.4). Cells within one step
    /// (diagonals included) of a room interior or an existing corridor are blocked, so a new corridor never
    /// opens into a room or another passage except through the doors it was routed between.
    /// </summary>
    public sealed class CorridorRouter
    {
        private readonly int width;
        private readonly int height;
        private readonly int[] blocked;

        // Search buffers reused across calls; a state is valid only when its stamp matches the search.
        private readonly int[] cost;
        private readonly int[] cameFrom;
        private readonly int[] stamp;
        private int search;

        public CorridorRouter(int width, int height)
        {
            this.width = width;
            this.height = height;
            blocked = new int[width * height];
            cost = new int[width * height * 4];
            cameFrom = new int[width * height * 4];
            stamp = new int[width * height * 4];
        }

        /// <summary>Cost of a step, added on top of 1 for every change of direction.</summary>
        public int TurnCost { get; set; } = 3;

        /// <summary>Search limit in expanded nodes; routing fails explicitly beyond it.</summary>
        public int MaxExpandedNodes { get; set; } = 200000;

        /// <summary>Marks the cell and its eight neighbours as unusable for corridor floor.</summary>
        public void BlockAround(GridPoint cell)
        {
            for (int y = Math.Max(0, cell.Y - 1); y <= Math.Min(height - 1, cell.Y + 1); y++)
            {
                for (int x = Math.Max(0, cell.X - 1); x <= Math.Min(width - 1, cell.X + 1); x++)
                    blocked[y * width + x]++;
            }
        }

        /// <summary>True when corridor floor may be placed on the cell (inside the outer wall margin).</summary>
        public bool IsFree(GridPoint cell)
        {
            return cell.X >= 1 && cell.Y >= 1 && cell.X <= width - 2 && cell.Y <= height - 2
                   && blocked[cell.Y * width + cell.X] == 0;
        }

        /// <summary>
        /// Finds a corridor from <paramref name="start"/> to <paramref name="goal"/> (both corridor cells),
        /// preferring to leave <paramref name="start"/> along <paramref name="startDirection"/>.
        /// Returns null when no route exists within the search limit.
        /// </summary>
        public List<GridPoint> FindPath(GridPoint start, GridPoint startDirection, GridPoint goal)
        {
            if (!IsFree(start) || !IsFree(goal))
                return null;

            if (start == goal)
                return new List<GridPoint> { start };

            search++;
            var open = new MinHeap();
            int startState = State(start, DirectionIndex(startDirection));
            Visit(startState, 0, -1);
            open.Push(Heuristic(start, goal), startState);
            int expanded = 0;

            while (open.Count > 0)
            {
                int state = open.Pop(out int priority);
                GridPoint cell = CellOf(state);
                int direction = state & 3;
                if (priority - Heuristic(cell, goal) > cost[state])
                    continue;

                if (cell == goal)
                    return Reconstruct(state);

                if (++expanded > MaxExpandedNodes)
                    return null;

                for (int next = 0; next < 4; next++)
                {
                    GridPoint nextCell = cell + GridPoint.Cardinals[next];
                    if (!IsFree(nextCell))
                        continue;

                    int nextState = State(nextCell, next);
                    int nextCost = cost[state] + 1 + (next == direction ? 0 : TurnCost);
                    if (stamp[nextState] == search && nextCost >= cost[nextState])
                        continue;

                    Visit(nextState, nextCost, state);
                    open.Push(nextCost + Heuristic(nextCell, goal), nextState);
                }
            }

            return null;
        }

        private void Visit(int state, int stateCost, int previous)
        {
            stamp[state] = search;
            cost[state] = stateCost;
            cameFrom[state] = previous;
        }

        private List<GridPoint> Reconstruct(int state)
        {
            var path = new List<GridPoint>();
            for (int current = state; current >= 0; current = cameFrom[current])
                path.Add(CellOf(current));

            path.Reverse();
            return path;
        }

        private int State(GridPoint cell, int direction) => ((cell.Y * width + cell.X) << 2) | direction;

        private GridPoint CellOf(int state)
        {
            int index = state >> 2;
            return new GridPoint(index % width, index / width);
        }

        private static int Heuristic(GridPoint a, GridPoint b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

        private static int DirectionIndex(GridPoint direction)
        {
            for (int index = 0; index < 4; index++)
            {
                if (GridPoint.Cardinals[index] == direction)
                    return index;
            }

            return 0;
        }

        /// <summary>Binary min-heap; ties resolve by insertion order so routing is deterministic.</summary>
        private sealed class MinHeap
        {
            private readonly List<(int Priority, long Order, int Value)> items = new List<(int, long, int)>();
            private long counter;

            public int Count => items.Count;

            public void Push(int priority, int value)
            {
                items.Add((priority, counter++, value));
                int child = items.Count - 1;
                while (child > 0)
                {
                    int parent = (child - 1) / 2;
                    if (!Less(items[child], items[parent]))
                        break;

                    (items[child], items[parent]) = (items[parent], items[child]);
                    child = parent;
                }
            }

            public int Pop(out int priority)
            {
                (int Priority, long Order, int Value) top = items[0];
                int last = items.Count - 1;
                items[0] = items[last];
                items.RemoveAt(last);
                int parent = 0;
                while (true)
                {
                    int left = parent * 2 + 1;
                    int right = left + 1;
                    int smallest = parent;
                    if (left < items.Count && Less(items[left], items[smallest]))
                        smallest = left;
                    if (right < items.Count && Less(items[right], items[smallest]))
                        smallest = right;
                    if (smallest == parent)
                        break;

                    (items[smallest], items[parent]) = (items[parent], items[smallest]);
                    parent = smallest;
                }

                priority = top.Priority;
                return top.Value;
            }

            private static bool Less((int Priority, long Order, int Value) a, (int Priority, long Order, int Value) b)
            {
                return a.Priority != b.Priority ? a.Priority < b.Priority : a.Order < b.Order;
            }
        }
    }
}
