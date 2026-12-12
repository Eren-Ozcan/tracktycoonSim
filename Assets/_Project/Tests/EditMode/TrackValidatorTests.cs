using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TrackTycoon.Core.Track;
using static TrackTycoon.Core.Track.TrackPieceType;

namespace TrackTycoon.Tests
{
    public class TrackValidatorTests
    {
        static readonly TrackPieceType[] SmallLoop =
        {
            StartLine, CornerRight, CornerRight, Straight, CornerRight, CornerRight,
        };

        // Uses every piece type once or more, including a left turn.
        static readonly TrackPieceType[] MixedLoop =
        {
            StartLine, LongStraight, WideCorner, LongStraight, CornerRight, Straight, CornerLeft,
            CornerRight, CornerRight, LongStraight, LongStraight, LongStraight, CornerRight,
        };

        [Test]
        public void ClosedLap_IsValid()
        {
            AssertValid(Chain(SmallLoop));
            AssertValid(Chain(MixedLoop));
        }

        [Test]
        public void ClosedLap_IsValid_WhereverItIsPlacedAndTurned()
        {
            for (int turns = 0; turns < 4; turns++)
            {
                AssertValid(Chain(MixedLoop, new GridCell(-11, 6), turns));
            }
        }

        [Test]
        public void ClosedLap_IsValid_WhateverThePieceOrder()
        {
            List<PlacedTrackPiece> pieces = Chain(MixedLoop);
            pieces.Reverse();
            AssertValid(pieces);
        }

