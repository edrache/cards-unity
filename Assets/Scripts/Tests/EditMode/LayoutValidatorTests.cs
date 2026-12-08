using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OsrDungeon.Generation.Tests
{
    public sealed class LayoutValidatorTests
    {
        // Two 3x3 rooms side by side, sharing the wall column x = 5, door in the middle at (5, 3).
        private static RoomInstance Box(int id, int x, int y, int width = 3, int height = 3)
        {
            IEnumerable<GridPoint> cells = Enumerable.Range(x, width)
                .SelectMany(column => Enumerable.Range(y, height).Select(row => new GridPoint(column, row)));
            return new RoomInstance(id, $"Box{id}", ShapeKind.Rectangle, cells);
        }

        private static DungeonLayout Layout(IReadOnlyList<RoomInstance> rooms, params Connection[] connections)
        {
            return new DungeonLayout(0, DungeonGenerator.Version, 12, 8, rooms, connections, 0);
        }

        [Test]
        public void ValidSharedWallDoor_PassesValidation()
        {
            DungeonLayout layout = Layout(new[] { Box(0, 2, 2), Box(1, 6, 2) },
                new Connection(0, 0, 1, ConnectionType.Door, new GridPoint(5, 3), GridPoint.East));

            Assert.That(LayoutValidator.Validate(layout), Is.Empty);
            Assert.That(layout.GetCell(new GridPoint(5, 3)), Is.EqualTo(CellType.Door));
            Assert.That(layout.GetCell(new GridPoint(5, 2)), Is.EqualTo(CellType.Wall));
        }

        [Test]
        public void TouchingInteriors_AreReported()
        {
            DungeonLayout layout = Layout(new[] { Box(0, 2, 2), Box(1, 5, 2) },
                new Connection(0, 0, 1, ConnectionType.Door, new GridPoint(5, 3), GridPoint.East));

            Assert.That(LayoutValidator.Validate(layout), Has.Some.Contains("touch without a separating wall"));
        }

        [Test]
        public void OverlappingRooms_AreReported()
        {
            DungeonLayout layout = Layout(new[] { Box(0, 2, 2), Box(1, 4, 2) });

            Assert.That(LayoutValidator.Validate(layout), Has.Some.Contains("overlap"));
        }

        [Test]
        public void DoorAtWallCorner_IsReported()
        {
            DungeonLayout layout = Layout(new[] { Box(0, 2, 2), Box(1, 6, 2) },
                new Connection(0, 0, 1, ConnectionType.Door, new GridPoint(5, 2), GridPoint.East));

            Assert.That(LayoutValidator.Validate(layout), Has.Some.Contains("straight wall"));
        }

        [Test]
        public void DoorNotBetweenTheRooms_IsReported()
        {
            DungeonLayout layout = Layout(new[] { Box(0, 2, 2), Box(1, 6, 2) },
                new Connection(0, 0, 1, ConnectionType.Door, new GridPoint(3, 5), GridPoint.North));

            Assert.That(LayoutValidator.Validate(layout), Has.Some.Contains("does not join"));
        }

        [Test]
        public void UnreachableRoom_IsReported()
        {
            DungeonLayout layout = Layout(new[] { Box(0, 2, 2), Box(1, 6, 2) });

            Assert.That(LayoutValidator.Validate(layout), Has.Some.Contains("not reachable"));
        }

        [Test]
        public void MissingAndUnrequestedConnections_AreReported()
        {
            var request = new LayoutRequest();
            request.AddRoom("A");
            request.AddRoom("B");
            request.AddRoom("C");
            request.Connect(0, 2);
            DungeonLayout layout = Layout(new[] { Box(0, 2, 2), Box(1, 6, 2) },
                new Connection(0, 0, 1, ConnectionType.Door, new GridPoint(5, 3), GridPoint.East));

            List<string> errors = LayoutValidator.Validate(layout, request);

            Assert.That(errors, Has.Some.Contains("Required connection 0-2"));
            Assert.That(errors, Has.Some.Contains("was not requested"));
        }

        // Rooms at x 2..4 and x 10..12 joined by a corridor along y = 3.
        private static Connection Corridor()
        {
            return Connection.CreateCorridor(0, 0, 1,
                new DoorSocket(new GridPoint(5, 3), GridPoint.East),
                new DoorSocket(new GridPoint(9, 3), GridPoint.West),
                new[] { new GridPoint(6, 3), new GridPoint(7, 3), new GridPoint(8, 3) });
        }

        [Test]
        public void ValidCorridor_PassesValidation()
        {
            var layout = new DungeonLayout(0, 1, 16, 10, new[] { Box(0, 2, 2), Box(1, 10, 2) }, new[] { Corridor() }, 0);

            Assert.That(LayoutValidator.Validate(layout), Is.Empty);
            Assert.That(layout.GetCell(new GridPoint(7, 3)), Is.EqualTo(CellType.Corridor));
            Assert.That(layout.GetCell(new GridPoint(7, 4)), Is.EqualTo(CellType.Wall));
            Assert.That(layout.GetCell(new GridPoint(9, 3)), Is.EqualTo(CellType.Door));
        }

        [Test]
        public void CorridorTouchingAnotherRoom_IsReported()
        {
            var layout = new DungeonLayout(0, 1, 16, 10,
                new[] { Box(0, 2, 2), Box(1, 10, 2), Box(2, 7, 4, 2, 2) }, new[] { Corridor() }, 0);

            Assert.That(LayoutValidator.Validate(layout), Has.Some.Contains("touches room 2"));
        }

        [Test]
        public void BrokenCorridor_IsReported()
        {
            Connection broken = Connection.CreateCorridor(0, 0, 1,
                new DoorSocket(new GridPoint(5, 3), GridPoint.East),
                new DoorSocket(new GridPoint(9, 3), GridPoint.West),
                new[] { new GridPoint(6, 3), new GridPoint(8, 3) });
            var layout = new DungeonLayout(0, 1, 16, 10, new[] { Box(0, 2, 2), Box(1, 10, 2) }, new[] { broken }, 0);

            Assert.That(LayoutValidator.Validate(layout), Has.Some.Contains("not continuous"));
        }

        [Test]
        public void RoomWithoutWallMargin_IsReported()
        {
            DungeonLayout layout = Layout(new[] { Box(0, 0, 2) });

            Assert.That(LayoutValidator.Validate(layout), Has.Some.Contains("outer wall"));
        }
    }
}
