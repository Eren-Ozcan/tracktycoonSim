using TrackTycoon.Core.Building;
using TrackTycoon.Gameplay.Texts;
using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>The sign beside the parked karts; using it buys one more.</summary>
    public sealed class KartOffer : Usable
    {
        [SerializeField] LotBusiness business;
        [SerializeField] TextMesh sign;

        public LotBusiness Business => business;

        void Start()
        {
            GameText.Changed += Write;
            Write();
        }

        void OnDestroy() => GameText.Changed -= Write;

        void Write() => sign.text = GameText.Of("sign.kart-offer", business.Tuning.KartPrice);

        public override BuildRefusal Use(int player) => business.RequestBuyKart();
    }
}
