using System;
using System.Collections.Generic;
using TrackTycoon.Core.Business;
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
        /// <summary>Time is up: nobody new is let in.</summary>
        GateClosed,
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
        /// <summary>Pieces and barriers the truck brings in one evening at most.</summary>
        public int TruckCapacity;
    }

    /// <summary>The rules of day and evening. Knows nothing of the scene; the host's DayManager runs it.</summary>
    public sealed class DayCycle
    {
        readonly DayTuning tuning;
        readonly List<TrackPieceType> ordered = new List<TrackPieceType>();

        public DayCycle(DayTuning tuning)
        {
            this.tuning = tuning;
        }

        /// <summary>The day that is open, or in the evening the one that comes next. Starts at 1.</summary>
        public int Day { get; private set; } = 1;
        public DayPhase Phase { get; private set; } = DayPhase.Evening;
        public float SecondsLeft { get; private set; }
        public bool SessionRunning { get; private set; }
        /// <summary>Pieces and barriers together.</summary>
        public int OrderedCount => ordered.Count + BarriersOrdered;
        public int BarriersOrdered { get; private set; }
        public IReadOnlyList<TrackPieceType> Ordered => ordered;

        /// <summary>Ends the evening. The caller has made sure that the track is one closed lap.</summary>
        public bool Open()
        {
            if (Phase != DayPhase.Evening)
            {
                return false;
            }

            Phase = DayPhase.Open;
            SecondsLeft = tuning.OpeningSeconds;
            return true;
        }

        /// <summary>Closes before time is up. The riders on the track and in the karts still get their session.</summary>
        public bool Close()
        {
            if (Phase != DayPhase.Open)
            {
                return false;
            }

            Phase = DayPhase.Closing;
            SecondsLeft = 0f;
            return true;
        }

        /// <param name="lapsOfSlowest">Laps driven in this session by the kart that is furthest behind.</param>
        /// <param name="riders">Whether customers sit in karts. Evening waits for those who are still getting in.</param>
        public DayChange Tick(float deltaTime, int lapsOfSlowest, RiderState riders)
        {
            if (Phase == DayPhase.Evening)
            {
                return DayChange.None;
            }

            if (Phase == DayPhase.Open)
            {
                SecondsLeft = Math.Max(0f, SecondsLeft - deltaTime);
                if (SecondsLeft == 0f)
                {
                    Close();
                    return DayChange.GateClosed;
                }
            }

            if (SessionRunning)
            {
                if (lapsOfSlowest < tuning.SessionLaps)
                {
                    return DayChange.None;
                }

                SessionRunning = false;
                return DayChange.SessionEnded;
            }

            if (riders == RiderState.Ready)
            {
                SessionRunning = true;
                return DayChange.SessionStarted;
            }

            return Phase == DayPhase.Closing && riders == RiderState.None ? BeginEvening() : DayChange.None;
        }

        /// <summary>Puts a piece on the list for the next evening's truck. False when the truck is full.</summary>
        public bool Order(TrackPieceType type)
        {
            if (OrderedCount >= tuning.TruckCapacity)
            {
                return false;
            }

            ordered.Add(type);
            return true;
        }

        /// <summary>Puts a barrier on the same list.</summary>
        public bool OrderBarrier()
        {
            if (OrderedCount >= tuning.TruckCapacity)
            {
                return false;
            }

            BarriersOrdered++;
            return true;
        }

        /// <summary>Hands over everything ordered so far and starts a new list.</summary>
        public List<TrackPieceType> TakeDelivery() => TakeDelivery(out _);

        public List<TrackPieceType> TakeDelivery(out int barriers)
        {
            var delivery = new List<TrackPieceType>(ordered);
            barriers = BarriersOrdered;
            BarriersOrdered = 0;
            ordered.Clear();
            return delivery;
        }

        /// <summary>Takes over what the host's cycle says. Only for a copy that follows the host and never ticks.</summary>
        public void Mirror(int day, DayPhase phase, float secondsLeft, IEnumerable<TrackPieceType> orders, int barriers = 0)
        {
            Day = day;
            Phase = phase;
            SecondsLeft = secondsLeft;
            ordered.Clear();
            ordered.AddRange(orders);
            BarriersOrdered = barriers;
        }

        DayChange BeginEvening()
        {
            Phase = DayPhase.Evening;
            Day++;
            return DayChange.EveningBegan;
        }
    }
}
