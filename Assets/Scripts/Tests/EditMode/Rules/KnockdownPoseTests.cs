using NUnit.Framework;

namespace OsrDungeon.Rules.Tests
{
    public sealed class KnockdownPoseTests
    {
        [TestCase(0.1)]
        [TestCase(1.1)]
        [TestCase(5)]
        public void HandsCatchTheFallAndPushOffBeforeRecovery(double duration)
        {
            double scale = System.Math.Min(1, duration / 1.1);
            var catchPose = KnockdownPose.Sample(0.15 * scale, duration);
            Assert.That(catchPose.Brace, Is.GreaterThan(catchPose.Prone));
            Assert.That(KnockdownPose.Sample(0.3 * scale, duration).Impact, Is.GreaterThan(.95f));
            var down = KnockdownPose.Sample(duration / 2, duration);
            Assert.That(down.Prone, Is.EqualTo(1).Within(.02));
            Assert.That(down.Impact, Is.Zero);
            var rise = KnockdownPose.Sample(duration - .28 * scale, duration);
            Assert.That(rise.Brace, Is.GreaterThan(rise.Prone));
            Assert.That(KnockdownPose.Sample(0, duration), Is.EqualTo(default(KnockdownPose)));
            Assert.That(KnockdownPose.Sample(duration, duration), Is.EqualTo(default(KnockdownPose)));
        }
    }
}
