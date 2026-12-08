using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OsrDungeon.Generation;

namespace OsrDungeon.Rules.Tests
{
    public sealed class DoorPlannerTests
    {
        private static readonly Dictionary<int, DungeonLayout> Layouts = new Dictionary<int, DungeonLayout>();

        private static DungeonLayout Layout(int seed)
        {
            if (!Layouts.TryGetValue(seed, out DungeonLayout layout))
            {
                MegaDungeonResult result = new MegaDungeonGenerator(new MegaDungeonSettings { TotalRooms = 30 }).Generate(seed);
                Assert.That(result.Success, Is.True, result.Report.ToString());
                layout = result.Layout;
                Layouts[seed] = layout;
            }

            return layout;
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void FindSites_OneSitePerDoorCell(int seed)
        {
            DungeonLayout layout = Layout(seed);
            IReadOnlyList<DoorSite> sites = DoorPlanner.FindSites(layout);

            int doors = layout.Connections.Count(c => c.Type == ConnectionType.Door);
            int corridors = layout.Connections.Count(c => c.Type == ConnectionType.Corridor);
            Assert.That(sites.Count, Is.EqualTo(doors + 2 * corridors));
            Assert.That(sites.All(site => layout.GetCell(site.Cell) == CellType.Door), Is.True);
            Assert.That(sites.Select(site => site.Cell).Distinct().Count(), Is.EqualTo(sites.Count));
        }

        [Test]
        public void FindSites_VerticalWallFollowsDirection()
        {
            IReadOnlyList<DoorSite> sites = DoorPlanner.FindSites(Layout(1));

            Assert.That(sites.All(site => site.VerticalWall == (site.Direction.X != 0)), Is.True);
            Assert.That(sites.Any(site => site.VerticalWall), Is.True);
            Assert.That(sites.Any(site => !site.VerticalWall), Is.True);
        }

        [Test]
        public void PickVariants_SameSeed_SameResult()
        {
            int[] weights = { 3, 2, 1 };

            Assert.That(DoorPlanner.PickVariants(100, weights, 7), Is.EqualTo(DoorPlanner.PickVariants(100, weights, 7)));
        }

        [Test]
        public void PickVariants_DifferentSeed_Differs()
        {
            int[] weights = { 3, 2, 1 };

            Assert.That(DoorPlanner.PickVariants(100, weights, 7), Is.Not.EqualTo(DoorPlanner.PickVariants(100, weights, 8)));
        }

        [Test]
        public void PickVariants_ZeroWeightNeverPicked()
        {
            int[] picks = DoorPlanner.PickVariants(1000, new[] { 0, 1, 3 }, 11);

            Assert.That(picks, Has.None.EqualTo(0));
            Assert.That(picks.Count(pick => pick == 2), Is.GreaterThan(picks.Count(pick => pick == 1)));
        }

        [Test]
        public void PickVariants_AllZero_Throws()
        {
            Assert.Throws<ArgumentException>(() => DoorPlanner.PickVariants(5, new[] { 0, 0 }, 1));
        }

        [Test]
        public void PickVariants_NegativeWeight_Throws()
        {
            Assert.Throws<ArgumentException>(() => DoorPlanner.PickVariants(5, new[] { 2, -1 }, 1));
        }

        [Test]
        public void PickKeyCells_NotInEntrance_DistinctRooms_Deterministic()
        {
            DungeonLayout layout = Layout(2);
            IReadOnlyList<GridPoint> keys = DoorPlanner.PickKeyCells(layout, 8, 5);

            Assert.That(keys.Count, Is.EqualTo(8));
            Assert.That(keys.Select(layout.GetRoomId), Has.None.EqualTo(layout.EntranceRoomId));
            Assert.That(keys.Select(layout.GetRoomId).Distinct().Count(), Is.EqualTo(8));
            Assert.That(keys.All(cell => layout.GetCell(cell) == CellType.Floor), Is.True);
            Assert.That(DoorPlanner.PickKeyCells(layout, 8, 5), Is.EqualTo(keys));
        }

        [Test]
        public void PickKeyCells_CountCapped()
        {
            DungeonLayout layout = Layout(3);

            Assert.That(DoorPlanner.PickKeyCells(layout, 1000, 1).Count, Is.EqualTo(layout.Rooms.Count - 1));
        }
    }
}
