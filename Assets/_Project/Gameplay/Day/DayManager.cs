using System;
using System.Collections.Generic;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Business;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Workshop;
using UnityEngine;

namespace TrackTycoon.Gameplay.Day
{
    /// <summary>
    /// The one place where day turns into evening and back. Locks the road, sends the karts out session by
    /// session and calls the truck. Players only send requests.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BuildSite), typeof(KartFleet), typeof(LotBusiness))]
    [RequireComponent(typeof(LotWorkshop))]
    public sealed class DayManager : MonoBehaviour
    {
        [SerializeField] DaySettings settings;
        [SerializeField] DeliveryTruck truck;
        [SerializeField] RideableKart playerKart;

        DayCycle cycle;
        BuildSite site;
        KartFleet fleet;
        LotBusiness business;
        LotWorkshop workshop;

        public event Action PhaseChanged;

        /// <summary>A day is about to open; nothing on the lot has changed yet.</summary>
        internal event Action Opening;

        public int Day => cycle.Day;
        public DayPhase Phase => cycle.Phase;
        public float SecondsLeft => cycle.SecondsLeft;
        /// <summary>True once a day has ever been opened on this lot.</summary>
        public bool HasOpened { get; private set; }
        public int OrderedCount => cycle.OrderedCount;
        public IReadOnlyList<TrackPieceType> Ordered => cycle.Ordered;
        public int BarriersOrdered => cycle.BarriersOrdered;
        public int TruckCapacity => settings.Tuning.TruckCapacity;
        public BuildSite Site => site;
        public LotBusiness Business => business;
        public KartFleet Fleet => fleet;
        public LotWorkshop Workshop => workshop;
        public DeliveryTruck Truck => truck;

        void Awake()
        {
            cycle = new DayCycle(settings.Tuning);
            site = GetComponent<BuildSite>();
            fleet = GetComponent<KartFleet>();
            business = GetComponent<LotBusiness>();
            workshop = GetComponent<LotWorkshop>();
            workshop.KartStranded += business.Strand;
        }

        void Update()
        {
            // Work in the garage goes on in the evening too.
            workshop.Tick(Time.deltaTime);
            if (cycle.Phase == DayPhase.Evening)
            {
                return;
            }

            RiderState riders = business.Tick(Time.deltaTime, cycle.Phase == DayPhase.Open);
            // A session is not over while a broken kart still rolls to the edge of the road.
            int laps = fleet.IsOpen && !fleet.SomeoneLimps ? fleet.LapsOfSlowest : 0;
            DayPhase before = cycle.Phase;
            Apply(cycle.Tick(Time.deltaTime, laps, riders));
            if (cycle.Phase != before)
            {
                PhaseChanged?.Invoke();
            }
        }

        public BuildRefusal CanOpen()
        {
            if (cycle.Phase != DayPhase.Evening)
            {
                return BuildRefusal.DayIsOpen;
            }

            if (playerKart.HasRider)
            {
                return BuildRefusal.KartInUse;
            }

            if (site.SomeoneCarries)
            {
                return BuildRefusal.HandsFull;
            }

            return site.Validate().IsValid ? BuildRefusal.None : BuildRefusal.TrackNotClosed;
        }

        /// <summary>Ends the evening and opens the next day.</summary>
        public BuildRefusal RequestOpen()
        {
            BuildRefusal refusal = CanOpen();
            if (refusal != BuildRefusal.None)
            {
                return refusal;
            }

            HasOpened = true;
            Opening?.Invoke();
            site.Lock();
            playerKart.ReturnToParking();
            fleet.PrepareTrack();
            business.OpenDay();
            cycle.Open();
            PhaseChanged?.Invoke();
            return BuildRefusal.None;
        }

        /// <summary>Lets nobody new onto the track; evening begins when the running session is over.</summary>
        public BuildRefusal RequestClose()
        {
            if (!cycle.Close())
            {
                return BuildRefusal.Outdated;
            }

            business.CloseGate();
            PhaseChanged?.Invoke();
            return BuildRefusal.None;
        }

        /// <summary>For the order screen, which sells the same things as the board and the sign on the lot.</summary>
        public BuildRefusal CanOrder(Goods goods)
        {
            switch (goods)
            {
                case Goods.Piece: return CanOrder();
                case Goods.Barrier: return CanOrderBarrier();
                default: return business.CanBuyKart();
            }
        }

        /// <param name="type">Only looked at for a piece.</param>
        public BuildRefusal RequestOrder(Goods goods, TrackPieceType type)
        {
            switch (goods)
            {
                case Goods.Piece when Enum.IsDefined(typeof(TrackPieceType), type): return RequestOrder(type);
                case Goods.Barrier: return RequestBarrier();
                case Goods.Kart: return business.RequestBuyKart();
                default: return BuildRefusal.Outdated;
            }
        }

        public BuildRefusal CanOrder() => CanOrder(business.Tuning.PiecePrice);

        public BuildRefusal CanOrderBarrier() => CanOrder(workshop.Tuning.BarrierPrice);

        BuildRefusal CanOrder(int price) => OrderedCount >= TruckCapacity ? BuildRefusal.TruckFull : business.CanPay(price);

        /// <summary>Pays for a piece that comes with the truck the next evening.</summary>
        public BuildRefusal RequestOrder(TrackPieceType type)
        {
            BuildRefusal refusal = CanOrder();
            if (refusal == BuildRefusal.None)
            {
                cycle.Order(type);
                business.PayForTrack(business.Tuning.PiecePrice);
            }

            return refusal;
        }

        /// <summary>Pays for a barrier that comes with the same truck.</summary>
        public BuildRefusal RequestBarrier()
        {
            BuildRefusal refusal = CanOrderBarrier();
            if (refusal == BuildRefusal.None)
            {
                cycle.OrderBarrier();
                business.PayForTrack(workshop.Tuning.BarrierPrice);
            }

            return refusal;
        }

        /// <summary>
        /// Takes over the host's clock. Only for a copy that follows the host, which has this component switched
        /// off so that its clock never runs. Comes after everything else, so listeners find the whole new state.
        /// </summary>
        internal void Mirror(int day, DayPhase phase, float secondsLeft, IEnumerable<TrackPieceType> orders, int barriers, bool hasOpened, bool isFirst)
        {
            HasOpened = hasOpened;
            bool isNews = isFirst || phase != cycle.Phase;
            cycle.Mirror(day, phase, secondsLeft, orders, barriers);
            if (isNews)
            {
                PhaseChanged?.Invoke();
            }
        }

        /// <summary>Goes on with the evening of a saved lot. Comes after everything else, so listeners find the whole state.</summary>
        internal void Restore(int day, bool hasOpened, IEnumerable<TrackPieceType> orders, int barriers)
        {
            HasOpened = hasOpened;
            cycle.Mirror(day, DayPhase.Evening, 0f, orders, barriers);
            PhaseChanged?.Invoke();
        }

        void Apply(DayChange change)
        {
            switch (change)
            {
                case DayChange.GateClosed:
                    business.CloseGate();
                    break;
                case DayChange.SessionStarted:
                    business.StartSession();
                    break;
                case DayChange.SessionEnded:
                    business.EndSession();
                    break;
                case DayChange.EveningBegan:
                    business.FinishDay();
                    site.Unlock();
                    truck.Deliver(cycle.TakeDelivery(out int barriers), barriers);
                    break;
            }
        }
    }
}
