using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OsrDungeon.Generation.Tests
{
    public sealed class MegaDungeonGeneratorTests
    {
        private static MegaDungeonResult Generate(int seed, int totalRooms = 100)
        {
            var settings = new MegaDungeonSettings { TotalRooms = totalRooms };
            return new MegaDungeonGenerator(settings).Generate(seed);
        }

        [Test]
        public void HundredRooms_SeedBatchSatisfiesHardConstraints()
        {
            var failures = new List<string>();
            for (int seed = 0; seed < 10; seed++)
            {
                MegaDungeonResult result = Generate(seed);
                if (!result.Success)
                    failures.Add(result.Report.ToString());
                else
                    Assert.That(result.Layout.Rooms.Count, Is.EqualTo(100));
            }

            Assert.That(failures, Is.Empty, string.Join("\n\n", failures));
        }

        [Test]
        public void SameSeed_ProducesIdenticalMegadungeon()
        {
            Assert.That(Generate(77, 60).Layout.ToAscii(), Is.EqualTo(Generate(77, 60).Layout.ToAscii()));
        }

        [Test]
        public void WideSpacing_JoinsSectorsOnlyByCorridors()
        {
            var settings = new MegaDungeonSettings { SectorSpacing = 3 };
            MegaDungeonResult result = new MegaDungeonGenerator(settings).Generate(3);
            DungeonLayout layout = result.Layout;

            foreach (Connection connection in layout.Connections)
            {
                bool crossesSectors = layout.Rooms[connection.RoomA].SectorId != layout.Rooms[connection.RoomB].SectorId;
                Assert.That(connection.Type, Is.EqualTo(crossesSectors ? ConnectionType.Corridor : ConnectionType.Door));
            }

            Assert.That(result.Report.CorridorCount, Is.GreaterThanOrEqualTo(result.Sectors.Count - 1));
            Assert.That(result.Sectors.Select(sector => sector.RoomIds.Count).Sum(), Is.EqualTo(100));
        }

        [Test]
        public void SpacingOne_LinksSectorsMostlyThroughSharedWallDoors()
        {
            MegaDungeonResult result = Generate(3);

            Assert.That(result.Success, Is.True, result.Report.ToString());
            Assert.That(result.Report.SectorDoorCount, Is.GreaterThanOrEqualTo(result.Sectors.Count / 2));
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(6)]
        public void Sectors_KeepExactlyTheConfiguredMinimumSpacing(int spacing)
        {
            var settings = new MegaDungeonSettings { TotalRooms = 60, SectorSpacing = spacing };
            DungeonLayout layout = new MegaDungeonGenerator(settings).Generate(8).Layout;

            var owner = new Dictionary<GridPoint, int>();
            foreach (RoomInstance room in layout.Rooms)
            {
                foreach (GridPoint cell in room.Cells)
                    owner[cell] = room.SectorId;
            }

            int closest = int.MaxValue;
            foreach (KeyValuePair<GridPoint, int> entry in owner)
            {
                for (int dy = -spacing - 1; dy <= spacing + 1; dy++)
                {
                    for (int dx = -spacing - 1; dx <= spacing + 1; dx++)
                    {
                        if (owner.TryGetValue(new GridPoint(entry.Key.X + dx, entry.Key.Y + dy), out int other) && other != entry.Value)
                            closest = System.Math.Min(closest, System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) - 1);
                    }
                }
            }

            // Never closer than the setting, and packed tightly enough that some sectors sit exactly at it.
            Assert.That(closest, Is.EqualTo(spacing));
        }

        [Test]
        public void EveryRoom_IsReachableFromTheEntrance()
        {
            DungeonLayout layout = Generate(11).Layout;

            Assert.That(RoomGraph.Reachable(layout, layout.EntranceRoomId).Count, Is.EqualTo(layout.Rooms.Count));
        }

        [Test]
        public void RandomRequest_RespectsSectorSizeAndDegreeLimits()
        {
            var settings = new MegaDungeonSettings { TotalRooms = 100 };
            MegaDungeonRequest request = MegaDungeonRequest.CreateRandom(settings, 5);

            Assert.That(request.RoomCount, Is.EqualTo(100));
            Assert.That(request.Sectors.All(sector => sector.Rooms.Count >= settings.MinSectorRooms
                                                      && sector.Rooms.Count <= settings.MaxSectorRooms));
            foreach (LayoutRequest sector in request.Sectors)
            {
                for (int room = 0; room < sector.Rooms.Count; room++)
                {
                    int degree = sector.Connections.Count(connection => connection.A == room || connection.B == room);
                    Assert.That(degree, Is.LessThanOrEqualTo(settings.MaxDoorsPerRoom));
                }
            }
        }

        [Test]
        public void UnroutableSectorLink_FailsExplicitly()
        {
            var settings = new MegaDungeonSettings { CorridorCandidatePairs = 1, TotalRooms = 30 };
            var request = new MegaDungeonRequest();
            request.Sectors.Add(LayoutRequest.CreateRandom(10, 0, 1, 3));
            request.Sectors.Add(LayoutRequest.CreateRandom(10, 0, 2, 3));

            // A sector link to a sector that does not exist is rejected before any generation.
            request.SectorConnections.Add(new ConnectionRequest(0, 5));
            MegaDungeonResult result = new MegaDungeonGenerator(settings).Generate(request, 0);

            Assert.That(result.Success, Is.False);
            StringAssert.Contains("invalid", result.Report.FailureReason);
        }
    }
}
