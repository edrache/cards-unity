using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OsrDungeon.Generation.Tests
{
    public sealed class RoomShapeTests
    {
        private static readonly ShapeKind[] AllKinds = (ShapeKind[])Enum.GetValues(typeof(ShapeKind));

        [Test]
        public void Library_ProducesConnectedNormalizedShapesWithSockets([ValueSource(nameof(AllKinds))] ShapeKind kind)
        {
            var random = new SeededRandom(1234);
            for (int sample = 0; sample < 200; sample++)
            {
                RoomShape shape = ShapeLibrary.Create(kind, 4, 10, random);

                Assert.That(shape.Cells.Min(cell => cell.X), Is.EqualTo(0));
                Assert.That(shape.Cells.Min(cell => cell.Y), Is.EqualTo(0));
                Assert.That(shape.Sockets, Is.Not.Empty, shape.Signature);
                Assert.DoesNotThrow(() => RoomShape.FromCells(shape.Kind, shape.Cells), "mask must be connected");
            }
        }

        [Test]
        public void Library_ProducesRequestedKindWhenSizeAllows([ValueSource(nameof(AllKinds))] ShapeKind kind)
        {
            var random = new SeededRandom(99);
            int matching = Enumerable.Range(0, 50).Count(_ => ShapeLibrary.Create(kind, 6, 10, random).Kind == kind);

            Assert.That(matching, Is.GreaterThan(40));
        }

        [Test]
        public void FromCells_RejectsDisconnectedMask()
        {
            Assert.Throws<ArgumentException>(() => RoomShape.FromCells(ShapeKind.Irregular,
                new[] { new GridPoint(0, 0), new GridPoint(2, 0) }));
        }

        [Test]
        public void Orientations_AreDistinctAndPreserveArea()
        {
            RoomShape rectangle = ShapeLibrary.Rectangle(4, 6);
            RoomShape lShape = RoomShape.FromCells(ShapeKind.LShape, new[]
            {
                new GridPoint(0, 0), new GridPoint(1, 0), new GridPoint(2, 0),
                new GridPoint(0, 1), new GridPoint(1, 1), new GridPoint(2, 1),
                new GridPoint(0, 2), new GridPoint(1, 2), new GridPoint(0, 3), new GridPoint(1, 3)
            });

            Assert.That(rectangle.GetOrientations().Count, Is.EqualTo(2));
            Assert.That(ShapeLibrary.Rectangle(5, 5).GetOrientations().Count, Is.EqualTo(1));
            List<RoomShape> lOrientations = lShape.GetOrientations();
            Assert.That(lOrientations.Count, Is.EqualTo(8));
            Assert.That(lOrientations.Select(shape => shape.Signature).Distinct().Count(), Is.EqualTo(8));
            Assert.That(lOrientations.All(shape => shape.Area == lShape.Area));
        }

        [Test]
        public void Sockets_AvoidCornersAndNotches()
        {
            RoomShape rectangle = ShapeLibrary.Rectangle(3, 3);

            // A 3x3 room has exactly one socket per side, in the middle of each wall.
            Assert.That(rectangle.Sockets.Count, Is.EqualTo(4));
            CollectionAssert.AreEquivalent(new[]
            {
                new DoorSocket(new GridPoint(1, 3), GridPoint.North),
                new DoorSocket(new GridPoint(3, 1), GridPoint.East),
                new DoorSocket(new GridPoint(1, -1), GridPoint.South),
                new DoorSocket(new GridPoint(-1, 1), GridPoint.West)
            }, rectangle.Sockets);
        }
    }
}
