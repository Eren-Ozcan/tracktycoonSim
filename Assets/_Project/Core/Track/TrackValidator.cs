using System;
using System.Collections.Generic;
using System.Linq;

namespace TrackTycoon.Core.Track
{
    public enum TrackIssueKind
    {
        NoPieces,
        /// <summary>Two pieces use the same cell. PieceIndex and OtherPieceIndex name them, Cell is shared.</summary>
        Overlap,
        /// <summary>An end of PieceIndex joins nothing. Port is that end.</summary>
        OpenEnd,
        /// <summary>PieceIndex is not joined to the main track.</summary>
        SeparatePiece,
        MissingStartLine,
        /// <summary>PieceIndex is a second start line.</summary>
        ExtraStartLine,
    }

    /// <summary>One thing wrong with a track. Piece indexes refer to the validated list; -1 means none.</summary>
    public readonly struct TrackIssue
    {
        public readonly TrackIssueKind Kind;
        public readonly int PieceIndex;
        public readonly int OtherPieceIndex;
        public readonly GridCell Cell;
        public readonly TrackPort Port;

        TrackIssue(TrackIssueKind kind, int pieceIndex, int otherPieceIndex, GridCell cell, TrackPort port)
        {
            Kind = kind;
            PieceIndex = pieceIndex;
            OtherPieceIndex = otherPieceIndex;
            Cell = cell;
            Port = port;
        }

        internal static TrackIssue General(TrackIssueKind kind) => new TrackIssue(kind, -1, -1, default, default);
        internal static TrackIssue OfPiece(TrackIssueKind kind, int piece) => new TrackIssue(kind, piece, -1, default, default);
        internal static TrackIssue Overlap(int piece, int other, GridCell cell) => new TrackIssue(TrackIssueKind.Overlap, piece, other, cell, default);
        internal static TrackIssue OpenEnd(int piece, TrackPort port) => new TrackIssue(TrackIssueKind.OpenEnd, piece, -1, port.Cell, port);

        public override string ToString() => $"{Kind} piece={PieceIndex} other={OtherPieceIndex} cell={Cell}";
    }

    /// <summary>A piece on the lap, and whether it is driven from its exit to its entry.</summary>
    public readonly struct TrackLapStep
    {
        public readonly int PieceIndex;
        public readonly bool Reversed;

        public TrackLapStep(int pieceIndex, bool reversed)
        {
            PieceIndex = pieceIndex;
            Reversed = reversed;
        }
    }

    public sealed class TrackReport
    {
        internal TrackReport(IReadOnlyList<TrackIssue> issues, IReadOnlyList<TrackLapStep> lap)
        {
            Issues = issues;
            Lap = lap;
        }

        public IReadOnlyList<TrackIssue> Issues { get; }

        /// <summary>
        /// The pieces in driving order, beginning with the start line in its own direction.
        /// Empty unless the track is valid.
        /// </summary>
        public IReadOnlyList<TrackLapStep> Lap { get; }

        /// <summary>True when the pieces form exactly one closed lap with one start line.</summary>
        public bool IsValid => Issues.Count == 0;

        public bool Has(TrackIssueKind kind) => Issues.Any(issue => issue.Kind == kind);
    }

    /// <summary>
    /// Decides whether placed pieces form one closed lap. Any end may join any other end; the start line
    /// alone sets the driving direction.
    /// </summary>
    public static class TrackValidator
    {
        const int None = -1;

        public static TrackReport Validate(IReadOnlyList<PlacedTrackPiece> pieces)
        {
            if (pieces == null)
            {
                throw new ArgumentNullException(nameof(pieces));
            }

            if (pieces.Count == 0)
            {
                return new TrackReport(new[] { TrackIssue.General(TrackIssueKind.NoPieces) }, Array.Empty<TrackLapStep>());
            }

            var issues = new List<TrackIssue>();
            FindOverlaps(pieces, issues);

            // links[i, 0] is the piece joined to the entry of piece i, links[i, 1] the one joined to its exit.
            int[,] links = LinkPieces(pieces, issues);
            int startLine = FindStartLine(pieces, issues);
            FindSeparatePieces(links, startLine, issues);

            IReadOnlyList<TrackLapStep> lap = issues.Count == 0
                ? WalkLap(pieces, links, startLine)
                : Array.Empty<TrackLapStep>();
            return new TrackReport(issues, lap);
        }

