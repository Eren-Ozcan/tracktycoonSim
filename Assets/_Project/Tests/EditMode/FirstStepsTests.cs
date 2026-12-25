using System.Collections.Generic;
using NUnit.Framework;
using TrackTycoon.Core;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Tests
{
    public class FirstStepsTests
    {
        static readonly PlacedTrackPiece[] Lap =
        {
            new PlacedTrackPiece(TrackPieceType.StartLine, new GridCell(0, 2), 0),
            new PlacedTrackPiece(TrackPieceType.CornerRight, new GridCell(0, 3), 0),
            new PlacedTrackPiece(TrackPieceType.CornerRight, new GridCell(2, 4), 1),
            new PlacedTrackPiece(TrackPieceType.Straight, new GridCell(3, 2), 2),
            new PlacedTrackPiece(TrackPieceType.CornerRight, new GridCell(3, 1), 2),
            new PlacedTrackPiece(TrackPieceType.CornerRight, new GridCell(1, 0), 3),
        };

        static TrackReport Road(params PlacedTrackPiece[] pieces) => TrackValidator.Validate(new List<PlacedTrackPiece>(pieces));

        [Test]
        public void GuidesFromTheFirstPieceToTheSwitch()
        {
            Assert.That(FirstSteps.Next(false, false, Road()), Is.EqualTo(FirstStep.TakePiece));
            Assert.That(FirstSteps.Next(false, true, Road()), Is.EqualTo(FirstStep.FitPiece));
            Assert.That(FirstSteps.Next(false, false, Road(Lap[1])), Is.EqualTo(FirstStep.AddStartLine));
            Assert.That(FirstSteps.Next(false, false, Road(Lap[0], Lap[1])), Is.EqualTo(FirstStep.CloseLap));
            Assert.That(FirstSteps.Next(false, true, Road(Lap[0], Lap[1])), Is.EqualTo(FirstStep.FitPiece));
            Assert.That(FirstSteps.Next(false, true, Road(Lap)), Is.EqualTo(FirstStep.EmptyHands));
            Assert.That(FirstSteps.Next(false, false, Road(Lap)), Is.EqualTo(FirstStep.PullSwitch));
        }

        [Test]
        public void SaysNothingOnceADayHasBeenOpened()
        {
            Assert.That(FirstSteps.Next(true, false, Road()), Is.EqualTo(FirstStep.None));
            Assert.That(FirstSteps.Next(true, true, Road(Lap[1])), Is.EqualTo(FirstStep.None));
        }
    }
}
