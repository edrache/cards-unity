using System.Collections.Generic;
using NUnit.Framework;

namespace OsrDungeon.Rules.Tests
{
    public sealed class TrackLogTests
    {
        private static TrackRecord Print(float x, float y, double madeAt, double lifetime = 100, float strength = 1f,
            int makerId = 1, FootSide side = FootSide.Left)
        {
            return new TrackRecord(x, y, 0f, SubstanceKind.Blood, makerId, FootKind.Boot, TrackShape.Footprint, side,
                madeAt, strength, lifetime);
        }

        [Test]
        public void Opacity_FadesLinearlyWithAge()
        {
            var print = Print(0, 0, 0, lifetime: 100, strength: 0.8f);

            Assert.That(TrackLog.Opacity(print, 0), Is.EqualTo(0.8f).Within(1e-4));
            Assert.That(TrackLog.Opacity(print, 50), Is.EqualTo(0.4f).Within(1e-4));
            Assert.That(TrackLog.Opacity(print, 100), Is.EqualTo(0f).Within(1e-4));
            Assert.That(TrackLog.Opacity(print, 150), Is.EqualTo(0f).Within(1e-4));
        }

        [Test]
        public void Expire_RemovesOnlyDeadPrints()
        {
            var log = new TrackLog();
            log.Add(Print(0, 0, 0, lifetime: 10));
            log.Add(Print(0, 0, 0, lifetime: 100));

            Assert.That(log.Expire(10), Is.EqualTo(1));
            Assert.That(log.Count, Is.EqualTo(1));
            Assert.That(log.Records[0].Lifetime, Is.EqualTo(100));
        }

        [Test]
        public void Add_BeyondCapacity_DropsOldest()
        {
            var log = new TrackLog(3);
            for (int t = 0; t < 4; t++)
                log.Add(Print(0, 0, t));

            Assert.That(log.Count, Is.EqualTo(3));
            Assert.That(log.Records[0].MadeAt, Is.EqualTo(1));
        }

        [Test]
        public void Near_ReturnsInRangeNewestFirst()
        {
            var log = new TrackLog();
            log.Add(Print(0, 0, 1));
            log.Add(Print(1, 0, 2));
            log.Add(Print(5, 0, 3));

            var near = log.Near(0, 0, 1.5f, 3);

            Assert.That(near.Count, Is.EqualTo(2));
            Assert.That(near[0].MadeAt, Is.EqualTo(2));
            Assert.That(near[1].MadeAt, Is.EqualTo(1));
        }

        [Test]
        public void Near_SkipsExpiredPrints()
        {
            var log = new TrackLog();
            log.Add(Print(0, 0, 0, lifetime: 10));

            Assert.That(log.Near(0, 0, 1, 10), Is.Empty);
        }

        [Test]
        public void Near_KeepsMakerAndSide()
        {
            var log = new TrackLog();
            log.Add(Print(0, 0, 0, makerId: 7, side: FootSide.Right));

            var found = log.Near(0, 0, 1, 1)[0];

            Assert.That(found.MakerId, Is.EqualTo(7));
            Assert.That(found.Side, Is.EqualTo(FootSide.Right));
        }

        [Test]
        public void Add_BeyondCapacity_ReportsDropped()
        {
            var log = new TrackLog(2);
            var dropped = new List<TrackRecord>();

            log.Add(Print(1, 0, 0), dropped);
            log.Add(Print(2, 0, 0), dropped);
            Assert.That(dropped, Is.Empty);

            log.Add(Print(3, 0, 0), dropped);
            Assert.That(dropped.Count, Is.EqualTo(1));
            Assert.That(dropped[0].X, Is.EqualTo(1f));
        }

        [Test]
        public void Expire_ReportsRemoved()
        {
            var log = new TrackLog();
            log.Add(Print(1, 0, 0, lifetime: 10));
            log.Add(Print(2, 0, 0, lifetime: 100));
            var removed = new List<TrackRecord>();

            int count = log.Expire(50, removed);

            Assert.That(count, Is.EqualTo(1));
            Assert.That(removed.Count, Is.EqualTo(1));
            Assert.That(removed[0].X, Is.EqualTo(1f));
        }

        [Test]
        public void RemoveWhere_RemovesAndReports()
        {
            var log = new TrackLog();
            log.Add(Print(1, 0, 0));
            log.Add(new TrackRecord(2, 0, 0f, SubstanceKind.Oil, 1, FootKind.Boot, TrackShape.Footprint, FootSide.Left, 0, 1f, 100));
            log.Add(new TrackRecord(3, 0, 0f, SubstanceKind.Oil, 1, FootKind.Boot, TrackShape.Footprint, FootSide.Right, 0, 1f, 100));
            var removed = new List<TrackRecord>();

            int count = log.RemoveWhere(r => r.Substance == SubstanceKind.Oil, removed);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(removed.ConvertAll(r => r.X), Is.EqualTo(new[] { 2f, 3f }));
            Assert.That(log.Count, Is.EqualTo(1));
            Assert.That(log.Records[0].Substance, Is.EqualTo(SubstanceKind.Blood));
        }
    }
}
