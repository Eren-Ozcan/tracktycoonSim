using System;
using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Core.Saving
{
    /// <summary>
    /// Trusts a file no more than a request from another computer: every number has to be one the game could have
    /// written, and the road has to be one that players could have built. Knows nothing of files.
    /// </summary>
    public static class LotSaveCheck
    {
        const int MostMoney = 1000000000;
        const int MostDays = 1000000;
        const int MostThings = 5000;
        /// <summary>Cells and metres. Far outside every lot, and far from where whole numbers run over.</summary>
        const int FurthestAway = 1000;

        /// <summary>A lot without borders, for looking at a file before its lot is there.</summary>
        public static readonly LotArea AnyLot = new LotArea { MinX = -FurthestAway, MinZ = -FurthestAway, MaxX = FurthestAway, MaxZ = FurthestAway };

        /// <summary>What is wrong with the file, for the log; null when it can be played.</summary>
        /// <param name="kartPlaces">How many karts the lot has room for.</param>
        /// <param name="cellsUnder">The cells a loose piece lies on. Without it loose pieces are not looked for on the road.</param>
        public static string ProblemOf(LotSave save, LotArea lot, int kartPlaces = MostThings, Func<TrackPieceType, PlaceSave, GridCell[]> cellsUnder = null)
        {
            if (save == null || save.Version != LotSave.CurrentVersion)
            {
                return "not a save of this version";
            }

            // A file can leave out any of these.
            if (save.Today == null || save.LastDay == null || save.Ordered == null || save.OnTruck == null || save.Pieces == null
                || save.Barriers == null || save.KartStates == null || save.EveningKart == null
                || save.Pieces.Any(piece => piece?.Place == null) || save.KartStates.Any(kart => kart?.Place == null))
            {
                return "something is missing";
            }

            return ProblemOfNumbers(save, kartPlaces) ?? ProblemOfKarts(save) ?? ProblemOfRoad(save, lot, cellsUnder);
        }

        static string ProblemOfNumbers(LotSave save, int kartPlaces)
        {
            if (save.Day < 1 || save.Day > MostDays)
            {
                return $"day {save.Day}";
            }

            if (save.Money < 0 || save.Money > MostMoney)
            {
                return $"money {save.Money}";
            }

            if (save.Today.Length != DaySummary.NumberCount || (save.LastDay.Length != 0 && save.LastDay.Length != DaySummary.NumberCount)
                || save.Today.Concat(save.LastDay).Any(number => number < 0 || number > MostMoney))
            {
                return "the numbers of a day";
            }

            if (!IsCount(save.Karts) || !IsCount(save.KartsOrdered) || save.Karts + save.KartsOrdered > kartPlaces || save.KartStates.Length > MostThings)
            {
                return $"{save.Karts} karts and {save.KartsOrdered} ordered";
            }

            if (!IsCount(save.BarriersOrdered) || !IsCount(save.BarriersOnTruck) || !IsCount(save.Ordered.Length) || !IsCount(save.OnTruck.Length))
            {
                return "the number of ordered things";
            }

            string unknown = save.Ordered.Concat(save.OnTruck).Concat(save.Pieces.Select(piece => piece.Type)).Select(name => name ?? string.Empty).FirstOrDefault(name => !TryType(name, out _));
            return unknown != null ? $"unknown piece '{unknown}'" : null;
        }

        static bool IsCount(int number) => number >= 0 && number <= MostThings;

        static string ProblemOfKarts(LotSave save)
        {
            if (!IsPlace(save.EveningKart))
            {
                return "the place of the evening kart";
            }

            for (int i = 0; i < save.KartStates.Length; i++)
            {
                KartSave kart = save.KartStates[i];
                if (!IsShare(kart.Fuel) || !IsShare(kart.Damage) || (kart.IsStranded && (i >= save.Karts || !IsPlace(kart.Place))))
                {
                    return $"kart {i}";
                }
            }

            return null;
        }

        static bool IsShare(float value) => value >= 0f && value <= 1f;

        static bool IsPlace(PlaceSave place) => IsNear(place.X) && IsNear(place.Y) && IsNear(place.Z) && float.IsFinite(place.Yaw);

        // False for what is not a number too.
        static bool IsNear(float metres) => Math.Abs(metres) <= FurthestAway;

        /// <summary>The rules of TrackSite, for a road that is there all at once.</summary>
        static string ProblemOfRoad(LotSave save, LotArea lot, Func<TrackPieceType, PlaceSave, GridCell[]> cellsUnder)
        {
            if (save.Pieces.Length > MostThings || save.Barriers.Length > MostThings)
            {
                return "too many pieces";
            }

            var taken = new HashSet<GridCell>();
            for (int i = 0; i < save.Pieces.Length; i++)
            {
                PieceSave piece = save.Pieces[i];
                if (!piece.IsFitted)
                {
                    continue;
                }

                if (Math.Abs((long)piece.CellX) > FurthestAway || Math.Abs((long)piece.CellZ) > FurthestAway || piece.Turns < 0 || piece.Turns > 3)
                {
                    return $"the cell of piece {i}";
                }

                foreach (GridCell cell in PlacementOf(piece).OccupiedCells())
                {
                    if (!lot.Contains(cell) || !taken.Add(cell))
                    {
                        return $"piece {i} is outside the lot or on another one";
                    }
                }
            }

            for (int i = 0; i < save.Pieces.Length; i++)
            {
                PieceSave piece = save.Pieces[i];
                if (!piece.IsFitted && (!IsPlace(piece.Place) || (cellsUnder != null && cellsUnder(TypeOf(piece.Type), piece.Place).Any(taken.Contains))))
                {
                    return $"loose piece {i} lies nowhere or on the road";
                }
            }

            var corners = new HashSet<int>();
            foreach (int corner in save.Barriers.Where(corner => corner != LotSave.OnStack))
            {
                if (corner < 0 || corner >= save.Pieces.Length || !save.Pieces[corner].IsFitted
                    || !TrackPieceShape.Of(TypeOf(save.Pieces[corner].Type)).IsCorner || !corners.Add(corner))
                {
                    return $"a barrier at piece {corner}";
                }
            }

            return null;
        }

        public static PlacedTrackPiece PlacementOf(PieceSave piece) => new PlacedTrackPiece(TypeOf(piece.Type), new GridCell(piece.CellX, piece.CellZ), piece.Turns);

        /// <summary>Only for a name that has been checked.</summary>
        public static TrackPieceType TypeOf(string name) => TryType(name, out TrackPieceType type) ? type : throw new ArgumentException(name);

        // Enum.TryParse would also take a number.
        static bool TryType(string name, out TrackPieceType type) => Enum.TryParse(name, out type) && type.ToString() == name && Enum.IsDefined(typeof(TrackPieceType), type);
    }
}
