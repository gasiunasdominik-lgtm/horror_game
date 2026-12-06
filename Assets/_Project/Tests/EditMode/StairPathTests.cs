using NUnit.Framework;
using UnityEngine;
using Vchod.Enemy;

namespace Vchod.Tests
{
    public sealed class StairPathTests
    {
        private const float Storey = 2.72f;

        [Test]
        public void ArrivingFromBelowStartsOneStoreyDownAndEndsOnThisFloor()
        {
            var path = StairPath.Arrive(fromAbove: false, Storey);
            Assert.AreEqual(-Storey, path[0].y, 1e-4f);
            Assert.AreEqual(0f, path[^1].y, 1e-4f);
            // Climbs the far (up, west) flight first, comes up the near (down, east) one.
            Assert.Less(path[0].x, 0f);
            Assert.Greater(path[^1].x, 0f);
        }

        [Test]
        public void ArrivingFromAboveIsTheMirror()
        {
            var below = StairPath.Arrive(false, Storey);
            var above = StairPath.Arrive(true, Storey);
            for (var i = 0; i < below.Count; i++)
            {
                Assert.AreEqual(-below[i].x, above[i].x, 1e-4f);
                Assert.AreEqual(-below[i].y, above[i].y, 1e-4f);
                Assert.AreEqual(below[i].z, above[i].z, 1e-4f);
            }
        }

        [Test]
        public void HeightNeverJumpsMoreThanAFlight()
        {
            foreach (var fromAbove in new[] { false, true })
            {
                var path = StairPath.Arrive(fromAbove, Storey);
                for (var i = 1; i < path.Count; i++)
                    Assert.LessOrEqual(Mathf.Abs(path[i].y - path[i - 1].y), Storey * 0.5f + 1e-4f);
            }
        }

        [Test]
        public void LeavingIsArrivingReversed()
        {
            var arrive = StairPath.Arrive(true, Storey);
            var leave = StairPath.Leave(goingUp: true, Storey);
            Assert.AreEqual(arrive[0], leave[^1]);
            Assert.AreEqual(arrive[^1], leave[0]);
        }

        [TestCase(2, 1, 3, true)]   // from the floor above
        [TestCase(0, 1, 3, false)]  // from the floor below
        [TestCase(0, 2, 3, false)]  // top floor: nothing above, so from below
        [TestCase(1, 0, 3, true)]   // ground floor: nothing below
        [TestCase(1, 1, 3, false)]  // same floor: any real side
        [TestCase(0, 0, 3, true)]
        [TestCase(2, 2, 3, false)]
        public void ComesFromARealFlight(int from, int to, int floors, bool expectAbove)
        {
            Assert.AreEqual(expectAbove, StairPath.FromAbove(from, to, floors));
        }

        [Test]
        public void WalkIsLongEnoughToHearHimComing()
        {
            // ~8 m of stairs: several seconds of boots before he steps onto the floor.
            Assert.Greater(StairPath.Length(StairPath.Arrive(false, Storey)) / 1.2f, 5f);
        }
    }
}
