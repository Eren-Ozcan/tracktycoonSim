using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Karts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>
    /// The one place where money, customers and the number of karts change. Players send requests; the
    /// DayManager tells it when the day opens, when a session starts and ends, and when the day is over.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-20)]
    [RequireComponent(typeof(KartFleet))]
    public sealed class LotBusiness : MonoBehaviour
    {
        [SerializeField] BusinessSettings settings;

        Books books;
        CustomerService service;
        KartFleet fleet;

        public event Action<Customer> CustomerArrived;

        public BusinessTuning Tuning => settings.Tuning;
        public int Money => books.Money;
        /// <summary>Tickets of customers who have not driven yet: in the till, but not to be spent.</summary>
        public int HeldMoney => books.Held;
        public int Karts { get; private set; }
        /// <summary>Bought today; they come in the evening.</summary>
        public int KartsOrdered { get; private set; }
        /// <summary>The numbers of the last finished day; null before the first one is over.</summary>
        public DaySummary LastDay { get; private set; }
        /// <summary>To look at; only this class changes customers.</summary>
        public IReadOnlyList<Customer> Customers => service.Customers;

        void Awake()
        {
            fleet = GetComponent<KartFleet>();
            books = new Books(Tuning.StartMoney);
            service = new CustomerService(Tuning, books, Environment.TickCount);
            service.Arrived += customer => CustomerArrived?.Invoke(customer);
            Karts = Tuning.StartKarts;
        }

        public IEnumerable<Customer> In(CustomerState state) => service.In(state);

        /// <summary>True while a customer drives this kart on the track.</summary>
        public bool IsOut(int kart) => service.In(CustomerState.Driving).Any(customer => customer.Kart == kart);

        public BuildRefusal CanSellTicket()
        {
            return service.In(CustomerState.Queueing).Any() ? BuildRefusal.None : BuildRefusal.NobodyWaits;
        }

        public void RequestTicket() => service.SellTicket();

        public BuildRefusal CanHandOut(int kart)
        {
            if (service.Customers.Any(customer => customer.Kart == kart))
            {
                return BuildRefusal.KartInUse;
            }

            return service.In(CustomerState.HasTicket).Any() ? BuildRefusal.None : BuildRefusal.NobodyWaits;
        }

        public void RequestKart(int kart)
        {
            if (kart < Karts)
            {
                service.HandOut(kart);
            }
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
        public void RequestBuyKart()
        {
            if (CanBuyKart() == BuildRefusal.None && books.TrySpend(Expense.Karts, Tuning.KartPrice))
            {
                KartsOrdered++;
            }
        }

        internal BuildRefusal CanPay(int amount) => amount <= books.Available ? BuildRefusal.None : BuildRefusal.NotEnoughMoney;

        internal void PayPiece() => books.TrySpend(Expense.Pieces, Tuning.PiecePrice);

        /// <summary>The track has been prepared and does not change until the evening.</summary>
        internal void OpenDay()
        {
            float tightest = 1f / TrackPieceShape.Of(TrackPieceType.CornerRight).Radius;
            service.Open(TrackCharacter.Of(fleet.Line, fleet.Plan, tightest, Tuning.Track));
        }

        /// <summary>Returns whether riders sit in karts and may leave.</summary>
        internal RiderState Tick(float deltaTime, bool isOpen)
        {
            service.Tick(deltaTime, isOpen, Karts);
            return service.Riders;
        }

        internal void StartSession() => fleet.SendOut(service.StartSession());

        internal void EndSession()
        {
            fleet.Close();
            service.EndSession();
        }

        internal void CloseGate() => service.Close();

        internal void FinishDay()
        {
            LastDay = books.CloseDay();
            Karts += KartsOrdered;
            KartsOrdered = 0;
        }
    }
}
