using System.Collections.Generic;
using NUnit.Framework;
using OsrDungeon.Generation;

namespace OsrDungeon.Rules.Tests
{
    public sealed class FireGridTests
    {
        private static FireGrid Grid() => new FireGrid(new FireSettings(0.25, 1.0));
        private static GridPoint P(int x, int y) => new GridPoint(x, y);

        [Test]
        public void Ignite_WithoutFuel_ReturnsFalse()
        {
            FireGrid grid = Grid();

            Assert.That(grid.Ignite(P(0, 0), 0), Is.False);
            Assert.That(grid.StateOf(P(0, 0)), Is.EqualTo(FireCellState.None));
        }

        [Test]
        public void Ignite_Fresh_Burns()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 8);

            Assert.That(grid.Ignite(P(0, 0), 0), Is.True);
            Assert.That(grid.StateOf(P(0, 0)), Is.EqualTo(FireCellState.Burning));
            Assert.That(grid.Ignite(P(0, 0), 0), Is.False);
        }

        [Test]
        public void BurnsOut_AfterFuelOverRate()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 2);
            grid.Ignite(P(0, 0), 0);

            grid.Advance(1.99);
            Assert.That(grid.IsBurning(P(0, 0)), Is.True);
            Assert.That(grid.FuelAt(P(0, 0)), Is.EqualTo(0.01).Within(1e-6));

            grid.Advance(2.01);
            Assert.That(grid.StateOf(P(0, 0)), Is.EqualTo(FireCellState.Burnt));
            Assert.That(grid.FuelAt(P(0, 0)), Is.EqualTo(0));
        }

        [Test]
        public void SecondsLeft_CountsDownAndGrowsWithAddedFuel()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 4);
            Assert.That(grid.SecondsLeft(P(0, 0), 0), Is.EqualTo(0));

            grid.Ignite(P(0, 0), 0);
            Assert.That(grid.SecondsLeft(P(0, 0), 1), Is.EqualTo(3).Within(1e-9));

            grid.AddFuel(P(0, 0), 2);
            Assert.That(grid.SecondsLeft(P(0, 0), 1), Is.EqualTo(5).Within(1e-9));

            grid.Advance(7);
            Assert.That(grid.SecondsLeft(P(0, 0), 7), Is.EqualTo(0));
        }

        [Test]
        public void FlameStrength_FullUntilDyingWindowThenShrinks()
        {
            Assert.That(FireGrid.FlameStrength(10, 2), Is.EqualTo(1f));
            Assert.That(FireGrid.FlameStrength(2, 2), Is.EqualTo(1f));
            Assert.That(FireGrid.FlameStrength(1, 2), Is.EqualTo(0.5f).Within(1e-6));
            Assert.That(FireGrid.FlameStrength(0, 2), Is.EqualTo(0f));
            Assert.That(FireGrid.FlameStrength(1, 0), Is.EqualTo(1f));
        }

        [Test]
        public void FlameStrengthAt_ShortFireStillFlaresBeforeShrinking()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 8);
            grid.AddFuel(P(5, 5), 0.6);
            grid.Ignite(P(0, 0), 0);
            grid.Ignite(P(5, 5), 0);

            Assert.That(grid.FlameStrengthAt(P(0, 0), 5, 2), Is.EqualTo(1f));
            Assert.That(grid.FlameStrengthAt(P(0, 0), 7, 2), Is.EqualTo(0.5f).Within(1e-6));
            // Half of a 0.6 s burn is the dying window: full at 0.3 s, half at 0.45 s.
            Assert.That(grid.FlameStrengthAt(P(5, 5), 0.3, 2), Is.EqualTo(1f).Within(1e-6));
            Assert.That(grid.FlameStrengthAt(P(5, 5), 0.45, 2), Is.EqualTo(0.5f).Within(1e-6));
            Assert.That(grid.FlameStrengthAt(P(9, 9), 0, 2), Is.EqualTo(0f));
        }

        [Test]
        public void Line_SpreadsInNTimesDelay()
        {
            FireGrid grid = Grid();
            for (int x = 0; x < 10; x++)
                grid.AddFuel(P(x, 0), 1);
            grid.Ignite(P(0, 0), 0);

            grid.Advance(9 * 0.25 - 0.01);
            Assert.That(grid.StateOf(P(9, 0)), Is.EqualTo(FireCellState.Fresh));
            Assert.That(grid.StateOf(P(8, 0)), Is.EqualTo(FireCellState.Burning));

            grid.Advance(9 * 0.25 + 0.01);
            Assert.That(grid.StateOf(P(9, 0)), Is.EqualTo(FireCellState.Burning));
        }

        [Test]
        public void Advance_OneBigStep_EqualsManySmallSteps()
        {
            FireGrid coarse = Grid();
            FireGrid fine = Grid();
            foreach (FireGrid grid in new[] { coarse, fine })
            {
                for (int x = 0; x < 10; x++)
                for (int y = 0; y < 3; y++)
                    grid.AddFuel(P(x, y), 8);
                grid.Ignite(P(0, 1), 0);
            }

            double fineTime = 0;
            foreach (double checkpoint in new[] { 0.6, 3.0, 20.0 })
            {
                coarse.Advance(checkpoint);
                while (fineTime < checkpoint)
                {
                    fineTime = System.Math.Min(checkpoint, fineTime + 1.0 / 60.0);
                    fine.Advance(fineTime);
                }

                for (int x = 0; x < 10; x++)
                for (int y = 0; y < 3; y++)
                    Assert.That(fine.StateOf(P(x, y)), Is.EqualTo(coarse.StateOf(P(x, y))), $"cell {x},{y} at {checkpoint}");
            }
        }

        [Test]
        public void Diagonal_TrailBurnsEndToEnd()
        {
            FireGrid grid = Grid();
            for (int i = 0; i < 4; i++)
                grid.AddFuel(P(i, i), 1);
            grid.Ignite(P(0, 0), 0);

            grid.Advance(0.8);
            Assert.That(grid.StateOf(P(3, 3)), Is.EqualTo(FireCellState.Burning));

            grid.Advance(5);
            for (int i = 0; i < 4; i++)
                Assert.That(grid.StateOf(P(i, i)), Is.EqualTo(FireCellState.Burnt));
        }

        [Test]
        public void Gap_OfOneEmptyCell_StopsFire()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 8);
            grid.AddFuel(P(2, 0), 8);
            grid.Ignite(P(0, 0), 0);

            grid.Advance(20);

            Assert.That(grid.StateOf(P(2, 0)), Is.EqualTo(FireCellState.Fresh));
        }

        [Test]
        public void CellBurningShorterThanDelay_DoesNotSpread()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 0.1);
            grid.AddFuel(P(1, 0), 8);
            grid.Ignite(P(0, 0), 0);

            grid.Advance(5);

            Assert.That(grid.StateOf(P(1, 0)), Is.EqualTo(FireCellState.Fresh));
        }

        [Test]
        public void SpreadAtExactBurnout_StillPasses()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 0.25);
            grid.AddFuel(P(1, 0), 1);
            grid.Ignite(P(0, 0), 0);

            grid.Advance(0.3);

            Assert.That(grid.StateOf(P(1, 0)), Is.EqualTo(FireCellState.Burning));
        }

        [Test]
        public void AddFuel_ToBurning_ExtendsBurn()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 1);
            grid.Ignite(P(0, 0), 0);
            grid.Advance(0.5);
            grid.AddFuel(P(0, 0), 1);

            grid.Advance(1.9);
            Assert.That(grid.IsBurning(P(0, 0)), Is.True);

            grid.Advance(2.1);
            Assert.That(grid.StateOf(P(0, 0)), Is.EqualTo(FireCellState.Burnt));
        }

        [Test]
        public void AddFuel_ToBurnt_MakesFreshAgain()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 1);
            grid.Ignite(P(0, 0), 0);
            grid.Advance(2);

            grid.AddFuel(P(0, 0), 3);

            Assert.That(grid.StateOf(P(0, 0)), Is.EqualTo(FireCellState.Fresh));
            Assert.That(grid.FuelAt(P(0, 0)), Is.EqualTo(3));
        }

        [Test]
        public void RemoveFuel_FromFresh_DropsCellAtZero()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 1);

            grid.RemoveFuel(P(0, 0), 1);

            Assert.That(grid.StateOf(P(0, 0)), Is.EqualTo(FireCellState.None));
            Assert.That(grid.Ignite(P(0, 0), 0), Is.False);
        }

        [Test]
        public void RemoveFuel_IgnoresBurningAndBurnt()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 2);
            grid.AddFuel(P(5, 0), 1);
            grid.Ignite(P(0, 0), 0);
            grid.Ignite(P(5, 0), 0);
            grid.Advance(1.5);

            grid.RemoveFuel(P(0, 0), 2);
            grid.RemoveFuel(P(5, 0), 1);

            Assert.That(grid.StateOf(P(0, 0)), Is.EqualTo(FireCellState.Burning));
            Assert.That(grid.StateOf(P(5, 0)), Is.EqualTo(FireCellState.Burnt));
        }

        [Test]
        public void DrainChanges_ReportsEachTransitionOnce()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 1);
            grid.Ignite(P(0, 0), 0);
            grid.Advance(2);

            var changes = new List<FireCellChange>();
            grid.DrainChanges(changes);

            Assert.That(changes.ConvertAll(c => c.State),
                Is.EqualTo(new[] { FireCellState.Fresh, FireCellState.Burning, FireCellState.Burnt }));
            Assert.That(changes.TrueForAll(c => c.Cell.Equals(P(0, 0))), Is.True);

            changes.Clear();
            grid.DrainChanges(changes);
            Assert.That(changes, Is.Empty);
        }

        [Test]
        public void BurningCells_ListsOnlyBurning()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 8);
            grid.AddFuel(P(4, 0), 8);
            grid.Ignite(P(0, 0), 0);

            Assert.That(grid.BurningCells, Is.EquivalentTo(new[] { P(0, 0) }));
        }

        [Test]
        public void MinimumPrintFuel_PassesFire_WithNonTrivialTuning()
        {
            // Profile values are floats; the floor a faint print gets is spreadDelay * burnRate.
            var grid = new FireGrid(new FireSettings(0.05f, 0.3f));
            grid.AddFuel(P(0, 0), 0.05f * 0.3f);
            grid.AddFuel(P(1, 0), 1);
            grid.Ignite(P(0, 0), 0);

            grid.Advance(1);

            Assert.That(grid.StateOf(P(1, 0)), Is.Not.EqualTo(FireCellState.Fresh));
        }

        [Test]
        public void FuelAddedNextToFire_AfterItSpread_Catches()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 8);
            grid.Ignite(P(0, 0), 0);
            grid.Advance(1);

            grid.AddFuel(P(1, 0), 1);
            grid.Advance(1.01);

            Assert.That(grid.StateOf(P(1, 0)), Is.EqualTo(FireCellState.Burning));
        }

        [Test]
        public void FuelAddedNextToBurntCell_StaysFresh()
        {
            FireGrid grid = Grid();
            grid.AddFuel(P(0, 0), 1);
            grid.Ignite(P(0, 0), 0);
            grid.Advance(3);

            grid.AddFuel(P(1, 0), 1);
            grid.Advance(3.5);

            Assert.That(grid.StateOf(P(1, 0)), Is.EqualTo(FireCellState.Fresh));
        }
    }
}
