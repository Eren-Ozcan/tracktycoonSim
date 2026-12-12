using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Tests
{
    public class TrackPieceShapeTests
    {
        const float Tolerance = 0.001f;

        static readonly TrackPieceType[] AllTypes = (TrackPieceType[])Enum.GetValues(typeof(TrackPieceType));

        [TestCaseSource(nameof(AllTypes))]
        public void CentreLine_RunsFromEntryToExit(TrackPieceType type)
        {
            for (int turns = 0; turns < 4; turns++)
            {
                var piece = new PlacedTrackPiece(type, new GridCell(3, -2), turns);

                AssertSame(piece.PointAt(0f), piece.Entry.Position);
                AssertSame(piece.PointAt(1f), piece.Exit.Position);
                AssertSame(piece.DirectionAt(0f), Direction(piece.Entry.Side.Opposite()));
                AssertSame(piece.DirectionAt(1f), Direction(piece.Exit.Side));
            }
        }

        [TestCaseSource(nameof(AllTypes))]
        public void Length_MatchesSampledCentreLine(TrackPieceType type)
        {
            TrackPieceShape shape = TrackPieceShape.Of(type);
            float sampled = 0f;
            for (int i = 0; i < 200; i++)
            {
                sampled += shape.PointAt(i / 200f).DistanceTo(shape.PointAt((i + 1) / 200f));
            }

            Assert.That(sampled, Is.EqualTo(shape.Length).Within(0.01f));
        }

        [TestCaseSource(nameof(AllTypes))]
        public void Footprint_IsExactlyTheCellsTheRoadTouches(TrackPieceType type)
        {
            TrackPieceShape shape = TrackPieceShape.Of(type);
            var touched = new HashSet<GridCell>();
            const int along = 400;
            const int across = 40;
            for (int i = 0; i < along; i++)
            {
                // Sample inside the piece, not on its end edges, which lie on a cell border.
                float t = (i + 0.5f) / along;
                TrackPoint centre = shape.PointAt(t);
                TrackPoint right = shape.DirectionAt(t).Rotated(1);
                for (int j = 0; j <= across; j++)
                {
                    float offset = (j / (float)across - 0.5f) * TrackGrid.RoadWidth;
                    TrackPoint point = centre + right * offset;
                    touched.Add(new GridCell(
                        (int)MathF.Floor(point.X / TrackGrid.CellSize + 0.5f),
                        (int)MathF.Floor(point.Z / TrackGrid.CellSize + 0.5f)));
                }
            }

            Assert.That(touched, Is.EquivalentTo(shape.Footprint));
        }

        [Test]
        public void EveryPiece_JoinsEveryOther_WithoutGap()
        {
            foreach (TrackPieceType firstType in AllTypes)
            foreach (TrackPieceType secondType in AllTypes)
            for (int turns = 0; turns < 4; turns++)
            foreach (bool byExit in new[] { false, true })
            {
                var first = new PlacedTrackPiece(firstType, new GridCell(5, 7), turns);
                PlacedTrackPiece second = PlacedTrackPiece.JoinedTo(first.Exit, secondType, byExit);
                string pair = $"{firstType} -> {secondType}, turns {turns}, byExit {byExit}";

                TrackPort joined = byExit ? second.Exit : second.Entry;
                Assert.That(joined, Is.EqualTo(first.Exit.Counterpart), pair);

                (TrackPoint a, TrackPoint b) = RoadEdges(first, 1f);
                (TrackPoint c, TrackPoint d) = RoadEdges(second, byExit ? 1f : 0f);
                // Driven the other way, the second piece's left and right edges swap.
                AssertSame(a, byExit ? d : c, pair);
                AssertSame(b, byExit ? c : d, pair);

                Assert.That(first.OccupiedCells().Intersect(second.OccupiedCells()), Is.Empty, pair);
            }
        }

        [Test]
        public void LeftCorner_IsARightCornerDrivenBackwards()
        {
            var open = new TrackPort(new GridCell(0, 0), Heading.North);
            PlacedTrackPiece left = PlacedTrackPiece.JoinedTo(open, TrackPieceType.CornerLeft);
            PlacedTrackPiece right = PlacedTrackPiece.JoinedTo(open, TrackPieceType.CornerRight, byExit: true);

            Assert.That(right.Entry, Is.EqualTo(left.Exit));
            Assert.That(right.OccupiedCells(), Is.EquivalentTo(left.OccupiedCells()));
        }

        static (TrackPoint left, TrackPoint right) RoadEdges(PlacedTrackPiece piece, float t)
        {
            TrackPoint centre = piece.PointAt(t);
            TrackPoint right = piece.DirectionAt(t).Rotated(1) * (TrackGrid.RoadWidth * 0.5f);
            return (centre + right * -1f, centre + right);
        }

        static TrackPoint Direction(Heading heading)
        {
            GridCell step = heading.Step();
            return new TrackPoint(step.X, step.Z);
        }

        static void AssertSame(TrackPoint actual, TrackPoint expected, string message = "")
        {
            Assert.That(actual.DistanceTo(expected), Is.LessThan(Tolerance), $"{message} expected {expected}, was {actual}");
        }
    }
}
