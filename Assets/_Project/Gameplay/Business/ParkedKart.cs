using TrackTycoon.Core.Building;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Karts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>
    /// A rental kart in the garage. Using it fills or repairs it when the tool in the hands has something to do
    /// on it, and gives it to the next customer with a ticket otherwise.
    /// </summary>
    [RequireComponent(typeof(Kart))]
    public sealed class ParkedKart : Usable
    {
        [SerializeField] LotBusiness business;
        [SerializeField] int number;
        [Tooltip("Shown while a customer sits in it.")]
        [SerializeField] GameObject driver;

        bool isTaken;

        public LotBusiness Business => business;
        public int Number => number;

        /// <summary>Changes when a tool has done its work, so that a late click for more fuel does not send the kart off.</summary>
        public override int Look
        {
            get
            {
                KartRecord kart = business.Workshop[number];
                return (kart.Fuel < 1f ? 1 : 0) + (kart.Damage > 0f ? 2 : 0);
            }
        }

        /// <summary>True when a click of this player is meant for the kart itself and not for a customer.</summary>
        public bool IsForWorkOf(int player)
        {
            BuildRefusal work = business.Workshop.CanWork(player, number);
            return work == BuildRefusal.None || work == BuildRefusal.AlreadyWorking;
        }

        void Awake()
        {
            GetComponent<Kart>().SetPaint(KartFleet.ColorOf(number));
            ShowDriver(isTaken);
        }

        // Switched off while it is out on the track, so it always comes back empty.
        void OnDisable() => ShowDriver(false);

        public void ShowDriver(bool sitsInIt)
        {
            isTaken = sitsInIt;
            driver.SetActive(sitsInIt);
        }

        public override BuildRefusal Use(int player) => IsForWorkOf(player)
            ? business.Workshop.RequestWork(player, number)
            : business.RequestKart(number);
    }
}
