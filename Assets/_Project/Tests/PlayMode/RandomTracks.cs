using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Tests
{
    /// <summary>Makes random closed laps, the way a player could build them. The same seed gives the same lap.</summary>
    public static class RandomTracks
    {
        const int MaxSteps = 4000;
        const int Extent = 8;

        static readonly TrackPieceType[] Types = { TrackPieceType.Straight, TrackPieceType.LongStraight, TrackPieceType.CornerLeft, TrackPieceType.CornerRight, TrackPieceType.WideCorner };

        /// <summary>Tries seeds from <paramref name="seed"/> upwards until one gives a closed lap.</summary>
        public static List<PlacedTrackPiece> Create(ref int seed)
        {
            while (true)
            {
                List<PlacedTrackPiece> pieces = TryCreate(new Random(seed++));
                if (pieces != null)
                {
                    return pieces;
                }
            }
        }

        static List<PlacedTrackPiece> TryCreate(Random random)
        {
            int minPieces = random.Next(6, 20);
            var start = new PlacedTrackPiece(TrackPieceType.StartLine, new GridCell(0, 0), 0);
            var pieces = new List<PlacedTrackPiece> { start };
            var used = new HashSet<GridCell>(start.OccupiedCells());
            int steps = 0;

            bool Extend(TrackPort open)
            {
                if (++steps > MaxSteps || pieces.Count > minPieces + 8)
                {
                    return false;
                }

                if (open.Equals(start.Entry.Counterpart))
                {
                    return pieces.Count >= minPieces;
                }

                var options = new List<(PlacedTrackPiece Piece, TrackPort Next)>();
                foreach (TrackPieceType type in Types)
                {
                    foreach (bool byExit in type == TrackPieceType.WideCorner ? new[] { false, true } : new[] { false })
                    {
                        PlacedTrackPiece piece = PlacedTrackPiece.JoinedTo(open, type, byExit);
                        options.Add((piece, byExit ? piece.Entry : piece.Exit));
                    }
                }

                // Wander first, then head for home.
                bool goHome = pieces.Count >= minPieces;
                foreach ((PlacedTrackPiece piece, TrackPort next) in options.OrderBy(option => goHome ? Distance(option.Next, start.Entry) : 0f).ThenBy(_ => random.Next()).ToList())
                {
                    List<GridCell> cells = piece.OccupiedCells().ToList();
                    if (cells.Any(cell => used.Contains(cell) || Math.Abs(cell.X) > Extent || Math.Abs(cell.Z) > Extent))
                    {
                        continue;
                    }

                    pieces.Add(piece);
                    used.UnionWith(cells);
                    if (Extend(next))
                    {
                        return true;
                    }

                    pieces.RemoveAt(pieces.Count - 1);
                    used.ExceptWith(cells);
                }

                return false;
            }

            return Extend(start.Exit) ? pieces : null;
        }

        static float Distance(TrackPort a, TrackPort b) => a.Position.DistanceTo(b.Position);
    }
}
