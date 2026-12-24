using UnityEngine;

namespace TrackTycoon.Gameplay.Business
{
    /// <summary>Using it sells one ticket to the first customer in the queue.</summary>
    public sealed class TicketBooth : Usable
    {
        [SerializeField] LotBusiness business;

        public LotBusiness Business => business;

        public override void Use(int player) => business.RequestTicket();
    }
}
