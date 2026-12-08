using NUnit.Framework;

namespace OsrDungeon.Rules.Tests
{
    public sealed class BoltLaneTests
    {
        [Test]
        public void NearestTarget_IsHit()
        {
            var contacts = new[] { new LaneContact(1.2, true), new LaneContact(0.4, true) };
            Assert.That(BoltLane.FirstHit(contacts), Is.EqualTo(1));
        }

        [Test]
        public void WallBeforeTarget_ShieldsIt()
        {
            var contacts = new[] { new LaneContact(0.9, true), new LaneContact(0.5, false) };
            Assert.That(BoltLane.FirstHit(contacts), Is.EqualTo(-1));
        }

        [Test]
        public void TargetBeforeWall_IsHit()
        {
            var contacts = new[] { new LaneContact(1.5, false), new LaneContact(0.6, true) };
            Assert.That(BoltLane.FirstHit(contacts), Is.EqualTo(1));
        }

        [Test]
        public void EmptyLane_HitsNothing()
        {
            Assert.That(BoltLane.FirstHit(new LaneContact[0]), Is.EqualTo(-1));
        }
    }
}
