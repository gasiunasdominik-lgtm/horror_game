using NUnit.Framework;
using Vchod.Enemy;

namespace Vchod.Tests
{
    public sealed class DistantPresenceTests
    {
        [TestCase(2, 1)]
        [TestCase(0, 1)]
        public void AFloorAwayHeIsAlwaysHeardSomehow(int his, int player)
        {
            for (var r = 0.0; r < 1.0; r += 0.05)
                Assert.AreNotEqual(DistantCue.None, DistantPresence.Pick(his, player, r));
        }

        [TestCase(1, 1)] // on the player's floor: he is heard directly, no distant cue
        [TestCase(2, 0)] // two floors away: silence
        public void OtherwiseSilent(int his, int player)
        {
            Assert.AreEqual(DistantCue.None, DistantPresence.Pick(his, player, 0.3));
        }

        [Test]
        public void StepsAreTheMostCommonCue()
        {
            Assert.AreEqual(DistantCue.Steps, DistantPresence.Pick(2, 1, 0.1));
            Assert.AreEqual(DistantCue.Stairs, DistantPresence.Pick(2, 1, 0.6));
            Assert.AreEqual(DistantCue.Door, DistantPresence.Pick(2, 1, 0.9));
        }

        [Test]
        public void IntervalStaysInRange()
        {
            Assert.AreEqual(14f, DistantPresence.Interval(14f, 32f, 0.0), 1e-4f);
            Assert.AreEqual(32f, DistantPresence.Interval(14f, 32f, 1.0), 1e-4f);
            Assert.AreEqual(5f, DistantPresence.Interval(5f, 3f, 0.7), 1e-4f);
        }
    }
}
