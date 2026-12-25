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
        /// <summary>A corner keeps its place for as long as a barrier is fitted to it.</summary>
        BarrierOnIt,
        NoCornerHere,
        HasBarrier,
        StackEmpty,
        /// <summary>A broken kart stands on this part of the road.</summary>
        KartOnIt,
        KartBroken,
        TankEmpty,
        /// <summary>The kart is out on the lot; work is done in the garage.</summary>
        KartNotHere,
        ToolInUse,
        /// <summary>This takes another tool than the one in the hands.</summary>
        WrongTool,
        /// <summary>The tank is full, or nothing is damaged.</summary>
        NothingToDo,
        AlreadyWorking,
        /// <summary>First let go of the kart on the rope.</summary>
        KartOnRope,
        /// <summary>This parking place belongs to another kart.</summary>
        NotItsPlace,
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
        readonly List<BarrierRecord> barriers = new List<BarrierRecord>();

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

        /// <summary>True while a piece or a barrier is in somebody's hands.</summary>
        public bool SomeoneCarries => pieces.Any(piece => piece.Place == PiecePlace.Carried)
            || barriers.Any(barrier => barrier.Place == BarrierPlace.Carried);

        /// <summary>Tells whether a player holds something this site knows nothing of, such as a tool.</summary>
        public Func<int, bool> HoldsOther { get; set; } = player => false;

        /// <summary>Tells whether a broken kart stands on a cell. The road below it cannot change.</summary>
        public Func<GridCell, bool> HasKart { get; set; } = cell => false;

        public bool HandsAreFree(int player) => CarriedBy(player) < 0 && BarrierOf(player) < 0 && !HoldsOther(player);

        public TrackReport Validate()
        {
            return TrackValidator.Validate(pieces.Where(piece => piece.Place == PiecePlace.Fitted).Select(piece => piece.Fitted).ToList());
        }

        public BuildRefusal CanTake(int player, int piece)
        {
            if (!HandsAreFree(player))
            {
                return BuildRefusal.HandsFull;
            }

            switch (pieces[piece].Place)
            {
                case PiecePlace.Carried: return BuildRefusal.PieceInUse;
                case PiecePlace.Fitted when IsLocked: return BuildRefusal.TrackLocked;
                case PiecePlace.Fitted when BarrierAt(piece) >= 0: return BuildRefusal.BarrierOnIt;
                case PiecePlace.Fitted when pieces[piece].Fitted.OccupiedCells().Any(HasKart): return BuildRefusal.KartOnIt;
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

            if (cells.Any(HasKart))
            {
                return BuildRefusal.KartOnIt;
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

        public IReadOnlyList<BarrierRecord> Barriers => barriers;

        /// <summary>The barrier this player carries, or -1.</summary>
        public int BarrierOf(int player) => barriers.FindIndex(barrier => barrier.Place == BarrierPlace.Carried && barrier.Carrier == player);

        /// <summary>The barrier fitted to this piece, or -1.</summary>
        public int BarrierAt(int piece) => barriers.FindIndex(barrier => barrier.Place == BarrierPlace.Fitted && barrier.Corner == piece);

        /// <summary>The fitted corner on this cell, or -1.</summary>
        public int CornerAt(GridCell cell)
        {
            return pieces.FindIndex(piece => piece.Place == PiecePlace.Fitted && piece.Fitted.Shape.IsCorner && piece.Fitted.OccupiedCells().Contains(cell));
        }

        /// <summary>Puts a new barrier on the stack.</summary>
        public void AddBarrier() => barriers.Add(new BarrierRecord { Place = BarrierPlace.Stacked });

        public BuildRefusal CanTakeFromStack(int player)
        {
            if (!HandsAreFree(player))
            {
                return BuildRefusal.HandsFull;
            }

            return barriers.Any(barrier => barrier.Place == BarrierPlace.Stacked) ? BuildRefusal.None : BuildRefusal.StackEmpty;
        }

        public BuildRefusal TakeFromStack(int player)
        {
            BuildRefusal refusal = CanTakeFromStack(player);
            if (refusal == BuildRefusal.None)
            {
                Carry(barriers.FindLastIndex(barrier => barrier.Place == BarrierPlace.Stacked), player);
            }

            return refusal;
        }

        /// <summary>Puts the barrier in the hands back on the stack, which may be done at any time.</summary>
        public BuildRefusal PutOnStack(int player)
        {
            int carried = BarrierOf(player);
            if (carried < 0)
            {
                return BuildRefusal.HandsEmpty;
            }

            barriers[carried] = new BarrierRecord { Place = BarrierPlace.Stacked };
            return BuildRefusal.None;
        }

        /// <summary>A barrier counts as road, so it is fitted and taken off in the evening only.</summary>
        public BuildRefusal CanFitBarrier(int player, GridCell cell)
        {
            if (BarrierOf(player) < 0)
            {
                return BuildRefusal.HandsEmpty;
            }

            if (IsLocked)
            {
                return BuildRefusal.TrackLocked;
            }

            int corner = CornerAt(cell);
            if (corner < 0)
            {
                return BuildRefusal.NoCornerHere;
            }

            return BarrierAt(corner) < 0 ? BuildRefusal.None : BuildRefusal.HasBarrier;
        }

        /// <summary>Fits the carried barrier along the outside of the corner on this cell.</summary>
        public BuildRefusal FitBarrier(int player, GridCell cell)
        {
            BuildRefusal refusal = CanFitBarrier(player, cell);
            if (refusal == BuildRefusal.None)
            {
                barriers[BarrierOf(player)] = new BarrierRecord { Place = BarrierPlace.Fitted, Corner = CornerAt(cell) };
            }

            return refusal;
        }

        public BuildRefusal CanTakeOffBarrier(int player, int barrier)
        {
            if (barrier < 0 || barrier >= barriers.Count || barriers[barrier].Place != BarrierPlace.Fitted)
            {
                return BuildRefusal.Outdated;
            }

            if (!HandsAreFree(player))
            {
                return BuildRefusal.HandsFull;
            }

            return IsLocked ? BuildRefusal.TrackLocked : BuildRefusal.None;
        }

        public BuildRefusal TakeOffBarrier(int player, int barrier)
        {
            BuildRefusal refusal = CanTakeOffBarrier(player, barrier);
            if (refusal == BuildRefusal.None)
            {
                Carry(barrier, player);
            }

            return refusal;
        }

        void Carry(int barrier, int player) => barriers[barrier] = new BarrierRecord { Place = BarrierPlace.Carried, Carrier = player };

        /// <summary>Takes over the host's barriers. Only for a copy that follows the host.</summary>
        public void MirrorBarriers(IEnumerable<BarrierRecord> hostBarriers)
        {
            barriers.Clear();
            barriers.AddRange(hostBarriers);
        }

        /// <summary>
        /// Where a barrier made for a corner to the right has to stand for this corner. A corner to the left is
        /// one to the right for whoever comes the other way.
        /// </summary>
        public static PlacedTrackPiece BarrierPlacement(PlacedTrackPiece corner)
        {
            return corner.Type == TrackPieceType.CornerLeft
                ? PlacedTrackPiece.JoinedTo(corner.Exit.Counterpart, TrackPieceType.CornerRight)
                : corner;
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
