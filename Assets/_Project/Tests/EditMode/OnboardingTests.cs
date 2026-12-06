using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Vchod.Systems;
using Vchod.World;

namespace Vchod.Tests
{
    public sealed class OnboardingTests
    {
        [TestCase(0, 5)] // P
        [TestCase(1, 2)]
        [TestCase(2, 5)]
        [TestCase(3, 5)]
        public void FloorNumbersHaveTheirStrokes(int floor, int strokes)
        {
            var segments = FloorNumber.Segments(floor);
            Assert.AreEqual(strokes, FloorNumber.StrokeCount(segments));
            Assert.AreEqual(strokes, FloorNumber.Boxes(segments).Count());
        }

        [Test]
        public void EveryFloorOfTheHouseHasANumber()
        {
            for (var f = 0; f < 6; f++) Assert.Greater(FloorNumber.Segments(f), 0, $"floor {f}");
        }

        [Test]
        public void StrokesStayInsideTheDigit()
        {
            foreach (var (pos, size) in FloorNumber.Boxes(FloorNumber.Segments(2)))
            {
                Assert.LessOrEqual(Mathf.Abs(pos.x) + size.x * 0.5f, FloorNumber.Width * 0.5f + FloorNumber.Stroke);
                Assert.LessOrEqual(Mathf.Abs(pos.y) + size.y * 0.5f, FloorNumber.Height * 0.5f + FloorNumber.Stroke);
            }
        }

        [Test]
        public void HintsAreRememberedAndCanBeReset()
        {
            OnboardingHints.ResetAll();
            foreach (var id in OnboardingHints.Ids) Assert.IsFalse(OnboardingHints.Seen(id));
            PlayerPrefs.SetInt(OnboardingHints.Prefix + "co", 1);
            Assert.IsTrue(OnboardingHints.Seen("co"));
            OnboardingHints.ResetAll();
            Assert.IsFalse(OnboardingHints.Seen("co"));
        }
    }
}
