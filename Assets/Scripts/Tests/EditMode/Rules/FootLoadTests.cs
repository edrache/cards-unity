using NUnit.Framework;

namespace OsrDungeon.Rules.Tests
{
    public sealed class FootLoadTests
    {
        private static readonly SubstanceProfile Water = new SubstanceProfile(SubstanceKind.Water, 6, 20, 45);
        private static readonly SubstanceProfile Blood = new SubstanceProfile(SubstanceKind.Blood, 14, 120, 900);

        [Test]
        public void TakeStep_WithoutLoad_ReturnsFalse()
        {
            var load = new FootLoad();

            Assert.That(load.TryTakeStep(0, out _), Is.False);
            Assert.That(load.HasLoad, Is.False);
        }

        [Test]
        public void FreshLoad_FirstPrintIsFullStrength()
        {
            var load = new FootLoad();
            load.Soak(Water, 0);

            Assert.That(load.TryTakeStep(0, out float strength), Is.True);
            Assert.That(strength, Is.EqualTo(1f).Within(1e-4));
        }

        [Test]
        public void Steps_DepleteLinearly_ThenStop()
        {
            var load = new FootLoad();
            load.Soak(Water, 0);

            for (int i = 0; i < 6; i++)
            {
                Assert.That(load.TryTakeStep(0, out float strength), Is.True);
                Assert.That(strength, Is.EqualTo((6 - i) / 6f).Within(1e-4));
            }

            Assert.That(load.TryTakeStep(0, out _), Is.False);
            Assert.That(load.HasLoad, Is.False);
        }

        [Test]
        public void Time_WeakensAndEndsLoad()
        {
            var load = new FootLoad();
            load.Soak(Water, 0);

            Assert.That(load.TryTakeStep(10, out float strength), Is.True);
            Assert.That(strength, Is.EqualTo(0.5f).Within(1e-4));

            Assert.That(load.TryTakeStep(20, out _), Is.False);
            Assert.That(load.HasLoad, Is.False);
        }

        [Test]
        public void WeakerShareWins()
        {
            var load = new FootLoad();
            load.Soak(Blood, 0);
            for (int i = 0; i < 7; i++)
                load.TryTakeStep(0, out _);

            Assert.That(load.TryTakeStep(90, out float strength), Is.True);
            Assert.That(strength, Is.EqualTo(0.25f).Within(1e-4));
        }

        [Test]
        public void Soak_OtherSubstance_ReplacesLoad()
        {
            var load = new FootLoad();
            load.Soak(Water, 0);
            for (int i = 0; i < 3; i++)
                load.TryTakeStep(0, out _);

            load.Soak(Blood, 1);

            Assert.That(load.Profile.Kind, Is.EqualTo(SubstanceKind.Blood));
            Assert.That(load.TryTakeStep(1, out float strength), Is.True);
            Assert.That(strength, Is.EqualTo(1f).Within(1e-4));
        }

        [Test]
        public void FootLoad_SoakAgain_RefillsLoad()
        {
            var load = new FootLoad();
            load.Soak(Water, 0);
            for (int i = 0; i < 3; i++)
                load.TryTakeStep(0, out _);

            load.Soak(Water, 5);

            Assert.That(load.TryTakeStep(5, out float strength), Is.True);
            Assert.That(strength, Is.EqualTo(1f).Within(1e-4));
        }

        [Test]
        public void Clear_RemovesLoad()
        {
            var load = new FootLoad();
            load.Soak(Water, 0);

            load.Clear();

            Assert.That(load.HasLoad, Is.False);
            Assert.That(load.TryTakeStep(0, out _), Is.False);
        }
    }
}
