using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Workshop;
using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>
    /// The one place where money, customers and the number of karts change. Players send requests; the
    /// DayManager tells it when the day opens, when a session starts and ends, and when the day is over.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-20)]
    [RequireComponent(typeof(KartFleet), typeof(LotWorkshop))]
    public sealed class LotBusiness : MonoBehaviour
    {
        [SerializeField] BusinessSettings settings;

        Books books;
        CustomerService service;
        KartFleet fleet;
        LotWorkshop workshop;

        public event Action<Customer> CustomerArrived;
        public event Action<Customer> CustomerLeft;

        /// <summary>True while a player who has just joined is told about customers who came earlier.</summary>
        public bool IsCatchingUp { get; private set; }

        public BusinessTuning Tuning => settings.Tuning;
        public LotWorkshop Workshop => workshop;
        public int Money => books.Money;
        /// <summary>Tickets of customers who have not driven yet: in the till, but not to be spent.</summary>
        public int HeldMoney => books.Held;
        public int Karts { get; private set; }
        /// <summary>Bought today; they come in the evening.</summary>
        public int KartsOrdered { get; private set; }
        /// <summary>What was spent and earned since the last day was over.</summary>
        internal DaySummary Today => books.Today;
        /// <summary>The numbers of the last finished day; null before the first one is over.</summary>
        public DaySummary LastDay { get; private set; }
        /// <summary>To look at; only this class changes customers.</summary>
        public IReadOnlyList<Customer> Customers => service.Customers;

        void Awake()
        {
            fleet = GetComponent<KartFleet>();
            workshop = GetComponent<LotWorkshop>();
            books = new Books(Tuning.StartMoney);
            service = new CustomerService(Tuning, books, Environment.TickCount);
            service.Arrived += customer => CustomerArrived?.Invoke(customer);
            service.Left += customer => CustomerLeft?.Invoke(customer);
            Karts = Tuning.StartKarts;
        }

        public IEnumerable<Customer> In(CustomerState state) => service.In(state);

        /// <summary>True while a customer drives this kart on the track.</summary>
        public bool IsOut(int kart) => service.In(CustomerState.Driving).Any(customer => customer.Kart == kart);

        public BuildRefusal CanSellTicket()
        {
            return service.In(CustomerState.Queueing).Any() ? BuildRefusal.None : BuildRefusal.NobodyWaits;
        }

        public BuildRefusal RequestTicket()
        {
            BuildRefusal refusal = CanSellTicket();
            if (refusal == BuildRefusal.None)
            {
                service.SellTicket();
            }

            return refusal;
        }

        public BuildRefusal CanHandOut(int kart)
        {
            if (service.Customers.Any(customer => customer.Kart == kart))
            {
                return BuildRefusal.KartInUse;
            }

            BuildRefusal condition = workshop.CanDrive(kart);
            if (condition != BuildRefusal.None)
            {
                return condition;
            }

            return service.In(CustomerState.HasTicket).Any() ? BuildRefusal.None : BuildRefusal.NobodyWaits;
        }

        public BuildRefusal RequestKart(int kart)
        {
            BuildRefusal refusal = kart < Karts ? CanHandOut(kart) : BuildRefusal.Outdated;
            if (refusal == BuildRefusal.None)
            {
                service.HandOut(kart);
            }

            return refusal;
        }

        public BuildRefusal CanBuyKart()
        {
            if (Karts + KartsOrdered >= Tuning.MaxKarts)
            {
                return BuildRefusal.EnoughKarts;
            }

            return CanPay(Tuning.KartPrice);
        }

        /// <summary>Pays for a kart that is there from the next evening on.</summary>
        public BuildRefusal RequestBuyKart()
        {
            BuildRefusal refusal = CanBuyKart();
            if (refusal == BuildRefusal.None && books.TrySpend(Expense.Karts, Tuning.KartPrice))
            {
                KartsOrdered++;
            }

            return refusal;
        }

        internal BuildRefusal CanPay(int amount) => amount <= books.Available ? BuildRefusal.None : BuildRefusal.NotEnoughMoney;

        /// <summary>For pieces and barriers, which are both part of the track.</summary>
        internal void PayForTrack(int price) => books.TrySpend(Expense.Pieces, price);

        /// <summary>The track has been prepared and does not change until the evening.</summary>
        internal void OpenDay()
        {
            float tightest = 1f / TrackPieceShape.Of(TrackPieceType.CornerRight).Radius;
            service.Open(TrackCharacter.Of(fleet.Line, fleet.Plan, tightest, Tuning.Track));
        }

        /// <summary>Returns whether riders sit in karts and may leave.</summary>
        internal RiderState Tick(float deltaTime, bool isOpen)
        {
            // The others need not wait for a kart that nobody can be put into.
            service.Tick(deltaTime, isOpen, Enumerable.Range(0, Karts).Count(kart => workshop.CanDrive(kart) == BuildRefusal.None));
            return service.Riders;
        }

        internal void StartSession()
        {
            List<int> karts = service.StartSession();
            workshop.SendOut(karts);
            fleet.SendOut(karts);
        }

        /// <summary>A kart broke down and has come to rest at the edge of the road.</summary>
        internal void Strand(int kart) => service.Strand(kart);

        internal void EndSession()
        {
            fleet.Close();
            workshop.ComeBack();
            service.EndSession();
        }

        internal void CloseGate() => service.Close();

        /// <summary>Takes over the host's money and customers. Only for a copy that follows the host.</summary>
        /// <param name="lastDay">Numbers of the last finished day; empty before the first one is over.</param>
        internal void Mirror(int money, int held, int karts, int kartsOrdered, IReadOnlyList<int> lastDay, IEnumerable<CustomerRecord> customers, bool isFirst)
        {
            books.Mirror(money, held);
            Karts = karts;
            KartsOrdered = kartsOrdered;
            LastDay = lastDay.Count > 0 ? DaySummary.FromNumbers(lastDay) : null;
            IsCatchingUp = isFirst;
            service.Mirror(customers);
            IsCatchingUp = false;
        }

        /// <summary>Goes on with the evening of a saved lot.</summary>
        internal void Restore(int money, DaySummary today, DaySummary lastDay, int karts, int kartsOrdered)
        {
            books.Restore(money, today);
            LastDay = lastDay;
            Karts = karts;
            KartsOrdered = kartsOrdered;
        }

        internal void FinishDay()
        {
            LastDay = books.CloseDay();
            Karts += KartsOrdered;
            KartsOrdered = 0;
        }
    }
}
