using System;
using System.Collections.Generic;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Core.Karts
{
    /// <summary>A place on the racing line: distance along the lap, and metres to the right of the line.</summary>
    public readonly struct LinePosition
    {
        public readonly float Distance;
        public readonly float Lateral;

        public LinePosition(float distance, float lateral)
        {
            Distance = distance;
            Lateral = lateral;
        }
    }

    /// <summary>
    /// The one closed path karts follow: the centre lines of a valid track joined in driving order.
    /// Distances are metres from the start of the start line piece and wrap around the lap.
    /// Built once when the day opens, because the track cannot change until it closes.
    /// </summary>
    public sealed class RacingLine
    {
        const float SearchStep = 0.5f;

        readonly struct Segment
        {
            public readonly PlacedTrackPiece Piece;
            public readonly bool Reversed;
            public readonly float Start;
            public readonly float Length;
            public readonly float Curvature;

            public Segment(PlacedTrackPiece piece, bool reversed, float start)
            {
                TrackPieceShape shape = piece.Shape;
                Piece = piece;
                Reversed = reversed;
                Start = start;
                Length = shape.Length;
                Curvature = reversed ? -shape.Curvature : shape.Curvature;
            }
        }

        readonly Segment[] segments;

        public RacingLine(IReadOnlyList<PlacedTrackPiece> pieces, TrackReport report)
        {
            if (!report.IsValid)
            {
                throw new ArgumentException("A racing line needs one closed lap.", nameof(report));
            }

            segments = new Segment[report.Lap.Count];
            float start = 0f;
            for (int i = 0; i < segments.Length; i++)
            {
                TrackLapStep step = report.Lap[i];
                segments[i] = new Segment(pieces[step.PieceIndex], step.Reversed, start);
                start += segments[i].Length;
            }

            Length = start;
        }

        /// <summary>Length of one lap.</summary>
        public float Length { get; }

        /// <summary>Maps any distance into 0..Length.</summary>
        public float Wrap(float distance)
        {
            float wrapped = distance % Length;
            if (wrapped < 0f)
            {
                wrapped += Length;
            }

            // Adding Length to a tiny negative number can round up to Length itself.
            return wrapped >= Length ? 0f : wrapped;
        }

        /// <summary>How far ahead one distance is of another, from 0 up to a full lap.</summary>
        public float Ahead(float from, float to) => Wrap(to - from);

        /// <summary>The shortest signed way from one distance to another; positive is forwards.</summary>
        public float Delta(float from, float to)
        {
            float ahead = Ahead(from, to);
            return ahead > Length * 0.5f ? ahead - Length : ahead;
        }

        public TrackPoint PointAt(float distance, float lateral = 0f)
        {
            Segment segment = SegmentAt(ref distance);
            float t = PieceParameter(segment, distance);
            TrackPoint point = segment.Piece.PointAt(t);
            return lateral == 0f ? point : point + Direction(segment, t).Rotated(1) * lateral;
        }

        /// <summary>Unit driving direction.</summary>
        public TrackPoint DirectionAt(float distance)
        {
            Segment segment = SegmentAt(ref distance);
            return Direction(segment, PieceParameter(segment, distance));
        }

        /// <summary>Which corner of the lap this is, or -1 on a straight. Every corner piece counts as one.</summary>
        public int CornerAt(float distance)
        {
            int index = IndexAt(Wrap(distance));
            return segments[index].Curvature != 0f ? index : -1;
        }

        /// <summary>The piece of road at this distance.</summary>
        public PlacedTrackPiece PieceAt(float distance) => SegmentAt(ref distance).Piece;

        /// <summary>1 / radius: positive turns right, negative left, 0 is straight.</summary>
        public float CurvatureAt(float distance) => SegmentAt(ref distance).Curvature;

        /// <summary>Straight road left before the next corner; 0 inside a corner.</summary>
        public float StraightAhead(float distance)
        {
            distance = Wrap(distance);
            int index = IndexAt(distance);
            float straight = 0f;
            float from = distance - segments[index].Start;
            for (int i = 0; i < segments.Length; i++)
            {
                Segment segment = segments[(index + i) % segments.Length];
                if (segment.Curvature != 0f)
                {
                    return straight;
                }

                straight += segment.Length - from;
                from = 0f;
            }

            return straight;
        }

        /// <summary>
        /// The nearest place on the line, looking only within <paramref name="window"/> metres of the last
        /// known distance. Without that limit a kart could jump to a neighbouring stretch of road.
        /// </summary>
        public LinePosition Locate(TrackPoint point, float lastDistance, float window = 6f)
        {
            float best = lastDistance;
            float bestGap = float.MaxValue;
            for (float offset = -window; offset <= window; offset += SearchStep)
            {
                float gap = PointAt(lastDistance + offset).DistanceTo(point);
                if (gap < bestGap)
                {
                    bestGap = gap;
                    best = lastDistance + offset;
                }
            }

            float step = SearchStep * 0.5f;
            for (int i = 0; i < 6; i++, step *= 0.5f)
            {
                float before = PointAt(best - step).DistanceTo(point);
                float after = PointAt(best + step).DistanceTo(point);
                if (before < bestGap && before <= after)
                {
                    bestGap = before;
                    best -= step;
                }
                else if (after < bestGap)
                {
                    bestGap = after;
                    best += step;
                }
            }

            TrackPoint centre = PointAt(best);
            TrackPoint right = DirectionAt(best).Rotated(1);
            float lateral = (point.X - centre.X) * right.X + (point.Z - centre.Z) * right.Z;
            return new LinePosition(Wrap(best), lateral);
        }

        Segment SegmentAt(ref float distance)
        {
            distance = Wrap(distance);
            return segments[IndexAt(distance)];
        }

        int IndexAt(float wrappedDistance)
        {
            int low = 0;
            int high = segments.Length - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (segments[middle].Start <= wrappedDistance)
                {
                    low = middle;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return low;
        }

        static float PieceParameter(Segment segment, float distance)
        {
            float t = Math.Clamp((distance - segment.Start) / segment.Length, 0f, 1f);
            return segment.Reversed ? 1f - t : t;
        }

        static TrackPoint Direction(Segment segment, float t)
        {
            TrackPoint direction = segment.Piece.DirectionAt(t);
            return segment.Reversed ? direction * -1f : direction;
        }
    }

    /// <summary>The planned speed at every point of the lap: slow enough for each corner, braking in time for it.</summary>
    public sealed class SpeedPlan
    {
        const float SampleSpacing = 0.25f;

        readonly RacingLine line;
        readonly float[] speeds;

        public SpeedPlan(RacingLine line, KartSpecs specs, DriverTuning tuning)
        {
            this.line = line;
            speeds = new float[Math.Max(1, (int)MathF.Ceiling(line.Length / SampleSpacing))];
            float spacing = line.Length / speeds.Length;
            for (int i = 0; i < speeds.Length; i++)
            {
                float curvature = MathF.Abs(line.CurvatureAt(i * spacing));
                speeds[i] = curvature > 0f
                    ? MathF.Min(specs.TopSpeed, MathF.Sqrt(tuning.CorneringAcceleration / curvature))
                    : specs.TopSpeed;
            }

            // Backwards from each corner, twice around so that braking also reaches across the start line.
            for (int i = speeds.Length * 2 - 1; i >= 0; i--)
            {
                float next = speeds[(i + 1) % speeds.Length];
                float reachable = MathF.Sqrt(next * next + 2f * tuning.PlannedBraking * spacing);
                speeds[i % speeds.Length] = MathF.Min(speeds[i % speeds.Length], reachable);
            }
        }

        public float SpeedAt(float distance)
        {
            float position = line.Wrap(distance) / line.Length * speeds.Length;
            int index = Math.Min((int)position, speeds.Length - 1);
            float next = speeds[(index + 1) % speeds.Length];
            return speeds[index] + (next - speeds[index]) * (position - index);
        }
    }
}
