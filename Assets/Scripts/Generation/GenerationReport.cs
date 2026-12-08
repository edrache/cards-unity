using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OsrDungeon.Generation
{
    /// <summary>Diagnostic metrics from §6 of the spec. These are for comparison, not targets.</summary>
    public sealed class LayoutMetrics
    {
        public int RoomCount;
        public int FloorArea;
        public int MinRoomArea;
        public int MaxRoomArea;
        public int ConnectionCount;
        public float DirectDoorRatio;
        public int CycleRank;
        public int DeadEnds;
        public int ArticulationPoints;
        public int MaxEntranceDistance;
        public readonly Dictionary<ShapeKind, int> ShapeCounts = new Dictionary<ShapeKind, int>();

        public static LayoutMetrics Compute(DungeonLayout layout)
        {
            var metrics = new LayoutMetrics
            {
                RoomCount = layout.Rooms.Count,
                FloorArea = layout.Rooms.Sum(room => room.Area),
                MinRoomArea = layout.Rooms.Count > 0 ? layout.Rooms.Min(room => room.Area) : 0,
                MaxRoomArea = layout.Rooms.Count > 0 ? layout.Rooms.Max(room => room.Area) : 0,
                ConnectionCount = layout.Connections.Count,
                DirectDoorRatio = layout.Connections.Count == 0
                    ? 0f
                    : layout.Connections.Count(connection => connection.Type == ConnectionType.Door) / (float)layout.Connections.Count,
                CycleRank = RoomGraph.CycleRank(layout),
                DeadEnds = layout.Rooms.Count(room => layout.GetConnections(room.Id).Count() == 1),
                ArticulationPoints = RoomGraph.ArticulationPoints(layout).Count
            };

            if (layout.GetRoom(layout.EntranceRoomId) != null)
                metrics.MaxEntranceDistance = RoomGraph.Distances(layout, layout.EntranceRoomId).Values.DefaultIfEmpty(0).Max();

            foreach (RoomInstance room in layout.Rooms)
            {
                metrics.ShapeCounts.TryGetValue(room.Shape, out int count);
                metrics.ShapeCounts[room.Shape] = count + 1;
            }

            return metrics;
        }

        public override string ToString()
        {
            string shapes = string.Join(", ", ShapeCounts.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} {pair.Value}"));
            return $"rooms {RoomCount}, floor {FloorArea} (room {MinRoomArea}-{MaxRoomArea}), links {ConnectionCount} " +
                   $"(doors {DirectDoorRatio:P0}), loops {CycleRank}, dead ends {DeadEnds}, " +
                   $"articulation {ArticulationPoints}, max depth {MaxEntranceDistance}; shapes: {shapes}";
        }
    }

    public sealed class GenerationReport
    {
        public int Seed;
        public int GeneratorVersion;
        public bool Success;
        public string FailureReason;

        /// <summary>Restarts performed before the result (0 = the first attempt succeeded).</summary>
        public int Restarts;
        public int PlacementTrials;
        public int Backtracks;
        public readonly List<string> AttemptFailures = new List<string>();
        public readonly List<string> ValidationErrors = new List<string>();
        public LayoutMetrics Metrics;

        public override string ToString()
        {
            var builder = new StringBuilder();
            builder.Append($"Dungeon seed {Seed} (generator v{GeneratorVersion}): {(Success ? "OK" : "FAILED")}");
            builder.Append($", restarts {Restarts}, trials {PlacementTrials}, backtracks {Backtracks}");
            if (!string.IsNullOrEmpty(FailureReason))
                builder.Append($"{Environment.NewLine}Failure: {FailureReason}");
            foreach (string failure in AttemptFailures)
                builder.Append($"{Environment.NewLine}  attempt: {failure}");
            foreach (string error in ValidationErrors)
                builder.Append($"{Environment.NewLine}  invalid: {error}");
            if (Metrics != null)
                builder.Append($"{Environment.NewLine}{Metrics}");
            return builder.ToString();
        }
    }

    public sealed class GenerationResult
    {
        public GenerationResult(DungeonLayout layout, GenerationReport report)
        {
            Layout = layout;
            Report = report;
        }

        /// <summary>The layout, or null when generation failed before producing one.</summary>
        public DungeonLayout Layout { get; }
        public GenerationReport Report { get; }
        public bool Success => Report.Success;
    }
}
