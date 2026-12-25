using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using UnityEngine;

namespace TrackTycoon.Gameplay.Day
{
    /// <summary>One piece type on the order board.</summary>
    public sealed class OrderButton : Usable
    {
        [SerializeField] DayManager day;
        [SerializeField] TrackPieceType type;

        public DayManager Day => day;
        public TrackPieceType Type => type;

        public override BuildRefusal Use(int player) => day.RequestOrder(type);
    }
}