        static void FindOverlaps(IReadOnlyList<PlacedTrackPiece> pieces, List<TrackIssue> issues)
        {
            var owners = new Dictionary<GridCell, int>();
            var reported = new HashSet<(int, int)>();
            for (int i = 0; i < pieces.Count; i++)
            {
                foreach (GridCell cell in pieces[i].OccupiedCells())
                {
                    if (!owners.TryGetValue(cell, out int owner))
                    {
                        owners.Add(cell, i);
                    }
                    else if (reported.Add((owner, i)))
                    {
                        issues.Add(TrackIssue.Overlap(owner, i, cell));
                    }
                }
            }
        }

        static int[,] LinkPieces(IReadOnlyList<PlacedTrackPiece> pieces, List<TrackIssue> issues)
        {
            // Two pieces share a port only when they overlap, which is reported separately; the first one wins.
            var pieceAtPort = new Dictionary<TrackPort, int>();
            for (int i = 0; i < pieces.Count; i++)
            {
                pieceAtPort.TryAdd(pieces[i].Entry, i);
                pieceAtPort.TryAdd(pieces[i].Exit, i);
            }

            var links = new int[pieces.Count, 2];
            for (int i = 0; i < pieces.Count; i++)
            {
                links[i, 0] = Link(pieces[i].Entry, i);
                links[i, 1] = Link(pieces[i].Exit, i);
            }

            return links;

            int Link(TrackPort port, int piece)
            {
                if (pieceAtPort.TryGetValue(port.Counterpart, out int neighbour))
                {
                    return neighbour;
                }

                issues.Add(TrackIssue.OpenEnd(piece, port));
                return None;
            }
        }

        static int FindStartLine(IReadOnlyList<PlacedTrackPiece> pieces, List<TrackIssue> issues)
        {
            int startLine = None;
            for (int i = 0; i < pieces.Count; i++)
            {
                if (pieces[i].Type != TrackPieceType.StartLine)
                {
                    continue;
                }

                if (startLine == None)
                {
                    startLine = i;
                }
                else
                {
                    issues.Add(TrackIssue.OfPiece(TrackIssueKind.ExtraStartLine, i));
                }
            }

            if (startLine == None)
            {
                issues.Add(TrackIssue.General(TrackIssueKind.MissingStartLine));
            }

            return startLine;
        }

        /// <summary>The main track is the group with the start line, or the largest group without one.</summary>
        static void FindSeparatePieces(int[,] links, int startLine, List<TrackIssue> issues)
        {
            int count = links.GetLength(0);
            var groupOf = new int[count];
            Array.Fill(groupOf, None);
            var groupSizes = new List<int>();
            var pending = new Stack<int>();

            for (int first = 0; first < count; first++)
            {
                if (groupOf[first] != None)
                {
                    continue;
                }

                int group = groupSizes.Count;
                int size = 0;
                groupOf[first] = group;
                pending.Push(first);
                while (pending.Count > 0)
                {
                    int piece = pending.Pop();
                    size++;
                    for (int end = 0; end < 2; end++)
                    {
                        int neighbour = links[piece, end];
                        if (neighbour != None && groupOf[neighbour] == None)
                        {
                            groupOf[neighbour] = group;
                            pending.Push(neighbour);
                        }
                    }
                }

                groupSizes.Add(size);
            }

            int mainGroup = startLine != None ? groupOf[startLine] : groupSizes.IndexOf(groupSizes.Max());
            for (int i = 0; i < count; i++)
            {
                if (groupOf[i] != mainGroup)
                {
                    issues.Add(TrackIssue.OfPiece(TrackIssueKind.SeparatePiece, i));
                }
            }
        }

        static List<TrackLapStep> WalkLap(IReadOnlyList<PlacedTrackPiece> pieces, int[,] links, int startLine)
        {
            var lap = new List<TrackLapStep>(pieces.Count);
            int piece = startLine;
            bool reversed = false;
            do
            {
                lap.Add(new TrackLapStep(piece, reversed));
                TrackPort leaving = reversed ? pieces[piece].Entry : pieces[piece].Exit;
                int next = links[piece, reversed ? 0 : 1];
                reversed = !pieces[next].Entry.Equals(leaving.Counterpart);
                piece = next;
            }
            while (piece != startLine);

            return lap;
        }
    }
}
