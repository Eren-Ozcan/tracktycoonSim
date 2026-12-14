using System;
using System.Collections.Generic;

namespace TrackTycoon.Core.Track
{
    /// <summary>Values are stored in scenes and prefabs: never renumber, only add.</summary>
    public enum TrackPieceType
    {
        Straight = 0,
        LongStraight = 1,
        CornerLeft = 2,
        CornerRight = 3,
        WideCorner = 4,
        StartLine = 5,
    }

    /// <summary>
    /// An end of a piece: the road leaves <see cref="Cell"/> through the middle of its <see cref="Side"/>.
    /// </summary>
    public readonly struct TrackPort : IEquatable<TrackPort>
    {
        public readonly GridCell Cell;
        public readonly Heading Side;

        public TrackPort(GridCell cell, Heading side)
        {
            Cell = cell;
            Side = side;
        }

        /// <summary>The port a neighbouring piece must have to join this one.</summary>
        public TrackPort Counterpart => new TrackPort(Cell + Side.Step(), Side.Opposite());

        /// <summary>Middle of the cell side, in metres.</summary>
        public TrackPoint Position
        {
            get
            {
                GridCell step = Side.Step();
                return TrackPoint.CentreOf(Cell) + new TrackPoint(step.X, step.Z) * (TrackGrid.CellSize * 0.5f);
            }
        }

        public bool Equals(TrackPort other) => Cell == other.Cell && Side == other.Side;
        public override bool Equals(object obj) => obj is TrackPort other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Cell, Side);
        public override string ToString() => $"{Cell} {Side}";
    }

    /// <summary>
    /// The fixed geometry of a piece type before placement: the entry is on the south side of cell (0, 0)
    /// and the road starts out heading north. The centre line runs from entry to exit.
    /// </summary>
    public sealed class TrackPieceShape
    {
        static readonly Dictionary<TrackPieceType, TrackPieceShape> Shapes = new Dictionary<TrackPieceType, TrackPieceShape>
        {
            { TrackPieceType.Straight, Line(1) },
            { TrackPieceType.LongStraight, Line(2) },
            { TrackPieceType.StartLine, Line(1) },
            { TrackPieceType.CornerLeft, Corner(2, false, Cells(0, 0, 0, 1, -1, 0, -1, 1)) },
            { TrackPieceType.CornerRight, Corner(2, true, Cells(0, 0, 0, 1, 1, 0, 1, 1)) },
            // The road never touches the innermost cell (2, 0), so it stays free for other pieces.
            { TrackPieceType.WideCorner, Corner(3, true, Cells(0, 0, 0, 1, 0, 2, 1, 0, 1, 1, 1, 2, 2, 1, 2, 2)) },
        };

        readonly float radius;
        readonly int turnSign;

        TrackPieceShape(IReadOnlyList<GridCell> footprint, TrackPort exit, float length, float radius, int turnSign)
        {
            Footprint = footprint;
            Entry = new TrackPort(new GridCell(0, 0), Heading.South);
            Exit = exit;
            Length = length;
            this.radius = radius;
            this.turnSign = turnSign;
        }

        /// <summary>Every cell the road touches.</summary>
        public IReadOnlyList<GridCell> Footprint { get; }
        public TrackPort Entry { get; }
        public TrackPort Exit { get; }

        /// <summary>Length of the centre line, in metres.</summary>
        public float Length { get; }

        /// <summary>Radius of the centre line in metres; 0 for a straight piece.</summary>
        public float Radius => radius;

        public bool IsCorner => turnSign != 0;

        /// <summary>1 / radius going from entry to exit: positive turns right, negative left, 0 is straight.</summary>
        public float Curvature => IsCorner ? turnSign / radius : 0f;

        public static TrackPieceShape Of(TrackPieceType type)
        {
            return Shapes.TryGetValue(type, out TrackPieceShape shape)
                ? shape
                : throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown track piece type.");
        }

        /// <summary>Centre line position; t runs from 0 at the entry to 1 at the exit.</summary>
        public TrackPoint PointAt(float t)
        {
            TrackPoint start = Entry.Position;
            if (!IsCorner)
            {
                return new TrackPoint(start.X, start.Z + Length * t);
            }

            float angle = t * MathF.PI * 0.5f;
            return new TrackPoint(
                start.X + turnSign * radius * (1f - MathF.Cos(angle)),
                start.Z + radius * MathF.Sin(angle));
        }

        /// <summary>Unit direction of travel at t, going from entry to exit.</summary>
        public TrackPoint DirectionAt(float t)
        {
            if (!IsCorner)
            {
                return new TrackPoint(0f, 1f);
            }

            float angle = t * MathF.PI * 0.5f;
            return new TrackPoint(turnSign * MathF.Sin(angle), MathF.Cos(angle));
        }

        static TrackPieceShape Line(int cells)
        {
            var footprint = new GridCell[cells];
            for (int i = 0; i < cells; i++)
            {
                footprint[i] = new GridCell(0, i);
            }

            var exit = new TrackPort(new GridCell(0, cells - 1), Heading.North);
            return new TrackPieceShape(footprint, exit, cells * TrackGrid.CellSize, 0f, 0);
        }

        static TrackPieceShape Corner(int sizeInCells, bool turnsRight, GridCell[] footprint)
        {
            int sign = turnsRight ? 1 : -1;
            float cornerRadius = (sizeInCells - 0.5f) * TrackGrid.CellSize;
            var exitCell = new GridCell(sign * (sizeInCells - 1), sizeInCells - 1);
            var exit = new TrackPort(exitCell, turnsRight ? Heading.East : Heading.West);
            return new TrackPieceShape(footprint, exit, cornerRadius * MathF.PI * 0.5f, cornerRadius, sign);
        }

        static GridCell[] Cells(params int[] coordinates)
        {
            var cells = new GridCell[coordinates.Length / 2];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new GridCell(coordinates[i * 2], coordinates[i * 2 + 1]);
            }

            return cells;
        }
    }
}
