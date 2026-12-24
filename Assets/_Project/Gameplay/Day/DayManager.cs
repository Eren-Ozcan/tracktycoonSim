using System;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Karts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Day
{
    /// <summary>
    /// The one place where day turns into evening and back. Locks the road, sends the karts out session by
    /// session and calls the truck. Players only send requests.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BuildSite), typeof(KartFleet))]
    public sealed class DayManager : MonoBehaviour
    {
        [SerializeField] DaySettings settings;
        [SerializeField] DeliveryTruck truck;
        [SerializeField] RideableKart playerKart;

        DayCycle cycle;
        BuildSite site;
        KartFleet fleet;

        public event Action PhaseChanged;

        public int Day => cycle.Day;
        public DayPhase Phase => cycle.Phase;
        public float SecondsLeft => cycle.SecondsLeft;
        public int OrderedCount => cycle.OrderedCount;
        public int TruckCapacity => settings.Tuning.TruckCapacity;
        public BuildSite Site => site;

        void Awake()
        {
            cycle = new DayCycle(settings.Tuning);
            site = GetComponent<BuildSite>();
            fleet = GetComponent<KartFleet>();
        }

        void Update()
        {
            int laps = fleet.IsOpen ? fleet.Drivers.Min(driver => driver.Laps) : 0;
            DayPhase before = cycle.Phase;
            Apply(cycle.Tick(Time.deltaTime, laps));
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

            site.Lock();
            playerKart.ReturnToParking();
            fleet.PrepareTrack();
            cycle.Open();
            PhaseChanged?.Invoke();
            return BuildRefusal.None;
        }

        /// <summary>Lets nobody new onto the track; evening begins when the running session is over.</summary>
        public void RequestClose()
        {
            if (cycle.Phase == DayPhase.Open)
            {
                Apply(cycle.Close());
                PhaseChanged?.Invoke();
            }
        }

        public BuildRefusal RequestOrder(TrackPieceType type)
        {
            return cycle.Order(type) ? BuildRefusal.None : BuildRefusal.TruckFull;
        }

        void Apply(DayChange change)
        {
            switch (change)
            {
                case DayChange.SessionStarted:
                    fleet.SendOut();
                    break;
                case DayChange.SessionEnded:
                    fleet.Close();
                    break;
                case DayChange.EveningBegan:
                    fleet.Close();
                    site.Unlock();
                    truck.Deliver(cycle.TakeDelivery());
                    break;
            }
        }
    }
}
