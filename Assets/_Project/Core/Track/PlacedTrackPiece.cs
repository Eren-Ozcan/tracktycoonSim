using System.Collections.Generic;

namespace TrackTycoon.Core.Track
{
    /// <summary>A piece type at a grid cell, turned clockwise in quarter turns.</summary>
    public readonly struct PlacedTrackPiece
    {
        public readonly TrackPieceType Type;
        public readonly GridCell Cell;
        public readonly int Turns;

        public PlacedTrackPiece(TrackPieceType type, GridCell cell, int quarterTurns)
        {
            Type = type;
            Cell = cell;
            Turns = QuarterTurns.Normalize(quarterTurns);
        }

        public TrackPieceShape Shape => TrackPieceShape.Of(Type);
        public TrackPort Entry => ToGrid(Shape.Entry);
        public TrackPort Exit => ToGrid(Shape.Exit);

        public IEnumerable<GridCell> OccupiedCells()
        {
            foreach (GridCell local in Shape.Footprint)
            {
                yield return Cell + local.Rotated(Turns);
            }
        }

        /// <summary>Centre line position on the grid plane; t runs from entry (0) to exit (1).</summary>
        public TrackPoint PointAt(float t)
        {
            return TrackPoint.CentreOf(Cell) + Shape.PointAt(t).Rotated(Turns);
        }

        /// <summary>Unit direction of travel at t, going from entry to exit.</summary>
        public TrackPoint DirectionAt(float t)
        {
            return Shape.DirectionAt(t).Rotated(Turns);
        }

        /// <summary>
        /// Places a new piece so that it joins an open port. Pieces have no fixed direction, so either end
        /// may be used: joining a corner by its exit makes it turn the other way.
        /// </summary>
        public static PlacedTrackPiece JoinedTo(TrackPort openPort, TrackPieceType type, bool byExit = false)
        {
            TrackPieceShape shape = TrackPieceShape.Of(type);
            TrackPort joining = byExit ? shape.Exit : shape.Entry;
            TrackPort target = openPort.Counterpart;
            int turns = QuarterTurns.Normalize((int)target.Side - (int)joining.Side);
            return new PlacedTrackPiece(type, target.Cell - joining.Cell.Rotated(turns), turns);
        }

        TrackPort ToGrid(TrackPort local)
        {
            return new TrackPort(Cell + local.Cell.Rotated(Turns), local.Side.Turn(Turns));
        }
    }
}
