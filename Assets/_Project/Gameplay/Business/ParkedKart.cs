using TrackTycoon.Gameplay.Karts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>A rental kart waiting beside the track. Using it gives it to the next customer with a ticket.</summary>
    [RequireComponent(typeof(Kart))]
    public sealed class ParkedKart : Usable
    {
        [SerializeField] LotBusiness business;
        [SerializeField] int number;
        [Tooltip("Shown while a customer sits in it.")]
        [SerializeField] GameObject driver;

        public LotBusiness Business => business;
        public int Number => number;

        void Awake() => GetComponent<Kart>().SetPaint(KartFleet.ColorOf(number));

        // Switched off while it is out on the track, so it always comes back empty.
        void OnEnable() => ShowDriver(false);

        public void ShowDriver(bool sitsInIt) => driver.SetActive(sitsInIt);

        public override void Use(int player) => business.RequestKart(number);
    }
}
