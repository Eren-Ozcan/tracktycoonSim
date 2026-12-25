using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Business;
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
            TruckCapacity = 2,
        };

        DayCycle cycle;

        [SetUp]
        public void SetUp() => cycle = new DayCycle(Tuning);

        [Test]
        public void Evening_HasNoClock()
        {
            Assert.That(cycle.Tick(100000f, 0, RiderState.Ready), Is.EqualTo(DayChange.None));
            Assert.That((cycle.Phase, cycle.Day), Is.EqualTo((DayPhase.Evening, 1)));
        }

        [Test]
        public void Session_StartsOnlyWithRiders_AndEndsAfterItsLaps()
        {
            Assert.That(cycle.Open(), Is.True);
            Assert.That(cycle.Open(), Is.False, "It is open already.");
            Assert.That(cycle.Tick(1f, 0, RiderState.None), Is.EqualTo(DayChange.None));
            Assert.That(cycle.Tick(1f, 0, RiderState.Ready), Is.EqualTo(DayChange.SessionStarted));
            Assert.That(cycle.Tick(30f, 2, RiderState.Ready), Is.EqualTo(DayChange.None));
            Assert.That(cycle.Tick(1f, 3, RiderState.None), Is.EqualTo(DayChange.SessionEnded));
            Assert.That(cycle.Tick(1f, 0, RiderState.None), Is.EqualTo(DayChange.None));
            Assert.That(cycle.Tick(1f, 0, RiderState.Ready), Is.EqualTo(DayChange.SessionStarted));
        }

        [Test]
        public void WhenTimeIsUp_TheLastSessionIsDrivenToItsEnd()
        {
            cycle.Open();
            cycle.Tick(1f, 0, RiderState.Ready);
            Assert.That(cycle.Tick(500f, 1, RiderState.None), Is.EqualTo(DayChange.GateClosed));
            Assert.That((cycle.Phase, cycle.SecondsLeft), Is.EqualTo((DayPhase.Closing, 0f)));
            Assert.That(cycle.Tick(1f, 2, RiderState.None), Is.EqualTo(DayChange.None));
            Assert.That(cycle.Tick(1f, 3, RiderState.None), Is.EqualTo(DayChange.SessionEnded));
            Assert.That(cycle.Tick(1f, 0, RiderState.None), Is.EqualTo(DayChange.EveningBegan));
            Assert.That((cycle.Phase, cycle.Day), Is.EqualTo((DayPhase.Evening, 2)));
        }

        [Test]
        public void WhoeverSitsInAKartAtClosingTime_StillDrives()
        {
            cycle.Open();
            Assert.That(cycle.Close(), Is.True);
            Assert.That(cycle.Close(), Is.False);
            Assert.That(cycle.Tick(1f, 0, RiderState.Ready), Is.EqualTo(DayChange.SessionStarted));
            Assert.That(cycle.Tick(1f, 3, RiderState.None), Is.EqualTo(DayChange.SessionEnded));
            Assert.That(cycle.Tick(1f, 0, RiderState.None), Is.EqualTo(DayChange.EveningBegan));
        }

        [Test]
        public void Evening_WaitsForRidersWhoAreGettingIn()
        {
            var cycle = new DayCycle(new DayTuning { OpeningSeconds = 100f, SessionLaps = 3, TruckCapacity = 2 });
            cycle.Open();
            cycle.Close();
            Assert.That(cycle.Tick(1f, 0, RiderState.Boarding), Is.EqualTo(DayChange.None));
            Assert.That(cycle.Tick(1f, 0, RiderState.Ready), Is.EqualTo(DayChange.SessionStarted));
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

        [Test]
        public void Copy_TakesOverTheHostsDay()
        {
            cycle.Order(TrackPieceType.StartLine);
            cycle.Open();
            cycle.Tick(30f, 0, RiderState.None);
            var copy = new DayCycle(Tuning);
            copy.Mirror(cycle.Day, cycle.Phase, cycle.SecondsLeft, cycle.Ordered);
            Assert.That((copy.Day, copy.Phase, copy.SecondsLeft), Is.EqualTo((cycle.Day, DayPhase.Open, 70f)));
            Assert.That(copy.Ordered, Is.EqualTo(new[] { TrackPieceType.StartLine }));
        }
    }
}
