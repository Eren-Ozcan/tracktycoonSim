using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Tests
{
    public class DayCycleTests
    {
        static readonly DayTuning Tuning = new DayTuning
        {
            OpeningSeconds = 100f,
            SessionLaps = 3,
            SessionBreakSeconds = 10f,
            TruckCapacity = 2,
        };

        DayCycle cycle;

        [SetUp]
        public void SetUp() => cycle = new DayCycle(Tuning);

        [Test]
        public void Evening_HasNoClock()
        {
            Assert.That(cycle.Tick(100000f, 0), Is.EqualTo(DayChange.None));
            Assert.That((cycle.Phase, cycle.Day), Is.EqualTo((DayPhase.Evening, 1)));
        }

        [Test]
        public void OpenDay_RunsSessions_WithABreakBetween()
        {
            Assert.That(cycle.Open(), Is.True);
            Assert.That(cycle.Open(), Is.False, "It is open already.");
            Assert.That(cycle.Tick(1f, 0), Is.EqualTo(DayChange.SessionStarted));
            Assert.That(cycle.Tick(30f, 2), Is.EqualTo(DayChange.None));
            Assert.That(cycle.Tick(1f, 3), Is.EqualTo(DayChange.SessionEnded));
            Assert.That(cycle.Tick(9f, 0), Is.EqualTo(DayChange.None));
            Assert.That(cycle.Tick(2f, 0), Is.EqualTo(DayChange.SessionStarted));
        }

        [Test]
        public void WhenTimeIsUp_TheLastSessionIsDrivenToItsEnd()
        {
            cycle.Open();
            cycle.Tick(1f, 0);
            Assert.That(cycle.Tick(500f, 1), Is.EqualTo(DayChange.None));
            Assert.That((cycle.Phase, cycle.SecondsLeft), Is.EqualTo((DayPhase.Closing, 0f)));
            Assert.That(cycle.Tick(1f, 3), Is.EqualTo(DayChange.EveningBegan));
            Assert.That((cycle.Phase, cycle.Day), Is.EqualTo((DayPhase.Evening, 2)));
        }

        [Test]
        public void ClosingEarly_WaitsForTheSession_ButNotForABreak()
        {
            cycle.Open();
            cycle.Tick(1f, 0);
            Assert.That(cycle.Close(), Is.EqualTo(DayChange.None));
            Assert.That(cycle.Phase, Is.EqualTo(DayPhase.Closing));
            Assert.That(cycle.Tick(1f, 3), Is.EqualTo(DayChange.EveningBegan));

            cycle.Open();
            cycle.Tick(1f, 0);
            cycle.Tick(1f, 3);
            Assert.That(cycle.Close(), Is.EqualTo(DayChange.EveningBegan));
            Assert.That(cycle.Day, Is.EqualTo(3));
        }

        [Test]
        public void TimeRunningOutDuringABreak_StartsNoNewSession()
        {
            cycle.Open();
            cycle.Tick(1f, 0);
            cycle.Tick(95f, 3);
            Assert.That(cycle.Tick(20f, 0), Is.EqualTo(DayChange.EveningBegan));
        }

        [Test]
        public void Orders_FillTheTruck_AndAreDeliveredOnce()
        {
            Assert.That(cycle.Order(TrackPieceType.Straight), Is.True);
            Assert.That(cycle.Order(TrackPieceType.WideCorner), Is.True);
            Assert.That(cycle.Order(TrackPieceType.Straight), Is.False);
            Assert.That(cycle.TakeDelivery(), Is.EqualTo(new[] { TrackPieceType.Straight, TrackPieceType.WideCorner }));
            Assert.That(cycle.TakeDelivery().Any(), Is.False);
            Assert.That(cycle.Order(TrackPieceType.Straight), Is.True);
        }
    }
}
