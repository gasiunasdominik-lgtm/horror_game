using NUnit.Framework;
using Vchod.Player;
using Vchod.Systems;

namespace Vchod.Tests
{
    public sealed class StaminaTests
    {
        private static Stamina Make() => new(6f, 9f, 1.2f, 0.4f);

        [Test]
        public void SixSecondsOfSprintRunsYouDry()
        {
            var s = Make();
            for (var i = 0; i < 59; i++) s.Tick(0.1f, true);
            Assert.IsTrue(s.CanSprint);
            for (var i = 0; i < 2; i++) s.Tick(0.1f, true);
            Assert.IsTrue(s.Exhausted);
            Assert.IsFalse(s.CanSprint);
        }

        [Test]
        public void OutOfBreath_NoSprintUntilRecoveredEnough()
        {
            var s = Make();
            for (var i = 0; i < 61; i++) s.Tick(0.1f, true);
            Assert.IsTrue(s.Exhausted);
            for (var i = 0; i < 12; i++) s.Tick(0.1f, false); // the pause
            Assert.IsTrue(s.Exhausted);
            for (var i = 0; i < 34; i++) s.Tick(0.1f, false); // 3.4 s of recovery = 0.38
            Assert.IsTrue(s.Exhausted);
            for (var i = 0; i < 3; i++) s.Tick(0.1f, false);
            Assert.IsFalse(s.Exhausted);
            Assert.IsTrue(s.CanSprint);
        }

        [Test]
        public void BreathingHardMakesCoRiseFaster_ButNotClearSlower()
        {
            var settings = new CoSettings();
            var calm = new CoExposure { DistanceToSource = 5f };
            var hard = new CoExposure { DistanceToSource = 5f, Exertion = 1f };
            Assert.AreEqual(CoModel.RateFor(settings, calm) * (1f + settings.exertionBoost), CoModel.RateFor(settings, hard), 1e-4f);
            var window = new CoExposure { AtOpenWindow = true, Exertion = 1f };
            Assert.AreEqual(settings.windowRate, CoModel.RateFor(settings, window), 1e-4f);
            var stairs = new CoExposure { DistanceToSource = 50f, InStairwell = true, Exertion = 1f };
            Assert.AreEqual(settings.stairwellRate, CoModel.RateFor(settings, stairs), 1e-4f);
        }
    }
}
