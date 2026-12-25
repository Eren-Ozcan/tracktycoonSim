using System;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Business;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Saving;
using TrackTycoon.Core.Track;
using TrackTycoon.Core.Workshop;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Day;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Session;
using TrackTycoon.Gameplay.Workshop;
using UnityEngine;

namespace TrackTycoon.Gameplay.Saving
{
    /// <summary>
    /// Writes the host's lot down and builds it up again. Saves when evening begins, just before a day opens and
    /// when the player leaves in the evening. A day that is left halfway starts over from its morning.
    /// </summary>
    internal sealed class LotKeeper
    {
        readonly LotSession lot;
        readonly SaveStore store;

        /// <summary>Raised after every attempt, with whether it is on the disk.</summary>
        public event Action<bool> Saved;

        public LotKeeper(LotSession lot, SaveStore store)
        {
            this.lot = lot;
            this.store = store;
        }

        /// <summary>From now on the lot is kept. Comes after a saved one has been put back.</summary>
        public void Begin()
        {
            lot.Day.Opening += SaveNow;
            lot.Day.PhaseChanged += SaveInTheEvening;
        }

        public void End()
        {
            lot.Day.Opening -= SaveNow;
            lot.Day.PhaseChanged -= SaveInTheEvening;
        }

        /// <summary>Puts the saved lot in place of the new one. False, and nothing has changed, when it cannot be used.</summary>
        public bool TryRestore(out SaveState state)
        {
            LotSave save = store.Read(out state, ProblemOf);
            if (save != null)
            {
                Restore(save);
            }

            return save != null;
        }

        string ProblemOf(LotSave save) => LotSaveCheck.ProblemOf(save, lot.Site.Lot, lot.Day.Workshop.Karts.Count, (type, place) => lot.Site.CellsUnderMiddle(type, PositionOf(place), place.Yaw));

        void SaveInTheEvening()
        {
            if (lot.Day.Phase == DayPhase.Evening)
            {
                Save();
            }
        }

        void SaveNow() => Save();

        /// <summary>Only in the evening. False when the disk refuses.</summary>
        public bool Save()
        {
            bool isWritten = store.Write(Describe());
            Saved?.Invoke(isWritten);
            return isWritten;
        }

        internal LotSave Describe()
        {
            DayManager day = lot.Day;
            Transform kart = lot.PlayerKart.transform;
            return new LotSave
            {
                Version = LotSave.CurrentVersion,
                Day = day.Day,
                HasOpened = day.HasOpened,
                Money = day.Business.Money,
                Today = day.Business.Today.ToNumbers(),
                LastDay = day.Business.LastDay?.ToNumbers() ?? Array.Empty<int>(),
                Karts = day.Business.Karts,
                KartsOrdered = day.Business.KartsOrdered,
                Ordered = day.Ordered.Select(type => type.ToString()).ToArray(),
                BarriersOrdered = day.BarriersOrdered,
                OnTruck = day.Truck.Load.Select(type => type.ToString()).ToArray(),
                BarriersOnTruck = day.Truck.Barriers,
                Pieces = lot.Site.Describe().Select(Describe).ToArray(),
                // Whatever is in somebody's hands goes back to where it can be picked up again.
                Barriers = lot.Site.Barriers.Select(barrier => barrier.Place == BarrierPlace.Fitted ? barrier.Corner : LotSave.OnStack).ToArray(),
                KartStates = day.Workshop.Karts.Select(Describe).ToArray(),
                EveningKart = PlaceOf(kart.position, kart.eulerAngles.y),
            };
        }

        PieceSave Describe(PieceState piece)
        {
            if (piece.Place == PiecePlace.Carried)
            {
                piece.Position = lot.Site.OriginNear(piece.Carrier, lot.FeetOf(piece.Carrier));
                piece.Yaw = 0f;
            }

            return new PieceSave
            {
                Type = piece.Type.ToString(),
                IsFitted = piece.Place == PiecePlace.Fitted,
                CellX = piece.CellX,
                CellZ = piece.CellZ,
                Turns = piece.Turns,
                Place = PlaceOf(piece.Position, piece.Yaw),
            };
        }

        KartSave Describe(KartRecord record, int number)
        {
            Kart kart = lot.Day.Fleet.Find(number);
            bool isOut = record.Place != KartPlace.Parked && kart != null;
            return new KartSave
            {
                Fuel = record.Fuel,
                Damage = record.Damage,
                // One on a rope is found where it was let go of.
                IsStranded = isOut,
                Place = isOut ? PlaceOf(kart.transform.position, kart.transform.eulerAngles.y) : new PlaceSave(),
            };
        }

        void Restore(LotSave save)
        {
            DayManager day = lot.Day;
            lot.Site.Restore(
                save.Pieces.Select(StateOf).ToList(),
                save.Barriers.Select(corner => corner == LotSave.OnStack
                    ? new BarrierRecord { Place = BarrierPlace.Stacked }
                    : new BarrierRecord { Place = BarrierPlace.Fitted, Corner = corner }));
            day.Workshop.Restore(save.KartStates.Select(kart => new KartRecord
            {
                Fuel = kart.Fuel,
                Damage = kart.Damage,
                Place = kart.IsStranded ? KartPlace.Stranded : KartPlace.Parked,
            }).ToList());
            for (int i = 0; i < save.KartStates.Length; i++)
            {
                if (save.KartStates[i].IsStranded)
                {
                    PlaceSave place = save.KartStates[i].Place;
                    day.Fleet.LeaveAt(i, PositionOf(place), Quaternion.Euler(0f, place.Yaw, 0f));
                }
            }

            lot.PlayerKart.Restore(PositionOf(save.EveningKart), Quaternion.Euler(0f, save.EveningKart.Yaw, 0f));
            day.Business.Restore(save.Money, DaySummary.FromNumbers(save.Today), save.LastDay.Length > 0 ? DaySummary.FromNumbers(save.LastDay) : null, save.Karts, save.KartsOrdered);
            day.Restore(save.Day, save.HasOpened, save.Ordered.Select(LotSaveCheck.TypeOf), save.BarriersOrdered);
            day.Truck.Deliver(save.OnTruck.Select(LotSaveCheck.TypeOf), save.BarriersOnTruck);
        }

        static PieceState StateOf(PieceSave piece) => new PieceState
        {
            Type = LotSaveCheck.TypeOf(piece.Type),
            Place = piece.IsFitted ? PiecePlace.Fitted : PiecePlace.Loose,
            CellX = piece.CellX,
            CellZ = piece.CellZ,
            Turns = piece.Turns,
            Position = PositionOf(piece.Place),
            Yaw = piece.Place.Yaw,
        };

        static Vector3 PositionOf(PlaceSave place) => new Vector3(place.X, place.Y, place.Z);

        static PlaceSave PlaceOf(Vector3 position, float yaw) => new PlaceSave { X = position.x, Y = position.y, Z = position.z, Yaw = yaw };
    }
}
