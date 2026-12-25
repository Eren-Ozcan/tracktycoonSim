using TrackTycoon.Core.Track;

namespace TrackTycoon.Core
{
    public enum FirstStep
    {
        /// <summary>Nothing to say any more.</summary>
        None,
        TakePiece,
        FitPiece,
        AddStartLine,
        CloseLap,
        /// <summary>The lap is closed; the hands have to be free before the day can open.</summary>
        EmptyHands,
        PullSwitch,
    }

    /// <summary>What somebody who has never opened a lot should do next. One thing at a time, and never again afterwards.</summary>
    public static class FirstSteps
    {
        /// <param name="hasOpened">Whether a day has ever been opened on this lot.</param>
        /// <param name="carries">Whether this player has something in the hands.</param>
        public static FirstStep Next(bool hasOpened, bool carries, TrackReport road)
        {
            if (hasOpened)
            {
                return FirstStep.None;
            }

            if (road.IsValid)
            {
                return carries ? FirstStep.EmptyHands : FirstStep.PullSwitch;
            }

            if (carries)
            {
                return FirstStep.FitPiece;
            }

            if (road.Has(TrackIssueKind.NoPieces))
            {
                return FirstStep.TakePiece;
            }

            return road.Has(TrackIssueKind.MissingStartLine) ? FirstStep.AddStartLine : FirstStep.CloseLap;
        }
    }
}
