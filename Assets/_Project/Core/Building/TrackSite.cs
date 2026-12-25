using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Core.Building
{
    /// <summary>Why a building request was refused, or None when it was carried out.</summary>
    public enum BuildRefusal
    {
        None,
        /// <summary>Karts are driving, so the road may not change.</summary>
        TrackLocked,
        /// <summary>The road is not one closed lap, so it cannot be opened.</summary>
        TrackNotClosed,
        HandsFull,
        HandsEmpty,
        /// <summary>Somebody else is carrying the piece.</summary>
        PieceInUse,
        OutsideLot,
        /// <summary>Another fitted piece is in the way.</summary>
        Overlap,
        /// <summary>A loose piece is lying where the road should go.</summary>
        LoosePieceInTheWay,
        /// <summary>Loose pieces may not be left on the road.</summary>
        OnTheRoad,
        /// <summary>Something solid stands where the piece would be put down.</summary>
        NoRoom,
        /// <summary>Only in the evening.</summary>
        DayIsOpen,
        KartInUse,
        TruckFull,
        NotEnoughMoney,
        /// <summary>No customer waits for this.</summary>
        NobodyWaits,
        EnoughKarts,
        /// <summary>The host saw the player stand too far away.</summary>
        TooFar,
        /// <summary>It changed before the request reached the host, so the player asked for something else than they saw.</summary>
        Outdated,
    }

    /// <summary>The cells that belong to the player's lot. Both corners are included.</summary>
    [Serializable]
    public struct LotArea
    {
        public int MinX;
        public int MinZ;
        public int MaxX;
        public int MaxZ;

        public bool Contains(GridCell cell) => cell.X >= MinX && cell.X <= MaxX && cell.Z >= MinZ && cell.Z <= MaxZ;
    }

    /// <summary>
    /// The state of one building site: which pieces are loose, carried or fitted, and by whom. Everything
    /// that changes the track goes through these requests, so in co-op only the host needs to run them.
    /// </summary>
    public sealed class TrackSite
    {
        sealed class Piece
        {
            public TrackPieceType Type;
            public PiecePlace Place;
            public int Carrier;
            public GridCell[] LooseCells;
            public PlacedTrackPiece Fitted;
        }

        readonly LotArea lot;
        readonly List<Piece> pieces = new List<Piece>();

        public TrackSite(LotArea lot)
        {
            this.lot = lot;
        }

        /// <summary>True while the day is open. Loose pieces may still be moved, the road may not.</summary>
        public bool IsLocked { get; private set; }

        /// <summary>Adds a loose piece that touches these cells and returns its number.</summary>
        public int AddLoose(TrackPieceType type, params GridCell[] cells)
        {
            pieces.Add(new Piece { Type = type, Place = PiecePlace.Loose, LooseCells = cells });
            return pieces.Count - 1;
        }

        /// <summary>Adds a piece that is already part of the road and returns its number.</summary>
        public int AddFitted(PlacedTrackPiece placement)
        {
            pieces.Add(new Piece { Type = placement.Type, Place = PiecePlace.Fitted, Fitted = placement });
            return pieces.Count - 1;
        }

        public int Count => pieces.Count;

        public PieceRecord this[int piece] => new PieceRecord(pieces[piece].Type, pieces[piece].Place, pieces[piece].Carrier, pieces[piece].Fitted);

        /// <summary>
        /// Takes over what the host's site says about a piece, without asking any rule. Only for a copy that
        /// follows the host; the number may be the next free one.
        /// </summary>
        /// <param name="looseCells">Every cell it touches while it is loose.</param>
        public void Mirror(int piece, PieceRecord record, params GridCell[] looseCells)
        {
            var copy = new Piece { Type = record.Type, Place = record.Place, Carrier = record.Carrier, Fitted = record.Fitted, LooseCells = looseCells };
            if (piece == pieces.Count)
            {
                pieces.Add(copy);
            }
            else
            {
                pieces[piece] = copy;
            }
        }

        public void MirrorLock(bool isLocked) => IsLocked = isLocked;

        public bool IsFitted(int piece) => pieces[piece].Place == PiecePlace.Fitted;

        /// <summary>The piece this player carries, or -1.</summary>
        public int CarriedBy(int player) => pieces.FindIndex(piece => piece.Place == PiecePlace.Carried && piece.Carrier == player);

        public bool SomeoneCarries => pieces.Any(piece => piece.Place == PiecePlace.Carried);

        public TrackReport Validate()
        {
            return TrackValidator.Validate(pieces.Where(piece => piece.Place == PiecePlace.Fitted).Select(piece => piece.Fitted).ToList());
        }

        public BuildRefusal CanTake(int player, int piece)
        {
            if (CarriedBy(player) >= 0)
            {
                return BuildRefusal.HandsFull;
            }

            switch (pieces[piece].Place)
            {
                case PiecePlace.Carried: return BuildRefusal.PieceInUse;
                case PiecePlace.Fitted when IsLocked: return BuildRefusal.TrackLocked;
                default: return BuildRefusal.None;
            }
        }

        /// <summary>Picks up a loose piece, or takes a fitted one out of the road.</summary>
        public BuildRefusal Take(int player, int piece)
        {
            BuildRefusal refusal = CanTake(player, piece);
            if (refusal == BuildRefusal.None)
            {
                pieces[piece].Place = PiecePlace.Carried;
                pieces[piece].Carrier = player;
            }

            return refusal;
        }

        public BuildRefusal CanFit(int player, GridCell cell, int quarterTurns)
        {
            int carried = CarriedBy(player);
            if (carried < 0)
            {
                return BuildRefusal.HandsEmpty;
            }

            if (IsLocked)
            {
                return BuildRefusal.TrackLocked;
            }

            var cells = new HashSet<GridCell>(new PlacedTrackPiece(pieces[carried].Type, cell, quarterTurns).OccupiedCells());
            if (!cells.All(lot.Contains))
            {
                return BuildRefusal.OutsideLot;
            }

            if (pieces.Any(piece => piece.Place == PiecePlace.Fitted && piece.Fitted.OccupiedCells().Any(cells.Contains)))
            {
                return BuildRefusal.Overlap;
            }

            return pieces.Any(piece => piece.Place == PiecePlace.Loose && piece.LooseCells.Any(cells.Contains))
                ? BuildRefusal.LoosePieceInTheWay
                : BuildRefusal.None;
        }

        /// <summary>Makes the carried piece part of the road.</summary>
        public BuildRefusal Fit(int player, GridCell cell, int quarterTurns)
        {
            BuildRefusal refusal = CanFit(player, cell, quarterTurns);
            if (refusal == BuildRefusal.None)
            {
                Piece piece = pieces[CarriedBy(player)];
                piece.Place = PiecePlace.Fitted;
                piece.Fitted = new PlacedTrackPiece(piece.Type, cell, quarterTurns);
            }

            return refusal;
        }

        /// <param name="cells">Every cell the loose piece would touch.</param>
        public BuildRefusal CanPutDown(int player, params GridCell[] cells)
        {
            if (CarriedBy(player) < 0)
            {
                return BuildRefusal.HandsEmpty;
            }

            return pieces.Any(piece => piece.Place == PiecePlace.Fitted && piece.Fitted.OccupiedCells().Any(cells.Contains))
                ? BuildRefusal.OnTheRoad
                : BuildRefusal.None;
        }

        /// <summary>Lays the carried piece on the ground without making it part of the road.</summary>
        public BuildRefusal PutDown(int player, params GridCell[] cells)
        {
            BuildRefusal refusal = CanPutDown(player, cells);
            if (refusal == BuildRefusal.None)
            {
                Piece piece = pieces[CarriedBy(player)];
                piece.Place = PiecePlace.Loose;
                piece.LooseCells = cells;
            }

            return refusal;
        }

        /// <summary>Freezes the road so karts can drive on it. Needs one closed lap.</summary>
        public BuildRefusal Lock()
        {
            if (!Validate().IsValid)
            {
                return BuildRefusal.TrackNotClosed;
            }

            IsLocked = true;
            return BuildRefusal.None;
        }

        public void Unlock() => IsLocked = false;

        /// <summary>
        /// The cell to place a piece at so that the middle of its footprint is as near as possible to a
        /// point. Turning a piece this way keeps it under the player's eyes instead of swinging it around.
        /// </summary>
        public static GridCell CellAround(TrackPoint middle, TrackPieceType type, int quarterTurns)
        {
            TrackPoint offset = MiddleOf(type).Rotated(quarterTurns);
            return new GridCell(
                (int)MathF.Round((middle.X - offset.X) / TrackGrid.CellSize),
                (int)MathF.Round((middle.Z - offset.Z) / TrackGrid.CellSize));
        }

        /// <summary>Middle of a piece's footprint, seen from its own cell (0, 0).</summary>
        public static TrackPoint MiddleOf(TrackPieceType type)
        {
            IReadOnlyList<GridCell> cells = TrackPieceShape.Of(type).Footprint;
            return new TrackPoint(cells.Min(cell => cell.X) + cells.Max(cell => cell.X), cells.Min(cell => cell.Z) + cells.Max(cell => cell.Z))
                * (TrackGrid.CellSize * 0.5f);
        }
    }
}
