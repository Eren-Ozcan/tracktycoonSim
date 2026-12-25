using TrackTycoon.Core.Track;

namespace TrackTycoon.Core.Building
{
    public enum PiecePlace
    {
        Loose,
        Carried,
        Fitted,
    }

    /// <summary>Where one piece is, as far as the rules care.</summary>
    public readonly struct PieceRecord
    {
        public readonly TrackPieceType Type;
        public readonly PiecePlace Place;
        /// <summary>The player who carries it; only meaningful while it is carried.</summary>
        public readonly int Carrier;
        /// <summary>Only meaningful while it is fitted.</summary>
        public readonly PlacedTrackPiece Fitted;

        public PieceRecord(TrackPieceType type, PiecePlace place, int carrier, PlacedTrackPiece fitted)
        {
            Type = type;
            Place = place;
            Carrier = carrier;
            Fitted = fitted;
        }
    }
}
