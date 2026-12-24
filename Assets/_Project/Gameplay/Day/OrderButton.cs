using TrackTycoon.Core.Track;
using UnityEngine;

namespace TrackTycoon.Gameplay.Day
{
    /// <summary>One piece type on the order board. Pieces are free until Step 5 brings money.</summary>
    public sealed class OrderButton : Usable
    {
        [SerializeField] DayManager day;
        [SerializeField] TrackPieceType type;

        public DayManager Day => day;
        public TrackPieceType Type => type;

        public override void Use(int player) => day.RequestOrder(type);
    }
}
