using NUnit.Framework;

namespace OsrDungeon.Rules.Tests
{
    public sealed class TripwireRulesTests
    {
        [Test]
        public void Trip_FiresOnceAfterDelay()
        {
            var wire = new TripwireRules(0.3);

            Assert.That(wire.Trip(10), Is.True);
            Assert.That(wire.State, Is.EqualTo(WireState.Tripped));

            Assert.That(wire.Update(10.29), Is.False);
            Assert.That(wire.Update(10.3), Is.True);
            Assert.That(wire.State, Is.EqualTo(WireState.Spent));
            Assert.That(wire.Update(11), Is.False);
        }

        [Test]
        public void TripWhileTrippedOrSpent_ReturnsFalse()
        {
            var wire = new TripwireRules(0.3);
            wire.Trip(10);

            Assert.That(wire.Trip(10.2), Is.False);
            Assert.That(wire.Update(10.3), Is.True, "A second trip must not delay the bolts.");
            Assert.That(wire.Trip(11), Is.False);
            Assert.That(wire.Update(12), Is.False);
        }

        [Test]
        public void CanStepOver_OnlyWhileArmed()
        {
            var wire = new TripwireRules(0.3);
            Assert.That(wire.CanStepOver, Is.True);

            wire.Trip(0);
            Assert.That(wire.CanStepOver, Is.False);

            wire.Update(1);
            Assert.That(wire.CanStepOver, Is.False);
        }
    }
}
