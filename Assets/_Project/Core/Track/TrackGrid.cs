using System;

namespace TrackTycoon.Core.Track
{
    /// <summary>Physical dimensions of the track grid, in metres (decision D-004).</summary>
    public static class TrackGrid
    {
        public const float CellSize = 4f;
        public const float RoadWidth = 3.6f;
    }

    /// <summary>Direction on the grid. North is +Z, East is +X; values increase clockwise.</summary>
    public enum Heading
    {
        North = 0,
        East = 1,
        South = 2,
        West = 3,
    }

    public static class HeadingExtensions
    {
        /// <summary>Turns clockwise by the given number of quarter turns (negative turns left).</summary>
        public static Heading Turn(this Heading heading, int quarterTurns)
        {
            return (Heading)QuarterTurns.Normalize((int)heading + quarterTurns);
        }

        public static Heading Opposite(this Heading heading)
        {
            return heading.Turn(2);
        }

        /// <summary>The neighbouring cell offset in this direction.</summary>
        public static GridCell Step(this Heading heading)
        {
            switch (heading)
            {
                case Heading.North: return new GridCell(0, 1);
                case Heading.East: return new GridCell(1, 0);
                case Heading.South: return new GridCell(0, -1);
                default: return new GridCell(-1, 0);
            }
        }
    }

    public static class QuarterTurns
    {
        /// <summary>Maps any number of quarter turns to 0..3.</summary>
        public static int Normalize(int quarterTurns)
        {
            return ((quarterTurns % 4) + 4) % 4;
        }
    }

    /// <summary>A grid cell. The cell's centre is at (X, Z) * <see cref="TrackGrid.CellSize"/>.</summary>
    public readonly struct GridCell : IEquatable<GridCell>
    {
        public readonly int X;
        public readonly int Z;

        public GridCell(int x, int z)
        {
            X = x;
            Z = z;
        }

        /// <summary>Rotates clockwise around the origin cell.</summary>
        public GridCell Rotated(int quarterTurns)
        {
            switch (QuarterTurns.Normalize(quarterTurns))
            {
                case 1: return new GridCell(Z, -X);
                case 2: return new GridCell(-X, -Z);
                case 3: return new GridCell(-Z, X);
                default: return this;
            }
        }

        public static GridCell operator +(GridCell a, GridCell b) => new GridCell(a.X + b.X, a.Z + b.Z);
        public static GridCell operator -(GridCell a, GridCell b) => new GridCell(a.X - b.X, a.Z - b.Z);
        public static bool operator ==(GridCell a, GridCell b) => a.Equals(b);
        public static bool operator !=(GridCell a, GridCell b) => !a.Equals(b);

        public bool Equals(GridCell other) => X == other.X && Z == other.Z;
        public override bool Equals(object obj) => obj is GridCell other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Z);
        public override string ToString() => $"({X}, {Z})";
    }

    /// <summary>A position or direction on the ground plane, in metres.</summary>
    public readonly struct TrackPoint
    {
        public readonly float X;
        public readonly float Z;

        public TrackPoint(float x, float z)
        {
            X = x;
            Z = z;
        }

        /// <summary>Rotates clockwise around the origin. Exact, because it only swaps and negates.</summary>
        public TrackPoint Rotated(int quarterTurns)
        {
            switch (QuarterTurns.Normalize(quarterTurns))
            {
                case 1: return new TrackPoint(Z, -X);
                case 2: return new TrackPoint(-X, -Z);
                case 3: return new TrackPoint(-Z, X);
                default: return this;
            }
        }

        public static TrackPoint CentreOf(GridCell cell)
        {
            return new TrackPoint(cell.X * TrackGrid.CellSize, cell.Z * TrackGrid.CellSize);
        }

        public float DistanceTo(TrackPoint other)
        {
            float dx = X - other.X;
            float dz = Z - other.Z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        public static TrackPoint operator +(TrackPoint a, TrackPoint b) => new TrackPoint(a.X + b.X, a.Z + b.Z);
        public static TrackPoint operator *(TrackPoint a, float scale) => new TrackPoint(a.X * scale, a.Z * scale);
        public override string ToString() => $"({X:0.###}, {Z:0.###})";
    }
}