        [Test]
        public void Lap_FollowsTheStartLineDirection_ThroughReversedPieces()
        {
            // A left-hand lap built from right corners: every corner is driven from exit to entry.
            var pieces = new List<PlacedTrackPiece> { new PlacedTrackPiece(StartLine, new GridCell(0, 0), 0) };
            TrackPort open = pieces[0].Exit;
            foreach (TrackPieceType type in SmallLoop.Skip(1))
            {
                PlacedTrackPiece piece = PlacedTrackPiece.JoinedTo(open, type, byExit: type == CornerRight);
                pieces.Add(piece);
                open = type == CornerRight ? piece.Entry : piece.Exit;
            }

            TrackReport report = AssertValid(pieces);

            Assert.That(report.Lap.Select(step => step.PieceIndex), Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5 }));
            Assert.That(report.Lap.Select(step => step.Reversed), Is.EqualTo(new[] { false, true, true, false, true, true }));
        }

        [Test]
        public void MissingPiece_ReportsBothOpenEnds()
        {
            List<PlacedTrackPiece> pieces = Chain(SmallLoop);
            PlacedTrackPiece removed = pieces[3];
            pieces.RemoveAt(3);

            TrackReport report = TrackValidator.Validate(pieces);

            Assert.That(report.IsValid, Is.False);
            Assert.That(report.Lap, Is.Empty);
            Assert.That(report.Issues.Select(issue => issue.Kind), Is.All.EqualTo(TrackIssueKind.OpenEnd));
            Assert.That(
                report.Issues.Select(issue => issue.Port),
                Is.EquivalentTo(new[] { removed.Entry.Counterpart, removed.Exit.Counterpart }));
        }

        [Test]
        public void PiecesSideBySide_AreNotJoined()
        {
            var pieces = new[]
            {
                new PlacedTrackPiece(StartLine, new GridCell(0, 0), 0),
                new PlacedTrackPiece(Straight, new GridCell(1, 0), 0),
            };

            TrackReport report = TrackValidator.Validate(pieces);

            Assert.That(report.Issues.Count(issue => issue.Kind == TrackIssueKind.OpenEnd), Is.EqualTo(4));
        }

        [Test]
        public void PieceOnTopOfTheLap_IsAnOverlap()
        {
            List<PlacedTrackPiece> pieces = Chain(SmallLoop);
            pieces.Add(pieces[3]);

            TrackReport report = TrackValidator.Validate(pieces);

            Assert.That(report.IsValid, Is.False);
            TrackIssue overlap = report.Issues.Single(issue => issue.Kind == TrackIssueKind.Overlap);
            Assert.That((overlap.PieceIndex, overlap.OtherPieceIndex), Is.EqualTo((3, 6)));
            Assert.That(overlap.Cell, Is.EqualTo(pieces[3].Cell));
        }

        [Test]
        public void TrackCrossingItself_IsAnOverlap()
        {
            // Four right corners after a straight run come back across the first pieces.
            List<PlacedTrackPiece> pieces = Chain(new[]
            {
                StartLine, LongStraight, LongStraight, CornerRight, CornerRight, CornerRight, LongStraight,
            });

            Assert.That(TrackValidator.Validate(pieces).Has(TrackIssueKind.Overlap), Is.True);
        }

        [Test]
        public void InnerCellOfWideCorner_StaysFree()
        {
            var wide = new PlacedTrackPiece(WideCorner, new GridCell(0, 0), 0);
            var inside = new PlacedTrackPiece(Straight, new GridCell(2, 0), 0);

            Assert.That(TrackValidator.Validate(new[] { wide, inside }).Has(TrackIssueKind.Overlap), Is.False);
        }

        [Test]
        public void SecondLoop_IsNotOneLap()
        {
            List<PlacedTrackPiece> pieces = Chain(SmallLoop);
            TrackPieceType[] other = SmallLoop.Select(type => type == StartLine ? Straight : type).ToArray();
            pieces.AddRange(Chain(other, new GridCell(20, 0)));

            TrackReport report = TrackValidator.Validate(pieces);

            Assert.That(report.IsValid, Is.False);
            Assert.That(report.Issues.Select(issue => issue.Kind), Is.All.EqualTo(TrackIssueKind.SeparatePiece));
            Assert.That(report.Issues.Select(issue => issue.PieceIndex), Is.EquivalentTo(new[] { 6, 7, 8, 9, 10, 11 }));
        }

        [Test]
        public void StartLine_MustBePresentExactlyOnce()
        {
            TrackPieceType[] none = SmallLoop.Select(type => type == StartLine ? Straight : type).ToArray();
            TrackPieceType[] two = SmallLoop.Select(type => type == Straight ? StartLine : type).ToArray();

            Assert.That(
                TrackValidator.Validate(Chain(none)).Issues.Select(issue => issue.Kind),
                Is.EqualTo(new[] { TrackIssueKind.MissingStartLine }));
            Assert.That(
                TrackValidator.Validate(Chain(two)).Issues.Select(issue => issue.Kind),
                Is.EqualTo(new[] { TrackIssueKind.ExtraStartLine }));
        }

        [Test]
        public void EmptyLot_IsNotValid()
        {
            TrackReport report = TrackValidator.Validate(new PlacedTrackPiece[0]);

            Assert.That(report.Issues.Select(issue => issue.Kind), Is.EqualTo(new[] { TrackIssueKind.NoPieces }));
        }

        static List<PlacedTrackPiece> Chain(TrackPieceType[] types, GridCell origin = default, int turns = 0)
        {
            var pieces = new List<PlacedTrackPiece> { new PlacedTrackPiece(types[0], origin, turns) };
            foreach (TrackPieceType type in types.Skip(1))
            {
                pieces.Add(PlacedTrackPiece.JoinedTo(pieces[pieces.Count - 1].Exit, type));
            }

            return pieces;
        }

        static TrackReport AssertValid(IReadOnlyList<PlacedTrackPiece> pieces)
        {
            TrackReport report = TrackValidator.Validate(pieces);
            Assert.That(report.IsValid, Is.True, string.Join("; ", report.Issues));
            Assert.That(report.Lap.Select(step => step.PieceIndex), Is.Unique);
            Assert.That(report.Lap.Count, Is.EqualTo(pieces.Count));
            return report;
        }
    }
}
