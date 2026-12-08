using NUnit.Framework;

namespace OsrDungeon.Rules.Tests
{
    public sealed class DraftTests
    {
        [Test]
        public void Strength_IsOneAtSourceAndZeroAtRadius()
        {
            Assert.That(Draft.Strength(0, 2.5), Is.EqualTo(1).Within(1e-9));
            Assert.That(Draft.Strength(2.5, 2.5), Is.EqualTo(0).Within(1e-9));
            Assert.That(Draft.Strength(5, 2.5), Is.EqualTo(0));
            Assert.That(Draft.Strength(1, 0), Is.EqualTo(0));
            Assert.That(Draft.Strength(1.25, 2.5), Is.EqualTo(0.5).Within(1e-9));
        }

        [Test]
        public void Flicker_StaysWithinDepth()
        {
            foreach (double strength in new[] { 0.0, 0.5, 1.0 })
            {
                double lowest = 1;
                for (int i = 0; i < 500; i++)
                {
                    double value = Draft.Flicker(strength, i * 0.037);
                    Assert.That(value, Is.InRange(1 - Draft.FlickerDepth * strength - 1e-9, 1.0));
                    if (value < lowest)
                        lowest = value;
                }

                if (strength == 0)
                    Assert.That(lowest, Is.EqualTo(1));
                else
                    Assert.That(lowest, Is.LessThan(1 - Draft.FlickerDepth * strength * 0.5), "the flame should visibly dip");
            }
        }
    }
}
