using System;
using NUnit.Framework;

namespace OsrDungeon.Rules.Tests
{
    public sealed class LockAttemptTests
    {
        private static readonly LockWindow Window = new LockWindow(0.8, 1.2, 1.6);

        private static LockAttempt Tumblers(int count)
        {
            var windows = new LockWindow[count];
            for (int i = 0; i < count; i++)
                windows[i] = Window;
            return new LockAttempt(windows);
        }

        /// <summary>Starts at <paramref name="start"/> and sets tumblers until <paramref name="reached"/>; returns the time of the last confirm.</summary>
        private static double Reach(LockAttempt attempt, int reached, double start = 0)
        {
            attempt.Start(start);
            double now = start;
            for (int i = 0; i < reached; i++)
            {
                now += 1.0;
                Assert.That(attempt.Confirm(now), Is.EqualTo(LockStep.Advanced));
            }

            return now;
        }

        [Test]
        public void SingleWindow_ConfirmInsideWindow_Opens()
        {
            LockAttempt attempt = Tumblers(1);
            attempt.Start(0);

            Assert.That(attempt.Confirm(1.0), Is.EqualTo(LockStep.Opened));
            Assert.That(attempt.IsOpen, Is.True);
            Assert.That(attempt.IsRunning, Is.False);
        }

        [Test]
        public void Confirm_OnWindowEdges_Succeeds()
        {
            LockAttempt early = Tumblers(1);
            early.Start(0);
            Assert.That(early.Confirm(0.8), Is.EqualTo(LockStep.Opened));

            LockAttempt late = Tumblers(1);
            late.Start(0);
            Assert.That(late.Confirm(1.2), Is.EqualTo(LockStep.Opened));
        }

        [Test]
        public void Confirm_TooEarly_ReturnsEarlyAndKeepsRunning()
        {
            LockAttempt attempt = Tumblers(1);
            attempt.Start(0);

            Assert.That(attempt.Confirm(0.5), Is.EqualTo(LockStep.Early));
            Assert.That(attempt.IsRunning, Is.True);
            Assert.That(attempt.Reached, Is.EqualTo(0));
        }

        [Test]
        public void Confirm_TooLate_ReturnsLate()
        {
            LockAttempt attempt = Tumblers(1);
            attempt.Start(0);

            Assert.That(attempt.Confirm(1.3), Is.EqualTo(LockStep.Late));
        }

        [Test]
        public void ThreeTumblers_SuccessesAdvanceThenOpen()
        {
            LockAttempt attempt = Tumblers(3);
            attempt.Start(0);

            Assert.That(attempt.Confirm(1.0), Is.EqualTo(LockStep.Advanced));
            Assert.That(attempt.Reached, Is.EqualTo(1));
            Assert.That(attempt.Confirm(2.0), Is.EqualTo(LockStep.Advanced));
            Assert.That(attempt.Confirm(3.0), Is.EqualTo(LockStep.Opened));
            Assert.That(attempt.IsOpen, Is.True);
        }

        [Test]
        public void Miss_StepsBackOneTumbler()
        {
            LockAttempt attempt = Tumblers(3);
            double now = Reach(attempt, 2);

            Assert.That(attempt.Confirm(now + 0.1), Is.EqualTo(LockStep.Early));
            Assert.That(attempt.Reached, Is.EqualTo(1));
        }

        [Test]
        public void Miss_AtZero_StaysAtZero()
        {
            LockAttempt attempt = Tumblers(3);
            attempt.Start(0);

            attempt.Confirm(0.1);
            Assert.That(attempt.Reached, Is.EqualTo(0));
        }

        [Test]
        public void CueTimeout_IsLateMiss()
        {
            LockAttempt attempt = Tumblers(3);
            double now = Reach(attempt, 1);

            Assert.That(attempt.Update(now + 1.5), Is.EqualTo(LockStep.None));
            Assert.That(attempt.Update(now + 1.7), Is.EqualTo(LockStep.Late));
            Assert.That(attempt.Reached, Is.EqualTo(0));
        }

        [Test]
        public void RetryPause_IgnoresConfirmThenRestartsCue()
        {
            LockAttempt attempt = Tumblers(1);
            attempt.Start(0);
            attempt.Confirm(0.2);

            Assert.That(attempt.Confirm(0.3), Is.EqualTo(LockStep.None));
            Assert.That(attempt.Progress(0.3), Is.EqualTo(0f));
            attempt.Update(0.2 + LockAttempt.RetryDelay);
            Assert.That(attempt.Confirm(0.2 + LockAttempt.RetryDelay + 1.0), Is.EqualTo(LockStep.Opened));
        }

        [Test]
        public void Cancel_KeepsReached_AndStartResumes()
        {
            LockAttempt attempt = Tumblers(3);
            Reach(attempt, 2);

            attempt.Cancel();
            Assert.That(attempt.IsRunning, Is.False);
            Assert.That(attempt.Reached, Is.EqualTo(2));

            attempt.Start(10);
            Assert.That(attempt.Confirm(11.0), Is.EqualTo(LockStep.Opened));
        }

        [Test]
        public void Progress_AndWindow_AreNormalisedByCueDuration()
        {
            LockAttempt attempt = Tumblers(1);
            attempt.Start(0);

            Assert.That(attempt.Progress(0.8), Is.EqualTo(0.5f).Within(1e-5));
            Assert.That(attempt.WindowStart, Is.EqualTo(0.5f).Within(1e-5));
            Assert.That(attempt.WindowEnd, Is.EqualTo(0.75f).Within(1e-5));
        }

        [Test]
        public void LockWindow_ClampsInvalidValues()
        {
            var window = new LockWindow(1.0, 0.5, 0.2);

            Assert.That(window.Latest, Is.EqualTo(1.0));
            Assert.That(window.CueDuration, Is.EqualTo(1.1).Within(1e-9));
        }

        [Test]
        public void EmptyWindows_Throws()
        {
            Assert.Throws<ArgumentException>(() => new LockAttempt(new LockWindow[0]));
        }
    }
}
