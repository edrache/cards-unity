using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OsrDungeon.Generation.Tests
{
    public sealed class DungeonGeneratorTests
    {
        private const int BatchSize = 100;

        private static GenerationResult Generate(int seed, int roomCount = 8, int extraConnections = 0,
            DungeonGenerationSettings settings = null)
        {
            LayoutRequest request = LayoutRequest.CreateRandom(roomCount, extraConnections, seed);
            return new DungeonGenerator(settings ?? new DungeonGenerationSettings()).Generate(request, seed);
        }

        [Test]
        public void SameSeed_ProducesIdenticalLayout()
        {
            DungeonLayout first = Generate(4242).Layout;
            DungeonLayout second = Generate(4242).Layout;

            Assert.That(second.ToAscii(), Is.EqualTo(first.ToAscii()));
            Assert.That(Describe(second), Is.EqualTo(Describe(first)));
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentLayouts()
        {
            var layouts = new HashSet<string>(Enumerable.Range(0, 10).Select(seed => Generate(seed).Layout.ToAscii()));

            Assert.That(layouts.Count, Is.EqualTo(10));
        }

        [Test]
        public void SeedBatch_AllLayoutsSatisfyHardConstraints()
        {
            var failures = new List<string>();
            for (int seed = 0; seed < BatchSize; seed++)
            {
                GenerationResult result = Generate(seed);
                if (!result.Success)
                    failures.Add(result.Report.ToString());
            }

            Assert.That(failures, Is.Empty, string.Join("\n\n", failures));
        }

        [Test]
        public void SeedBatch_PlacesNonRectangularShapes()
        {
            var shapes = new HashSet<ShapeKind>();
            for (int seed = 0; seed < 30; seed++)
                shapes.UnionWith(Generate(seed).Layout.Rooms.Select(room => room.Shape));

            CollectionAssert.IsSupersetOf(shapes, new[]
            {
                ShapeKind.Rectangle, ShapeKind.LShape, ShapeKind.TShape, ShapeKind.Chamfered, ShapeKind.Irregular
            });
        }

        [Test]
        public void EveryRequestedConnection_IsADoorBetweenBothInteriors()
        {
            GenerationResult result = Generate(7, roomCount: 10);
            DungeonLayout layout = result.Layout;

            Assert.That(layout.Connections.Count, Is.EqualTo(9));
            foreach (Connection connection in layout.Connections)
            {
                Assert.That(layout.GetCell(connection.DoorCell), Is.EqualTo(CellType.Door));
                Assert.That(layout.GetRoomId(connection.DoorCell - connection.Direction), Is.EqualTo(connection.RoomA));
                Assert.That(layout.GetRoomId(connection.DoorCell + connection.Direction), Is.EqualTo(connection.RoomB));
            }
        }

        [Test]
        public void RequestedLoop_IsRealizedWithDirectDoors()
        {
            var request = new LayoutRequest();
            for (int index = 0; index < 4; index++)
                request.AddRoom($"Loop{index}");
            request.Connect(0, 1);
            request.Connect(1, 2);
            request.Connect(2, 3);
            request.Connect(3, 0);

            var successes = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                GenerationResult result = new DungeonGenerator(new DungeonGenerationSettings()).Generate(request, seed);
                if (!result.Success)
                    continue;

                successes++;
                Assert.That(result.Report.Metrics.CycleRank, Is.EqualTo(1));
                Assert.That(result.Report.Metrics.DeadEnds, Is.EqualTo(0));
            }

            Assert.That(successes, Is.GreaterThan(0), "a four-room loop should be placeable for some seeds");
        }

        [Test]
        public void ImpossibleRequest_FailsExplicitlyWithinBudget()
        {
            var settings = new DungeonGenerationSettings { Width = 14, Height = 14, MaxRestarts = 2 };
            GenerationResult result = Generate(1, roomCount: 12, settings: settings);

            Assert.That(result.Success, Is.False);
            Assert.That(result.Layout, Is.Null);
            Assert.That(result.Report.FailureReason, Is.Not.Empty);
            Assert.That(result.Report.AttemptFailures.Count, Is.EqualTo(3));
            Assert.That(result.Report.PlacementTrials, Is.LessThanOrEqualTo(3 * settings.MaxPlacementTrials + 3));
        }

        [Test]
        public void DisconnectedRequest_IsRejectedBeforePlacement()
        {
            var request = new LayoutRequest();
            request.AddRoom("A");
            request.AddRoom("B");

            GenerationResult result = new DungeonGenerator(new DungeonGenerationSettings()).Generate(request, 0);

            Assert.That(result.Success, Is.False);
            StringAssert.Contains("not connected", result.Report.FailureReason);
        }

        [Test]
        public void RoomOverrides_AreRespected()
        {
            var request = new LayoutRequest();
            int hall = request.AddRoom("Hall");
            int cell = request.AddRoom("Cell");
            request.Rooms[hall].AllowedShapes = new[] { ShapeKind.Chamfered };
            request.Rooms[hall].MinSize = 8;
            request.Rooms[hall].MaxSize = 9;
            request.Rooms[cell].AllowedShapes = new[] { ShapeKind.Rectangle };
            request.Rooms[cell].MinSize = 3;
            request.Rooms[cell].MaxSize = 3;
            request.Connect(hall, cell);

            DungeonLayout layout = new DungeonGenerator(new DungeonGenerationSettings()).Generate(request, 5).Layout;

            Assert.That(layout.Rooms[hall].Shape, Is.EqualTo(ShapeKind.Chamfered));
            Assert.That(layout.Rooms[cell].Shape, Is.EqualTo(ShapeKind.Rectangle));
            Assert.That(layout.Rooms[cell].Area, Is.EqualTo(9));
        }

        private static string Describe(DungeonLayout layout)
        {
            return string.Join("|", layout.Rooms.Select(room => $"{room.Id}:{room.Shape}:{room.Min}:{room.Area}"))
                   + "#" + string.Join("|", layout.Connections.Select(connection =>
                       $"{connection.RoomA}-{connection.RoomB}@{connection.DoorCell}"));
        }
    }
}
