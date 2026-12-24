using System;
using System.Collections.Generic;
using TrackTycoon.Core.Track;

namespace TrackTycoon.Core.Day
{
    public enum DayPhase
    {
        /// <summary>Closed, no clock: the track may be rebuilt until the player opens the next day.</summary>
        Evening,
        Open,
        /// <summary>No new session starts; the running one is driven to its end.</summary>
        Closing,
    }

    /// <summary>What a step of the clock brought about.</summary>
    public enum DayChange
    {
        None,
        SessionStarted,
        SessionEnded,
        /// <summary>The last session is over too.</summary>
        EveningBegan,
    }

    /// <summary>Length of a day. Values live in the DaySettings asset.</summary>
    [Serializable]
    public sealed class DayTuning
    {
        public float OpeningSeconds;
        /// <summary>A session ends when every kart has driven this many laps.</summary>
        public int SessionLaps;
        public float SessionBreakSeconds;
        /// <summary>Pieces the truck brings in one evening at most.</summary>
        public int TruckCapacity;
    }

    /// <summary>The rules of day and evening. Knows nothing of the scene; the host's DayManager runs it.</summary>
    public sealed class DayCycle
    {
        readonly DayTuning tuning;
        readonly List<TrackPieceType> ordered = new List<TrackPieceType>();
        float breakLeft;

        public DayCycle(DayTuning tuning)
        {
            this.tuning = tuning;
        }

        /// <summary>The day that is open, or in the evening the one that comes next. Starts at 1.</summary>
        public int Day { get; private set; } = 1;
        public DayPhase Phase { get; private set; } = DayPhase.Evening;
        public float SecondsLeft { get; private set; }
        public bool SessionRunning { get; private set; }
        public int OrderedCount => ordered.Count;

        /// <summary>Ends the evening. The caller has made sure that the track is one closed lap.</summary>
        public bool Open()
        {
            if (Phase != DayPhase.Evening)
            {
                return false;
            }

            Phase = DayPhase.Open;
            SecondsLeft = tuning.OpeningSeconds;
            breakLeft = 0f;
            return true;
        }

        /// <summary>Closes before time is up. A running session is still driven to its end.</summary>
        public DayChange Close()
        {
            if (Phase != DayPhase.Open)
            {
                return DayChange.None;
            }

            Phase = DayPhase.Closing;
            SecondsLeft = 0f;
            return SessionRunning ? DayChange.None : BeginEvening();
        }

        /// <param name="lapsOfSlowest">Laps driven in this session by the kart that is furthest behind.</param>
        public DayChange Tick(float deltaTime, int lapsOfSlowest)
        {
            if (Phase == DayPhase.Evening)
            {
                return DayChange.None;
            }

            SecondsLeft = Math.Max(0f, SecondsLeft - deltaTime);
            if (SecondsLeft == 0f)
            {
                Phase = DayPhase.Closing;
            }

            if (SessionRunning)
            {
                if (lapsOfSlowest < tuning.SessionLaps)
                {
                    return DayChange.None;
                }

                SessionRunning = false;
                breakLeft = tuning.SessionBreakSeconds;
                return Phase == DayPhase.Closing ? BeginEvening() : DayChange.SessionEnded;
            }

            if (Phase == DayPhase.Closing)
            {
                return BeginEvening();
            }

            breakLeft -= deltaTime;
            if (breakLeft > 0f)
            {
                return DayChange.None;
            }

            SessionRunning = true;
            return DayChange.SessionStarted;
        }

        /// <summary>Puts a piece on the list for the next evening's truck. False when the truck is full.</summary>
        public bool Order(TrackPieceType type)
        {
            if (ordered.Count >= tuning.TruckCapacity)
            {
                return false;
            }

            ordered.Add(type);
            return true;
        }

        /// <summary>Hands over everything ordered so far and starts a new list.</summary>
        public List<TrackPieceType> TakeDelivery()
        {
            var delivery = new List<TrackPieceType>(ordered);
            ordered.Clear();
            return delivery;
        }

        DayChange BeginEvening()
        {
            Phase = DayPhase.Evening;
            Day++;
            return DayChange.EveningBegan;
        }
    }
}
