using NUnit.Framework;

namespace OsrDungeon.Rules.Tests
{
    public sealed class BurnStateTests
    {
        private static BurnState State() => new BurnState(1, 0.125, 0.125);

        [Test]
        public void NotBurning_ByDefault()
        {
            BurnState state = State();

            Assert.That(state.IsBurning, Is.False);
            Assert.That(state.Meter, Is.EqualTo(0));
        }

        [Test]
        public void Standing_BurnsForEightSeconds()
        {
            BurnState state = State();
            state.Catch(0);

            state.Tick(7.9, 0);
            Assert.That(state.IsBurning, Is.True);

            state.Tick(0.2, 0);
            Assert.That(state.IsBurning, Is.False);
            Assert.That(state.Meter, Is.EqualTo(0));
        }

        [Test]
        public void Running_PutsItOutFaster()
        {
            BurnState state = State();
            state.Catch(0);

            for (int i = 0; i < 15; i++)
                state.Tick(0.1, 0.32);
            Assert.That(state.IsBurning, Is.True);

            for (int i = 0; i < 10; i++)
                state.Tick(0.1, 0.32);
            Assert.That(state.IsBurning, Is.False);
        }

        [Test]
        public void Extra_LengthensBurn()
        {
            BurnState state = State();
            state.Catch(1);

            state.Tick(15.9, 0);

            Assert.That(state.IsBurning, Is.True);
        }

        [Test]
        public void Catch_WhileBurning_RefillsNotStacks()
        {
            BurnState state = State();
            state.Catch(0);
            state.Tick(4, 0);

            state.Catch(0);
            Assert.That(state.Meter, Is.EqualTo(1).Within(1e-9));

            state.Catch(0);
            Assert.That(state.Meter, Is.EqualTo(1).Within(1e-9));
        }

        [Test]
        public void Tick_WhenNotBurning_DoesNothing()
        {
            BurnState state = State();

            state.Tick(3, 5);

            Assert.That(state.Meter, Is.EqualTo(0));
        }

        [Test]
        public void Extinguish_StopsBurning()
        {
            BurnState state = State();
            state.Catch(2);

            state.Extinguish();

            Assert.That(state.IsBurning, Is.False);
        }
    }
}
