using TrackTycoon.Core.Building;
using UnityEngine;

namespace TrackTycoon.Gameplay.Building
{
    /// <summary>Where the truck leaves barriers. Using it takes one, or puts back the one in the hands.</summary>
    public sealed class BarrierStack : Usable
    {
        [SerializeField] BuildSite site;

        public BuildSite Site => site;

        public override BuildRefusal Use(int player) => site.CarriesBarrier(player) ? site.RequestPutOnStack(player) : site.RequestTakeFromStack(player);
    }
}
