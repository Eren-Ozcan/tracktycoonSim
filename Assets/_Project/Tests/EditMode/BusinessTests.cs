using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Karts;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Tests
{
    /// <summary>Rules of customers and money, with fixed numbers so that balancing the game never breaks them.</summary>
    public class BusinessTests
    {
        static BusinessTuning Tuning() => new BusinessTuning
        {
            StartMoney = 500,
            StartKarts = 3,
            MaxKarts = 5,
            TicketPrice = 20,
            FuelPrice = 4,
            PiecePrice = 150,
            KartPrice = 1000,
            ArrivalSeconds = 10f,
            QueueSpots = 3,
            FamilyShare = 0.5f,
            GatherSeconds = 8f,
            BoardSeconds = 2f,
            HappyFrom = 0.65f,
            Family = new CustomerTaste
            {
                IdealDifficulty = 0f, DifficultyTolerance = 0.7f, PatienceSeconds = 40f, DifficultyWeight = 0.62f, WaitWeight = 0.38f,
            },
            SpeedFan = new CustomerTaste
            {
                IdealDifficulty = 1f, DifficultyTolerance = 0.7f, WantedSpeed = 0.4f, PatienceSeconds = 30f,
                DifficultyWeight = 0.4f, SpeedWeight = 0.23f, WaitWeight = 0.37f,
            },
            Track = new TrackScale
            {
                CornerPoints = 1f, DirectionChangePoints = 1f, EasyPoints = 4f, HardPoints = 14f, SlowSpeed = 5.5f, FastSpeed = 8.5f,
            },
        };

        static readonly KartSpecs Specs = new KartSpecs { TopSpeed = 11f };
        static readonly DriverTuning Driver = new DriverTuning { CorneringAcceleration = 5f, PlannedBraking = 5f };

        BusinessTuning tuning;
        Books books;
        CustomerService service;

        [SetUp]
        public void SetUp()
        {
            tuning = Tuning();
            books = new Books(tuning.StartMoney);
            service = new CustomerService(tuning, books, 1);
        }

        /// <summary>S start, I straight, L long straight, R and l tight corners, W wide right corner.</summary>
        static TrackCharacter CharacterOf(string lap)
        {
            var pieces = new List<PlacedTrackPiece>();
            foreach (char letter in lap)
            {
                TrackPieceType type = letter switch
                {
                    'S' => TrackPieceType.StartLine,
                    'I' => TrackPieceType.Straight,
                    'L' => TrackPieceType.LongStraight,
                    'R' => TrackPieceType.CornerRight,
                    'l' => TrackPieceType.CornerLeft,
                    _ => TrackPieceType.WideCorner,
                };
                pieces.Add(pieces.Count == 0
                    ? new PlacedTrackPiece(type, new GridCell(0, 0), 0)
                    : PlacedTrackPiece.JoinedTo(pieces[pieces.Count - 1].Exit, type, false));
            }

            TrackReport report = TrackValidator.Validate(pieces);
            Assert.That(report.IsValid, Is.True, string.Join("; ", report.Issues));
            var line = new RacingLine(pieces, report);
            return TrackCharacter.Of(line, new SpeedPlan(line, Specs, Driver), 1f / 6f, Tuning().Track);
        }

        const string Oval = "SLRRILRR";
        const string LongOval = "SLLLLLRRILLLLLRR";
        /// <summary>A plus sign: twelve tight corners that change direction again and again.</summary>
        const string Twisty = "SRlRRlRIRlRRlR";

        Verdict VerdictOf(CustomerType type, TrackCharacter track, float waited = 0f)
        {
            return Verdict.Of(tuning.TasteOf(type), track, waited, tuning.HappyFrom);
        }

        [Test]
        public void EasyTrack_PleasesFamilies_NotSpeedFans()
        {
            TrackCharacter oval = CharacterOf(Oval);
            Assert.That(VerdictOf(CustomerType.Family, oval).IsHappy, Is.True);
            Assert.That(VerdictOf(CustomerType.SpeedFan, oval).Complaint, Is.EqualTo(Complaint.TooEasy));
        }

        [Test]
        public void HardTrack_PleasesSpeedFans_NotFamilies()
        {
            var hard = new TrackCharacter(CharacterOf(Twisty).Difficulty, 0.4f);
            Assert.That(VerdictOf(CustomerType.SpeedFan, hard).IsHappy, Is.True);
            Assert.That(VerdictOf(CustomerType.Family, hard).Complaint, Is.EqualTo(Complaint.TooHard));
        }

        [Test]
        public void Difficulty_CountsCorners_NotWhereTheLapBegins()
        {
            TrackCharacter oval = CharacterOf(Oval);
            Assert.That(oval.Difficulty, Is.EqualTo(0f).Within(0.02f));
            Assert.That(CharacterOf(Twisty).Difficulty, Is.GreaterThan(0.9f));
            Assert.That(CharacterOf("SRRILRRL").Difficulty, Is.EqualTo(oval.Difficulty).Within(0.02f));
        }

        [Test]
        public void LongStraights_MakeATrackFaster()
        {
            Assert.That(CharacterOf(LongOval).Speed, Is.GreaterThan(CharacterOf(Oval).Speed + 0.1f));
        }

        [Test]
        public void Waiting_SpoilsEvenTheRightTrack()
        {
            foreach ((CustomerType type, TrackCharacter track) in new[]
            {
                (CustomerType.Family, new TrackCharacter(0f, 0f)),
                (CustomerType.SpeedFan, new TrackCharacter(1f, 1f)),
            })
            {
                float patience = tuning.TasteOf(type).PatienceSeconds;
                Assert.That(VerdictOf(type, track, patience).Satisfaction, Is.EqualTo(1f).Within(0.001f), "Not minded yet.");
                Assert.That(VerdictOf(type, track, 2f * patience).Complaint, Is.EqualTo(Complaint.WaitedTooLong));
            }
        }

        [Test]
        public void DayIsAccountedFor()
        {
            service.Open(new TrackCharacter(0f, 0f));
            Assert.That(service.SellTicket(), Is.False, "Nobody is here yet.");
            ServeTwo();
            Assert.That(service.StartSession(), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(books.TrySpend(Expense.Pieces, tuning.PiecePrice), Is.True);
            service.EndSession();
            Assert.That(service.Customers, Is.Empty);

            DaySummary day = books.CloseDay();
            Assert.That((day.TicketsSold, day.Income, day.Spent(Expense.Fuel), day.Spent(Expense.Pieces)), Is.EqualTo((2, 40, 8, 150)));
            Assert.That((day.Expenses, day.Net), Is.EqualTo((158, -118)));
            Assert.That(books.Money, Is.EqualTo(500 - 118));
            Assert.That(day.Visitors(CustomerType.Family) + day.Visitors(CustomerType.SpeedFan), Is.EqualTo(2));
            Assert.That(day.Complaints(Complaint.TooEasy), Is.EqualTo(day.Visitors(CustomerType.SpeedFan)));
            Assert.That(books.Today.Net, Is.Zero, "The next day starts empty.");
        }

        [Test]
        public void NothingIsBought_WithoutTheMoney()
        {
            Assert.That(books.TrySpend(Expense.Karts, tuning.KartPrice), Is.False);
            Assert.That((books.Money, books.Today.Expenses), Is.EqualTo((500, 0)));
        }

        [Test]
        public void Kart_IsGivenOnlyToATicketHolder_AndOnlyOnce()
        {
            service.Open(default);
            service.Tick(0.1f, true, 3);
            Assert.That(service.HandOut(0), Is.False, "No ticket yet.");
            service.SellTicket();
            Assert.That(service.HandOut(0), Is.True);
            service.Tick(10f, true, 3);
            service.SellTicket();
            Assert.That(service.HandOut(0), Is.False, "Someone sits in it.");
            Assert.That(service.HandOut(1), Is.True);
        }

        [Test]
        public void Session_StartsWhenAllKartsAreTaken_OrAfterAWhile()
        {
            service.Open(default);
            ServeTwo();
            service.Tick(0.1f, true, 2);
            Assert.That(service.Riders, Is.EqualTo(RiderState.Boarding), "They are still walking to the karts.");
            service.Tick(tuning.BoardSeconds, true, 2);
            Assert.That(service.Riders, Is.EqualTo(RiderState.Ready), "Both karts are taken.");
            service.Tick(0.1f, true, 3);
            Assert.That(service.Riders, Is.EqualTo(RiderState.Boarding), "One is still free.");
            service.Tick(8f, true, 3);
            Assert.That(service.Riders, Is.EqualTo(RiderState.Ready));
        }

        [Test]
        public void NextSession_GathersOnlyAfterTheKartsAreBack()
        {
            service.Open(default);
            ServeTwo();
            service.StartSession();
            service.Tick(tuning.ArrivalSeconds, true, 3);
            service.SellTicket();
            Assert.That(service.HandOut(2), Is.True);
            service.Tick(20f, true, 3);
            service.EndSession();
            service.Tick(0.1f, true, 3);
            Assert.That(service.Riders, Is.EqualTo(RiderState.Boarding), "The two free karts can still be handed out.");
            service.Tick(tuning.GatherSeconds, true, 3);
            Assert.That(service.Riders, Is.EqualTo(RiderState.Ready));
        }

        [Test]
        public void RiderOfABrokenKart_GoesHomeUnhappy_TheOthersDriveOn()
        {
            service.Open(new TrackCharacter(0f, 1f));
            ServeTwo();
            service.StartSession();
            Customer unlucky = service.In(CustomerState.Driving).Single(customer => customer.Kart == 1);
            service.Strand(1);
            service.Strand(1);
            Assert.That(unlucky.State, Is.EqualTo(CustomerState.Leaving));
            Assert.That((unlucky.Verdict.Value.IsHappy, unlucky.Verdict.Value.Complaint), Is.EqualTo((false, Complaint.BrokeDown)));
            Assert.That(service.In(CustomerState.Driving).Count(), Is.EqualTo(1));
            Assert.That((books.Today.TicketsSold, books.Today.Complaints(Complaint.BrokeDown)), Is.EqualTo((2, 1)), "The ticket stays paid.");
        }

        [Test]
        public void HeldTickets_CannotBeSpent_SoTheTillNeverGoesBelowZero()
        {
            service.Open(default);
            Assert.That(books.TrySpend(Expense.Pieces, 490), Is.True);
            service.Tick(0.1f, true, 3);
            service.SellTicket();
            Assert.That((books.Money, books.Available), Is.EqualTo((30, 10)));
            Assert.That(books.TrySpend(Expense.Pieces, 11), Is.False, "The customer may want it back.");
            Assert.That(books.TrySpend(Expense.Pieces, 10), Is.True);
            service.Close();
            Assert.That((books.Money, books.Held), Is.EqualTo((0, 0)));
        }

        [Test]
        public void Fuel_IsPaidOutOfTheTicket_EvenWithAnEmptyTill()
        {
            service.Open(default);
            books.TrySpend(Expense.Pieces, 500);
            ServeTwo();
            service.StartSession();
            Assert.That((books.Money, books.Held, books.Today.Spent(Expense.Fuel)), Is.EqualTo((32, 0, 8)));
        }

        [Test]
        public void TicketHolder_WhoWaitsTooLong_GetsTheMoneyBack()
        {
            service.Open(default);
            Customer first = null;
            service.Arrived += customer => first ??= customer;
            service.Tick(0.1f, true, 3);
            service.SellTicket();
            service.Tick(2f * tuning.TasteOf(first.Type).PatienceSeconds, false, 3);
            Assert.That(first.Verdict.Value.Complaint, Is.EqualTo(Complaint.WaitedTooLong));
            Assert.That((books.Money, books.Held, books.Today.TicketsSold), Is.EqualTo((500, 0, 0)));
        }

        [Test]
        public void Queue_IsLimited_AndNobodyWaitsForEver()
        {
            service.Open(default);
            int left = 0;
            var seen = new List<Customer>();
            service.Arrived += seen.Add;
            for (int second = 0; second < 200; second++)
            {
                service.Tick(1f, true, 3);
                Assert.That(service.Customers.Count, Is.LessThanOrEqualTo(tuning.QueueSpots));
            }

            left = seen.Count(customer => customer.State == CustomerState.Leaving);
            Assert.That(left, Is.GreaterThan(2));
            Assert.That(books.Today.Complaints(Complaint.WaitedTooLong), Is.EqualTo(left));
            Assert.That(books.Money, Is.EqualTo(500));
        }

        [Test]
        public void Closing_LetsRidersFinish_AndRefundsTicketsWithoutAKart()
        {
            service.Open(new TrackCharacter(0f, 1f));
            ServeTwo();
            service.Tick(10f, true, 3);
            service.SellTicket();
            service.Tick(10f, true, 3);
            Assert.That(service.Customers.Count, Is.EqualTo(4));
            service.Close();
            Assert.That(service.Customers.Select(customer => customer.State), Is.All.EqualTo(CustomerState.Seated));
            Assert.That((books.Today.TicketsSold, books.Money), Is.EqualTo((2, 540)));
            service.Tick(0.1f, false, 3);
            Assert.That(service.Riders, Is.EqualTo(RiderState.Ready), "The last session does not wait for more.");
        }

        void ServeTwo()
        {
            service.Tick(0.1f, true, 5);
            Assert.That(service.SellTicket(), Is.True);
            service.Tick(tuning.ArrivalSeconds, true, 5);
            Assert.That(service.SellTicket(), Is.True);
            Assert.That(service.HandOut(0) && service.HandOut(1), Is.True);
        }

        [Test]
        public void Copy_KnowsTheSameCustomers_AndHearsTheirVerdict()
        {
            var copy = new CustomerService(tuning, new Books(0), 2);
            var arrived = new List<Customer>();
            copy.Arrived += arrived.Add;
            var left = new List<Customer>();
            service.Left += left.Add;
            void Follow() => copy.Mirror(service.Customers.Concat(left).Select(CustomerRecord.Of));

            service.Open(CharacterOf(Oval));
            for (int i = 0; i < 3; i++)
            {
                service.Tick(tuning.ArrivalSeconds, true, 3);
            }

            Assert.That(service.Customers.Count, Is.GreaterThan(1));
            service.SellTicket();
            service.HandOut(2);
            Follow();
            Follow();
            Assert.That(arrived.Count, Is.EqualTo(service.Customers.Count), "Nobody arrives twice.");
            Assert.That(copy.Customers.Select(CustomerRecord.Of), Is.EqualTo(service.Customers.Select(CustomerRecord.Of)));
            Customer rider = copy.Customers[0];
            Assert.That((rider.State, rider.Kart), Is.EqualTo((CustomerState.Seated, 2)));

            service.StartSession();
            service.EndSession();
            Follow();
            Assert.That(rider.State, Is.EqualTo(CustomerState.Leaving), "The same object, so a figure can hold on to it.");
            Assert.That(rider.Verdict, Is.EqualTo(left[0].Verdict));
            Assert.That(copy.Customers, Has.None.EqualTo(rider));

            var late = new CustomerService(tuning, new Books(0), 3);
            late.Arrived += arrived.Add;
            arrived.Clear();
            late.Mirror(service.Customers.Concat(left).Select(CustomerRecord.Of));
            Assert.That(arrived.Select(customer => customer.Id), Is.EqualTo(service.Customers.Select(customer => customer.Id)), "Whoever is leaving already is not shown again.");
        }

        [Test]
        public void CustomersOfAKind_TakeTurnsWithTheirLooks()
        {
            var arrived = new List<Customer>();
            service.Arrived += arrived.Add;
            service.Open(CharacterOf(Oval));
            for (int i = 0; i < 12; i++)
            {
                service.Tick(tuning.ArrivalSeconds, true, 3);
                service.SellTicket();
            }

            Assert.That(arrived.Select(customer => customer.Id), Is.Unique);
            foreach (IGrouping<CustomerType, Customer> kind in arrived.GroupBy(customer => customer.Type))
            {
                Assert.That(kind.Select(customer => customer.Look), Is.EqualTo(Enumerable.Range(0, kind.Count())));
            }
        }

        [Test]
        public void DaySummary_ComesBackFromItsNumbers()
        {
            books.SellTicket(20);
            books.TrySpend(Expense.Fuel, 4);
            books.TrySpend(Expense.Karts, 100);
            DaySummary day = books.CloseDay();
            DaySummary copy = DaySummary.FromNumbers(day.ToNumbers());
            Assert.That(copy.ToNumbers(), Is.EqualTo(day.ToNumbers()));
            Assert.That((copy.TicketsSold, copy.Net, copy.Spent(Expense.Karts)), Is.EqualTo((1, -84, 100)));
        }
    }
}
