using TrackTycoon.Core.Building;
using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>The sign beside the parked karts; using it buys one more.</summary>
    public sealed class KartOffer : Usable
    {
        [SerializeField] LotBusiness business;
        [SerializeField] TextMesh sign;

        public LotBusiness Business => business;

        // Texts move to localization in Step 8.
        void Start() => sign.text = $"YENİ KART\n{business.Tuning.KartPrice}";

        public override BuildRefusal Use(int player) => business.RequestBuyKart();
    }
}
