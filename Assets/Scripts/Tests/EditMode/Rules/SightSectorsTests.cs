using NUnit.Framework;

namespace OsrDungeon.Rules.Tests
{
    public sealed class SightSectorsTests
    {
        [Test]
        public void DenseRoomKeepsEveryObstacleButSkipsRemoteRooms()
        {
            var sectors = new SightSectors<int>();
            for (int room = 0; room < 100; room++)
            for (int i = 0; i < 144; i++)
            {
                float x = 30 * room + i % 12, y = i / 12;
                sectors.Add(room * 144 + i, x, y, x + .5f, y + .5f);
            }

            sectors.Select(-2, -2, 13, 13);
            Assert.That(sectors.Selected.Count, Is.EqualTo(144));
            Assert.That(sectors.Selected, Has.All.LessThan(144));
            Assert.That(sectors.Select(-1, -1, 14, 14), Is.False);
            Assert.That(sectors.Select(2968, -2, 2983, 13), Is.True);
            Assert.That(sectors.Selected.Count, Is.EqualTo(144));
            Assert.That(sectors.Selected, Has.All.GreaterThanOrEqualTo(99 * 144));
        }

        [Test]
        public void CorridorAcrossOriginAppearsOnceAndAnAddedGateRefreshesTheSameView()
        {
            var sectors = new SightSectors<int>();
            sectors.Add(1, -500, -.5f, 500, 0);
            sectors.Select(-20, -4, 20, 4);
            Assert.That(sectors.Selected, Is.EquivalentTo(new[] { 1 }));
            sectors.Add(2, -19, -.1f, -18, 0);
            Assert.That(sectors.Select(-20, -4, 20, 4), Is.True);
            Assert.That(sectors.Selected, Is.EquivalentTo(new[] { 1, 2 }));
            sectors.Select(-482, -2, -480, 2);
            Assert.That(sectors.Selected, Is.EquivalentTo(new[] { 1 }));
        }
    }
}
