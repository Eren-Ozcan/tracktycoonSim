using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Karts;
using UnityEngine;

namespace TrackTycoon.Visuals
{
    /// <summary>
    /// The driver on a kart of the track. Nobody sits in one that has broken down and waits for the rope; the customer
    /// has got out by then. Only looks: where a kart is, is read from the workshop.
    /// </summary>
    [RequireComponent(typeof(Kart))]
    public sealed class KartSeat : MonoBehaviour
    {
        [SerializeField] GameObject driver;

        Kart kart;
        DayManager day;

        public void SetUp(GameObject whoDrives) => driver = whoDrives;

        void Awake()
        {
            kart = GetComponent<Kart>();
            // Test tracks have karts, but neither a day nor a workshop.
            day = GetComponentInParent<DayManager>();
        }

        void LateUpdate()
        {
            int number = day != null ? day.Fleet.NumberOf(kart) : ToolRecord.NoKart;
            if (number == ToolRecord.NoKart)
            {
                return;
            }

            KartPlace place = day.Workshop[number].Place;
            bool sitsInIt = place != KartPlace.Stranded && place != KartPlace.Towed;
            if (driver.activeSelf != sitsInIt)
            {
                driver.SetActive(sitsInIt);
            }
        }
    }
}
