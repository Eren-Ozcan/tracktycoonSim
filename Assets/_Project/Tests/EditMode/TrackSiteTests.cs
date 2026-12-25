using NUnit.Framework;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Tests
{
    public class TrackSiteTests
    {
        const int Me = 0;
        const int Friend = 1;

        static readonly GridCell Pile = new GridCell(0, -5);

        TrackSite site;

        [SetUp]
        public void SetUp()
        {
            site = new TrackSite(new LotArea { MinX = -4, MinZ = 0, MaxX = 4, MaxZ = 8 });
        }

        void Fit(TrackPieceType type, int x, int z, int turns)
        {
            Assert.That(site.Take(Me, site.AddLoose(type, Pile)), Is.EqualTo(BuildRefusal.None));
            Assert.That(site.Fit(Me, new GridCell(x, z), turns), Is.EqualTo(BuildRefusal.None), $"{type} at {x}, {z}");
        }

        void BuildSmallestLap()
        {
            Fit(TrackPieceType.StartLine, 0, 2, 0);
            Fit(TrackPieceType.CornerRight, 0, 3, 0);
            Fit(TrackPieceType.CornerRight, 2, 4, 1);
            Fit(TrackPieceType.Straight, 3, 2, 0);
            Fit(TrackPieceType.CornerRight, 3, 1, 2);
            Fit(TrackPieceType.CornerRight, 1, 0, 3);
        }

        [Test]
        public void CarriedPiece_BecomesRoad_WhereThePlayerFitsIt()
        {
            int piece = site.AddLoose(TrackPieceType.Straight, Pile);
            Assert.That(site.Fit(Me, new GridCell(0, 0), 0), Is.EqualTo(BuildRefusal.HandsEmpty));
            site.Take(Me, piece);
            Assert.That(site.CarriedBy(Me), Is.EqualTo(piece));
            Assert.That(site.Fit(Me, new GridCell(0, 0), 1), Is.EqualTo(BuildRefusal.None));
            Assert.That(site.IsFitted(piece), Is.True);
            Assert.That(site.CarriedBy(Me), Is.EqualTo(-1));
        }

        [Test]
        public void FittedPiece_CanBeTakenOut_AndFittedElsewhere()
        {
            Fit(TrackPieceType.CornerLeft, 0, 0, 0);
            Assert.That(site.Take(Me, 0), Is.EqualTo(BuildRefusal.None));
            Assert.That(site.Validate().Has(TrackIssueKind.NoPieces), Is.True);
            Assert.That(site.Fit(Me, new GridCell(3, 4), 2), Is.EqualTo(BuildRefusal.None));
        }

        [Test]
        public void Fitting_IsRefused_OnOtherPieces_AndOutsideTheLot()
        {
            Fit(TrackPieceType.CornerRight, 0, 0, 0);
            site.Take(Me, site.AddLoose(TrackPieceType.LongStraight, Pile));
            Assert.That(site.CanFit(Me, new GridCell(1, 1), 0), Is.EqualTo(BuildRefusal.Overlap));
            Assert.That(site.CanFit(Me, new GridCell(4, 8), 0), Is.EqualTo(BuildRefusal.OutsideLot), "Only half of it is on the lot.");
            Assert.That(site.CanFit(Me, new GridCell(4, 7), 0), Is.EqualTo(BuildRefusal.None));
        }

        [Test]
        public void LoosePieces_AndRoad_KeepOutOfEachOthersWay()
        {
            Fit(TrackPieceType.Straight, 0, 0, 0);
            site.Take(Me, site.AddLoose(TrackPieceType.Straight, Pile));
            Assert.That(site.PutDown(Me, new GridCell(0, 0)), Is.EqualTo(BuildRefusal.OnTheRoad));
            Assert.That(site.PutDown(Me, new GridCell(0, 1)), Is.EqualTo(BuildRefusal.None));
            site.Take(Me, site.AddLoose(TrackPieceType.Straight, Pile));
            Assert.That(site.CanFit(Me, new GridCell(0, 1), 0), Is.EqualTo(BuildRefusal.LoosePieceInTheWay));
        }

        [Test]
        public void KitThatReachesOntoARoadCell_CountsAsLyingOnIt()
        {
            Fit(TrackPieceType.Straight, 0, 0, 0);
            site.Take(Me, site.AddLoose(TrackPieceType.WideCorner, Pile));
            Assert.That(site.PutDown(Me, new GridCell(1, 0), new GridCell(0, 0)), Is.EqualTo(BuildRefusal.OnTheRoad));
            Assert.That(site.CarriedBy(Me), Is.GreaterThanOrEqualTo(0), "A refused piece stays in the hands.");
            site.PutDown(Me, new GridCell(1, 0), new GridCell(2, 0));
            site.Take(Me, site.AddLoose(TrackPieceType.Straight, Pile));
            Assert.That(site.CanFit(Me, new GridCell(2, 0), 0), Is.EqualTo(BuildRefusal.LoosePieceInTheWay));
        }

        [Test]
        public void TwoPlayers_FitAndPutDown_TheirOwnPieces()
        {
            int mine = site.AddLoose(TrackPieceType.Straight, Pile);
            int theirs = site.AddLoose(TrackPieceType.LongStraight, Pile);
            site.Take(Me, mine);
            site.Take(Friend, theirs);
            Assert.That(site.Fit(Friend, new GridCell(0, 0), 0), Is.EqualTo(BuildRefusal.None));
            Assert.That((site.IsFitted(theirs), site.IsFitted(mine)), Is.EqualTo((true, false)));
            Assert.That(site.CarriedBy(Me), Is.EqualTo(mine));
            Assert.That(site.PutDown(Friend, Pile), Is.EqualTo(BuildRefusal.HandsEmpty));
        }

        [Test]
        public void TwoPlayers_EachCarryOnePiece_AndNotTheSame()
        {
            int first = site.AddLoose(TrackPieceType.Straight, Pile);
            int second = site.AddLoose(TrackPieceType.Straight, Pile);
            site.Take(Me, first);
            Assert.That(site.Take(Friend, first), Is.EqualTo(BuildRefusal.PieceInUse));
            Assert.That(site.Take(Me, second), Is.EqualTo(BuildRefusal.HandsFull));
            Assert.That(site.Take(Friend, second), Is.EqualTo(BuildRefusal.None));
        }

        [Test]
        public void OnlyAClosedLap_CanBeLocked()
        {
            Assert.That(site.Lock(), Is.EqualTo(BuildRefusal.TrackNotClosed));
            BuildSmallestLap();
            Assert.That(site.Lock(), Is.EqualTo(BuildRefusal.None));
        }

        [Test]
        public void LockedRoad_DoesNotChange_ButLoosePiecesMayBeMoved()
        {
            BuildSmallestLap();
            site.Lock();
            Assert.That(site.Take(Me, 0), Is.EqualTo(BuildRefusal.TrackLocked));
            int loose = site.AddLoose(TrackPieceType.Straight, Pile);
            Assert.That(site.Take(Me, loose), Is.EqualTo(BuildRefusal.None));
            Assert.That(site.Fit(Me, new GridCell(-4, 8), 0), Is.EqualTo(BuildRefusal.TrackLocked));
            Assert.That(site.PutDown(Me, Pile), Is.EqualTo(BuildRefusal.None));
            site.Unlock();
            Assert.That(site.Take(Me, 0), Is.EqualTo(BuildRefusal.None));
        }

        [Test]
        public void TurningAPiece_KeepsItsMiddleNearTheSameSpot([Values] TrackPieceType type)
        {
            var spot = new TrackPoint(9f, 14f);
            for (int turns = 0; turns < 4; turns++)
            {
                GridCell cell = TrackSite.CellAround(spot, type, turns);
                TrackPoint middle = TrackPoint.CentreOf(cell) + TrackSite.MiddleOf(type).Rotated(turns);
                Assert.That(middle.DistanceTo(spot), Is.LessThan(TrackGrid.CellSize * 0.75f), $"{turns} turns");
            }
        }

        [Test]
        public void Copy_FollowsTheHost_ThroughEveryPlaceOfAPiece()
        {
            BuildSmallestLap();
            int loose = site.AddLoose(TrackPieceType.WideCorner, Pile);
            var copy = new TrackSite(new LotArea { MinX = -4, MinZ = 0, MaxX = 4, MaxZ = 8 });
            void Follow()
            {
                for (int i = 0; i < site.Count; i++)
                {
                    copy.Mirror(i, site[i], Pile);
                }

                copy.MirrorLock(site.IsLocked);
            }

            Follow();
            Assert.That(copy.Count, Is.EqualTo(site.Count));
            Assert.That(copy.Validate().IsValid, Is.True);
            site.Take(Friend, loose);
            Follow();
            Assert.That(copy.CarriedBy(Friend), Is.EqualTo(loose));
            Assert.That(copy.CanTake(Me, loose), Is.EqualTo(BuildRefusal.PieceInUse));
            site.PutDown(Friend, Pile);
            site.Lock();
            Follow();
            Assert.That((copy.SomeoneCarries, copy.IsLocked), Is.EqualTo((false, true)));
            Assert.That(copy.CanTake(Me, 0), Is.EqualTo(BuildRefusal.TrackLocked));
        }
    }
}
