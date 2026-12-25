using TrackTycoon.Core.Building;
using TrackTycoon.Gameplay.Day;
using UnityEngine;

namespace TrackTycoon.Gameplay.Workshop
{
    /// <summary>The barrier on the order board. It comes with the same truck as the pieces.</summary>
    public sealed class BarrierOrder : Usable
    {
        [SerializeField] DayManager day;

        public DayManager Day => day;

        public override BuildRefusal Use(int player) => day.RequestBarrier();
    }
}
