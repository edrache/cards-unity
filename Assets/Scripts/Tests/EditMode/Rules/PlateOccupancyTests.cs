using NUnit.Framework;

namespace OsrDungeon.Rules.Tests
{
    public sealed class PlateOccupancyTests
    {
        [Test]
        public void FirstEnter_Presses()
        {
            var plate = new PlateOccupancy();

            Assert.That(plate.Enter(1), Is.True);
            Assert.That(plate.IsPressed, Is.True);
        }

        [Test]
        public void SecondColliderOfSameBody_DoesNotRepeatOn()
        {
            var plate = new PlateOccupancy();

            Assert.That(plate.Enter(1), Is.True);
            Assert.That(plate.Enter(1), Is.False);
            Assert.That(plate.Exit(1), Is.False);
            Assert.That(plate.IsPressed, Is.True);
            Assert.That(plate.Exit(1), Is.True);
            Assert.That(plate.IsPressed, Is.False);
        }

        [Test]
        public void TwoBodies_ReleaseOnlyWhenBothLeave()
        {
            var plate = new PlateOccupancy();
            plate.Enter(1);

            Assert.That(plate.Enter(2), Is.False);
            Assert.That(plate.Exit(1), Is.False);
            Assert.That(plate.IsPressed, Is.True);
            Assert.That(plate.Exit(2), Is.True);
        }

        [Test]
        public void ExitWithoutEnter_ReturnsFalse()
        {
            var plate = new PlateOccupancy();

            Assert.That(plate.Exit(1), Is.False);
            Assert.That(plate.IsPressed, Is.False);
        }

        [Test]
        public void Clear_ReleasesWithoutSignal()
        {
            var plate = new PlateOccupancy();
            plate.Enter(1);
            plate.Clear();

            Assert.That(plate.IsPressed, Is.False);
            Assert.That(plate.Enter(1), Is.True);
        }
    }
}
