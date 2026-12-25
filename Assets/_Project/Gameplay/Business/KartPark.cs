using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>Shows the karts the lot owns, without those that are out on the lot.</summary>
    public sealed class KartPark : MonoBehaviour
    {
        [SerializeField] LotBusiness business;
        [Tooltip("In order of their numbers, starting at 0.")]
        [SerializeField] ParkedKart[] karts;

        public ParkedKart this[int number] => karts[number];

        void Start()
        {
            Debug.Assert(karts.Length >= business.Tuning.MaxKarts, "More karts can be bought than there are places for.", this);
            Refresh();
        }

        void LateUpdate() => Refresh();

        void Refresh()
        {
            foreach (ParkedKart kart in karts)
            {
                kart.gameObject.SetActive(kart.Number < business.Karts && !business.IsOut(kart.Number) && !business.Workshop.IsAway(kart.Number));
            }
        }
    }
}
