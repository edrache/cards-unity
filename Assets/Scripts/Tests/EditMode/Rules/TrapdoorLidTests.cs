using NUnit.Framework;

namespace OsrDungeon.Rules.Tests
{
    public sealed class TrapdoorLidTests
    {
        [Test]
        public void PoleStrike_SwingsOpenForThreeSeconds()
        {
            var lid = new TrapdoorLid();

            Assert.That(lid.Strike(10), Is.EqualTo(LidResponse.SwungOpen));
            Assert.That(lid.IsOpenHole, Is.True);

            lid.Update(12.99);
            Assert.That(lid.State, Is.EqualTo(LidState.SwungOpen));

            lid.Update(13.0);
            Assert.That(lid.State, Is.EqualTo(LidState.Closed));
            Assert.That(lid.IsOpenHole, Is.False);
        }

        [Test]
        public void StrikeOnOpenHole_ReturnsNone()
        {
            var swung = new TrapdoorLid();
            swung.Strike(0);
            Assert.That(swung.Strike(1), Is.EqualTo(LidResponse.None));

            var ajar = new TrapdoorLid();
            ajar.Fall();
            Assert.That(ajar.Strike(1), Is.EqualTo(LidResponse.None));
            Assert.That(ajar.State, Is.EqualTo(LidState.Ajar));
        }

        [Test]
        public void HingeStrike_JamsClosedLid_AndJammedLidDoesNotDropWeight()
        {
            var lid = new TrapdoorLid();

            Assert.That(lid.StrikeHinge(), Is.EqualTo(LidResponse.Jammed));
            Assert.That(lid.State, Is.EqualTo(LidState.Jammed));
            Assert.That(lid.DropsWeight, Is.False);
            Assert.That(lid.Strike(0), Is.EqualTo(LidResponse.Hollow));
            Assert.That(lid.State, Is.EqualTo(LidState.Jammed));
        }

        [Test]
        public void HingeStrike_OnOpenLid_ReturnsNone()
        {
            var lid = new TrapdoorLid();
            lid.Strike(0);

            Assert.That(lid.StrikeHinge(), Is.EqualTo(LidResponse.None));
            Assert.That(lid.State, Is.EqualTo(LidState.SwungOpen));
        }

        [Test]
        public void Unjam_RearmsLid()
        {
            var lid = new TrapdoorLid();
            lid.StrikeHinge();

            Assert.That(lid.Unjam(), Is.EqualTo(LidResponse.Rearmed));
            Assert.That(lid.State, Is.EqualTo(LidState.Closed));
            Assert.That(lid.DropsWeight, Is.True);
            Assert.That(lid.Unjam(), Is.EqualTo(LidResponse.None));
        }

        [Test]
        public void Fall_LeavesLidAjar_AndAjarNeverCloses()
        {
            var lid = new TrapdoorLid();

            lid.Fall();
            lid.Update(1000);

            Assert.That(lid.State, Is.EqualTo(LidState.Ajar));
            Assert.That(lid.IsOpenHole, Is.True);
        }

        [Test]
        public void Fall_DoesNotOpenJammedLid()
        {
            var lid = new TrapdoorLid();
            lid.StrikeHinge();

            lid.Fall();

            Assert.That(lid.State, Is.EqualTo(LidState.Jammed));
        }

        [Test]
        public void SwungOpenLid_DropsWeight()
        {
            var lid = new TrapdoorLid();
            lid.Strike(0);

            Assert.That(lid.DropsWeight, Is.True);
        }

        [Test]
        public void Reset_FromAjar_Closed()
        {
            var lid = new TrapdoorLid();
            lid.Fall();
            lid.Reset();

            Assert.That(lid.State, Is.EqualTo(LidState.Closed));
            Assert.That(lid.IsOpenHole, Is.False);
        }

        [Test]
        public void Reset_FromJammed_ClosedAndDropsWeight()
        {
            var lid = new TrapdoorLid();
            lid.StrikeHinge();
            lid.Reset();

            Assert.That(lid.State, Is.EqualTo(LidState.Closed));
            Assert.That(lid.DropsWeight, Is.True);
        }

        [Test]
        public void Reset_FromSwungOpen_StaysClosedAfterOldCloseTime()
        {
            var lid = new TrapdoorLid();
            lid.Strike(0);
            lid.Reset();
            lid.Update(5);

            Assert.That(lid.State, Is.EqualTo(LidState.Closed));
            Assert.That(lid.Strike(6), Is.EqualTo(LidResponse.SwungOpen));
        }
    }
}
