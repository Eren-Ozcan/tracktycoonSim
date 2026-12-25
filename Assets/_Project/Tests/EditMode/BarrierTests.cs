using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Tests
{
    public class BarrierTests
    {
        const int Me = 0;
        const int Friend = 1;
        static readonly GridCell Pile = new GridCell(0, -5);

        TrackSite site;

        [SetUp]
        public void SetUp() => site = new TrackSite(new LotArea { MinX = -4, MinZ = 0, MaxX = 4, MaxZ = 8 });

        int Lay(TrackPieceType type, int x, int z, int turns) => site.AddFitted(new PlacedTrackPiece(type, new GridCell(x, z), turns));

        void CarryOne()
        {
            site.AddBarrier();
            Assert.That(site.TakeFromStack(Me), Is.EqualTo(BuildRefusal.None));
        }

        [Test]
        public void Barrier_GoesFromTheStack_ToACorner_AndBack()
        {
            int corner = Lay(TrackPieceType.CornerRight, 0, 0, 0);
            Assert.That(site.TakeFromStack(Me), Is.EqualTo(BuildRefusal.StackEmpty));
            CarryOne();
            Assert.That(site.TakeFromStack(Friend), Is.EqualTo(BuildRefusal.StackEmpty));
            Assert.That(site.FitBarrier(Me, new GridCell(0, 0)), Is.EqualTo(BuildRefusal.None));
            Assert.That(site.BarrierAt(corner), Is.Zero);
            Assert.That(site.HandsAreFree(Me), Is.True);
            Assert.That(site.TakeOffBarrier(Friend, 0), Is.EqualTo(BuildRefusal.None));
            Assert.That(site.PutOnStack(Friend), Is.EqualTo(BuildRefusal.None));
            Assert.That(site.Barriers.Single().Place, Is.EqualTo(BarrierPlace.Stacked));
        }

        [Test]
        public void Barrier_NeedsACorner_WithoutOne()
        {
            Lay(TrackPieceType.Straight, 0, 0, 0);
            Lay(TrackPieceType.CornerLeft, 3, 3, 0);
            CarryOne();
            Assert.That(site.FitBarrier(Me, new GridCell(0, 0)), Is.EqualTo(BuildRefusal.NoCornerHere));
            Assert.That(site.FitBarrier(Me, new GridCell(-4, 8)), Is.EqualTo(BuildRefusal.NoCornerHere));
            Assert.That(site.FitBarrier(Me, new GridCell(3, 3)), Is.EqualTo(BuildRefusal.None));
            CarryOne();
            Assert.That(site.FitBarrier(Me, new GridCell(3, 3)), Is.EqualTo(BuildRefusal.HasBarrier));
        }

        [Test]
        public void Corner_CannotBeTakenOut_BeforeItsBarrier()
        {
            int corner = Lay(TrackPieceType.WideCorner, 0, 0, 0);
            CarryOne();
            site.FitBarrier(Me, new GridCell(0, 0));
            Assert.That(site.Take(Me, corner), Is.EqualTo(BuildRefusal.BarrierOnIt));
            site.TakeOffBarrier(Me, 0);
            Assert.That(site.Take(Me, corner), Is.EqualTo(BuildRefusal.HandsFull));
            site.PutOnStack(Me);
            Assert.That(site.Take(Me, corner), Is.EqualTo(BuildRefusal.None));
        }

        [Test]
        public void Barriers_AreRoad_SoTheDayLocksThem()
        {
            Lay(TrackPieceType.CornerRight, 0, 0, 0);
            CarryOne();
            site.FitBarrier(Me, new GridCell(0, 0));
            CarryOne();
            site.MirrorLock(true);
            Assert.That(site.FitBarrier(Me, new GridCell(0, 0)), Is.EqualTo(BuildRefusal.TrackLocked));
            Assert.That(site.PutOnStack(Me), Is.EqualTo(BuildRefusal.None));
            Assert.That(site.TakeOffBarrier(Me, 0), Is.EqualTo(BuildRefusal.TrackLocked));
        }

        [Test]
        public void Hands_HoldOneThing()
        {
            int piece = site.AddLoose(TrackPieceType.Straight, Pile);
            CarryOne();
            Assert.That(site.Take(Me, piece), Is.EqualTo(BuildRefusal.HandsFull));
            site.PutOnStack(Me);
            site.HoldsOther = player => player == Me;
            Assert.That(site.Take(Me, piece), Is.EqualTo(BuildRefusal.HandsFull), "A tool, for example.");
            Assert.That(site.TakeFromStack(Me), Is.EqualTo(BuildRefusal.HandsFull));
            Assert.That(site.Take(Friend, piece), Is.EqualTo(BuildRefusal.None));
        }

        [Test]
        public void RoadUnderABrokenKart_StaysWhereItIs()
        {
            int piece = Lay(TrackPieceType.Straight, 0, 0, 0);
            site.HasKart = cell => cell.Equals(new GridCell(0, 0)) || cell.Equals(new GridCell(2, 2));
            Assert.That(site.Take(Me, piece), Is.EqualTo(BuildRefusal.KartOnIt));
            site.Take(Me, site.AddLoose(TrackPieceType.Straight, Pile));
            Assert.That(site.Fit(Me, new GridCell(2, 2), 0), Is.EqualTo(BuildRefusal.KartOnIt));
            Assert.That(site.Fit(Me, new GridCell(2, 3), 0), Is.EqualTo(BuildRefusal.None));
        }

        /// <summary>A barrier is made for a corner to the right; on one to the left it has to follow the same road.</summary>
        [Test]
        public void Barrier_FollowsTheRoad_OfEveryCorner([Values(TrackPieceType.CornerRight, TrackPieceType.CornerLeft, TrackPieceType.WideCorner)] TrackPieceType type)
        {
            for (int turns = 0; turns < 4; turns++)
            {
                var corner = new PlacedTrackPiece(type, new GridCell(2, 3), turns);
                PlacedTrackPiece barrier = TrackSite.BarrierPlacement(corner);
                Assert.That(barrier.Shape.Radius, Is.EqualTo(corner.Shape.Radius));
                for (float along = 0f; along <= 1f; along += 0.25f)
                {
                    TrackPoint road = PointOn(corner, along);
                    float nearest = Enumerable.Range(0, 101).Min(step => PointOn(barrier, step / 100f).DistanceTo(road));
                    Assert.That(nearest, Is.LessThan(0.1f), $"{turns} turns, at {along}");
                }

                Assert.That(barrier.OccupiedCells(), Is.EquivalentTo(corner.OccupiedCells()), $"{turns} turns");
            }
        }

        static TrackPoint PointOn(PlacedTrackPiece piece, float along) => TrackPoint.CentreOf(piece.Cell) + piece.Shape.PointAt(along).Rotated(piece.Turns);

        [Test]
        public void Barriers_ShareTheTruckWithThePieces()
        {
            var cycle = new DayCycle(new DayTuning { OpeningSeconds = 100f, SessionLaps = 3, TruckCapacity = 2 });
            Assert.That(cycle.OrderBarrier(), Is.True);
            Assert.That(cycle.Order(TrackPieceType.Straight), Is.True);
            Assert.That(cycle.OrderBarrier(), Is.False);
            Assert.That(cycle.OrderedCount, Is.EqualTo(2));
            Assert.That(cycle.TakeDelivery(out int barriers), Is.EqualTo(new[] { TrackPieceType.Straight }));
            Assert.That((barriers, cycle.OrderedCount), Is.EqualTo((1, 0)));
        }
    }
}
